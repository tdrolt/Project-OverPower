using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Overpower.Telemetry;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>
    /// Log -> FightReport. No IO. Definitions:
    /// - Fight: starts at the first damage line (`hit` or `dot` naming the player as victim) after at least FightGapSeconds without any, or after the
    ///   player's last respawn / going live; the sudden-death circle's own hits are not damage here.
    /// - Time to kill: from the fight's start to the death. A death with no damage since the last respawn, or whose last damage is more than
    ///   FightGapSeconds before it (a fall, the circle), has no fight and is counted as skipped.
    /// - Life: from going live or a respawn to the death, or to the player's last logged event when the match ended on them alive.
    /// - Stalemate: StalemateSeconds or more of live play (a Dominion round; the whole match elsewhere) with no `ownership` line.
    /// </summary>
    public static class FightReportBuilder
    {
        public const double FightGapSeconds = 3.0;
        public const double StalemateSeconds = 180.0;

        private sealed class DeathFact
        {
            public int Victim;
            public double T;
            public int Killer;
            public double? Ttk;
        }

        private sealed class LifeFact
        {
            public int Actor;
            public double Start;
            public double End;
        }

        /// <summary>liveSpans are the stretches a stalemate is looked for in (label, start, end): a Dominion round each, or the whole match.</summary>
        public static FightReport Build(TelemetryLog log, IReadOnlyList<RosterEntry> roster, TimeWindow whole, IReadOnlyList<ReportTab> tabs,
                                        IReadOnlyList<(string Label, double Start, double End)> liveSpans, KitNames names)
        {
            var report = new FightReport { FightGapSeconds = FightGapSeconds, StalemateSeconds = StalemateSeconds };
            if (log == null || whole == null) return report;
            names ??= new KitNames();

            var fileActor = new Dictionary<string, int>();
            foreach (TelemetrySession s in log.Sessions)
                if (!fileActor.ContainsKey(s.File)) fileActor[s.File] = s.Actor;
            var rosterOf = new Dictionary<int, RosterEntry>();
            foreach (RosterEntry r in roster)
                if (!rosterOf.ContainsKey(r.Actor)) rosterOf[r.Actor] = r;
            KitTimeline kits = KitTimeline.From(log, fileActor);
            report.HasKits = kits.Any;

            // ---- one pass over the log
            var damageTimes = new Dictionary<int, List<double>>();
            var respawnTimes = new Dictionary<int, List<double>>();
            var deathTimes = new Dictionary<int, List<double>>();
            var deathFacts = new List<DeathFact>();
            var lastEvent = new Dictionary<int, double>();
            var overheats = new List<KeyValuePair<int, double>>();
            var ownershipTimes = new List<double>();
            var seenOwnership = new HashSet<(int, int, int)>();

            foreach (TelemetryEvent e in log.Events)
            {
                int owner = fileActor.TryGetValue(e.File, out int a) ? a : -1;
                if (owner >= 0 && e.T >= 0 && (!lastEvent.TryGetValue(owner, out double last) || e.T > last)) lastEvent[owner] = e.T;
                if (e.T < 0) continue;

                switch (e.Name)
                {
                    case TelemetryKeys.Hit:
                    case TelemetryKeys.Dot:
                    {
                        if ((e.Data[TelemetryKeys.Source]?.ToString() ?? "") == "SuddenDeath") break;
                        int victim = KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Victim, owner);
                        if (victim < 0) break;
                        if (!damageTimes.TryGetValue(victim, out var list)) damageTimes[victim] = list = new List<double>();
                        list.Add(e.T);
                        break;
                    }
                    case TelemetryKeys.Death:
                        if (owner < 0) break;
                        deathFacts.Add(new DeathFact { Victim = owner, T = e.T, Killer = KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Killer, -1) });
                        if (!deathTimes.TryGetValue(owner, out var deaths)) deathTimes[owner] = deaths = new List<double>();
                        deaths.Add(e.T);
                        break;
                    case TelemetryKeys.Respawn:
                        if (owner < 0) break;
                        if (!respawnTimes.TryGetValue(owner, out var respawns)) respawnTimes[owner] = respawns = new List<double>();
                        respawns.Add(e.T);
                        break;
                    case TelemetryKeys.Overheat:
                        if (owner >= 0 && (e.Data[TelemetryKeys.State]?.ToString() ?? "") == "silenced") overheats.Add(new KeyValuePair<int, double>(owner, e.T));
                        break;
                    case TelemetryKeys.Ownership:
                        // The same change logged by a second master around a handover is one change (as TelemetryAggregator reads it).
                        if (seenOwnership.Add((KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Zone, -1), KitReportBuilder.ReadInt(e.Data, TelemetryKeys.NewOwner, -1),
                                               KitReportBuilder.ReadInt(e.Data, TelemetryKeys.HeldSince, 0))))
                            ownershipTimes.Add(e.T);
                        break;
                }
            }
            foreach (List<double> list in damageTimes.Values) list.Sort();

            // ---- time to kill, per death
            foreach (DeathFact d in deathFacts)
            {
                if (!whole.Contains(d.T) || !rosterOf.ContainsKey(d.Victim)) continue;
                double since = whole.Start;
                if (respawnTimes.TryGetValue(d.Victim, out var rs))
                    foreach (double r in rs) if (r <= d.T && r > since) since = r;
                if (deathTimes.TryGetValue(d.Victim, out var ds))
                    foreach (double earlier in ds) if (earlier < d.T && earlier > since) since = earlier;
                d.Ttk = Ttk(damageTimes.GetValueOrDefault(d.Victim), since, d.T);
                if (d.Killer >= 0) report.Kills++;
            }

            // ---- lives
            var lives = new List<LifeFact>();
            foreach (RosterEntry r in roster)
            {
                var moments = new List<(double T, bool Death)>();
                if (deathTimes.TryGetValue(r.Actor, out var ds)) foreach (double t in ds) moments.Add((t, true));
                if (respawnTimes.TryGetValue(r.Actor, out var rs)) foreach (double t in rs) moments.Add((t, false));
                moments = moments.Where(m => m.T >= whole.Start).OrderBy(m => m.T).ThenBy(m => m.Death ? 0 : 1).ToList();
                double? start = whole.Start;
                foreach (var m in moments)
                {
                    if (m.Death)
                    {
                        if (start.HasValue && m.T >= start.Value) lives.Add(new LifeFact { Actor = r.Actor, Start = start.Value, End = m.T });
                        start = null;
                    }
                    else if (!start.HasValue)
                    {
                        start = m.T;
                    }
                }
                if (start.HasValue)
                {
                    double end = Math.Min(whole.End, lastEvent.TryGetValue(r.Actor, out double l) ? l : start.Value);
                    if (end > start.Value) lives.Add(new LifeFact { Actor = r.Actor, Start = start.Value, End = end });
                }
            }

            // ---- per tab
            foreach (ReportTab tab in tabs)
            {
                var window = new TimeWindow(tab.Start, tab.End, true);
                var scope = new FightScope { Scope = tab.Key };
                scope.All = Group(window, 0);
                scope.Humans = Group(window, 1);
                scope.Bots = Group(window, 2);
                report.Scopes.Add(scope);
            }

            FightGroup Group(TimeWindow window, int who)
            {
                bool Keep(int actor) => rosterOf.TryGetValue(actor, out RosterEntry r) && (who == 0 || (who == 2) == r.Bot);
                var group = new FightGroup();

                var all = new List<double>();
                var byKit = new Dictionary<(int Kit, bool Bots), List<double>>();
                foreach (DeathFact d in deathFacts)
                {
                    if (!whole.Contains(d.T) || !window.Contains(d.T) || !Keep(d.Victim)) continue;
                    if (!d.Ttk.HasValue) { group.SkippedDeaths++; continue; }
                    all.Add(d.Ttk.Value);
                    if (report.HasKits && d.Killer >= 0 && rosterOf.TryGetValue(d.Killer, out RosterEntry killer))
                    {
                        var key = (kits.KitAt(d.Killer, d.T), killer.Bot);
                        if (!byKit.TryGetValue(key, out var list)) byKit[key] = list = new List<double>();
                        list.Add(d.Ttk.Value);
                    }
                }
                group.TtkCount = all.Count;
                group.AverageTtk = all.Count > 0 ? all.Average() : (double?)null;
                group.MedianTtk = Median(all);
                foreach (var pair in byKit.OrderBy(p => p.Key, KitOrder))
                    group.TtkByKit.Add(new KitTtkRow
                    {
                        Kit = pair.Key.Kit, Bots = pair.Key.Bots, Name = names.KitName(pair.Key.Kit, pair.Key.Bots),
                        Count = pair.Value.Count, Average = pair.Value.Average(), Median = Median(pair.Value) ?? 0,
                    });

                var byTeam = new Dictionary<int, List<double>>();
                var aliveByKit = new Dictionary<(int Kit, bool Bots), double>();
                double aliveTotal = 0;
                foreach (LifeFact life in lives)
                {
                    if (!Keep(life.Actor) || !window.Clip(life.Start, life.End, out double from, out double to) || to <= from) continue;
                    RosterEntry r = rosterOf[life.Actor];
                    if (!byTeam.TryGetValue(r.Team, out var list)) byTeam[r.Team] = list = new List<double>();
                    list.Add(to - from);
                    aliveTotal += to - from;
                    var key = (kits.KitAt(life.Actor, life.Start), r.Bot);
                    aliveByKit[key] = aliveByKit.GetValueOrDefault(key) + (to - from);
                }
                foreach (var pair in byTeam.OrderBy(p => p.Key))
                    group.Lives.Add(new TeamLifeRow { Team = pair.Key, Lives = pair.Value.Count, AverageSeconds = pair.Value.Average() });

                double minutes = Math.Max(0, window.End - window.Start) / 60.0;
                var heatByKit = new Dictionary<(int Kit, bool Bots), int>();
                foreach (var heat in overheats)
                {
                    if (!whole.Contains(heat.Value) || !window.Contains(heat.Value) || !Keep(heat.Key)) continue;
                    group.Overheats++;
                    var key = (kits.KitAt(heat.Key, heat.Value), rosterOf[heat.Key].Bot);
                    heatByKit[key] = heatByKit.GetValueOrDefault(key) + 1;
                }
                group.OverheatsPerMinute = minutes > 0 ? group.Overheats / minutes : 0;
                group.OverheatsPerPlayerMinute = aliveTotal > 0 ? group.Overheats / (aliveTotal / 60.0) : 0;
                if (report.HasKits)
                    foreach (var pair in heatByKit.OrderBy(p => p.Key, KitOrder))
                    {
                        double aliveMinutes = aliveByKit.GetValueOrDefault(pair.Key) / 60.0;
                        group.OverheatByKit.Add(new KitOverheatRow
                        {
                            Kit = pair.Key.Kit, Bots = pair.Key.Bots, Name = names.KitName(pair.Key.Kit, pair.Key.Bots), Overheats = pair.Value,
                            PerMinute = minutes > 0 ? pair.Value / minutes : 0, PerPlayerMinute = aliveMinutes > 0 ? pair.Value / aliveMinutes : 0,
                        });
                    }
                return group;
            }

            // ---- stalemates
            ownershipTimes.Sort();
            foreach (var span in liveSpans)
            {
                double previous = span.Start;
                foreach (double next in ownershipTimes.Where(t => t > span.Start && t < span.End).Concat(new[] { span.End }))
                {
                    double gap = next - previous;
                    if (gap > report.LongestNoChangeSeconds) { report.LongestNoChangeSeconds = gap; report.LongestNoChangeStartT = previous; }
                    if (gap >= StalemateSeconds) report.Stalemates.Add(new StalemateStretch { Label = span.Label, StartT = previous, Seconds = gap });
                    previous = next;
                }
            }
            report.Stalemate = report.Stalemates.Count > 0;
            return report;
        }

        /// <summary>The fight that killed a player: seconds from its start to the death; null when the death had no fight (see the class comment).</summary>
        private static double? Ttk(List<double> damage, double since, double death)
        {
            if (damage == null) return null;
            var inLife = damage.Where(t => t >= since && t <= death).ToList();
            if (inLife.Count == 0) return null;
            double lastHit = inLife[inLife.Count - 1];
            if (death - lastHit > FightGapSeconds) return null;
            double start = lastHit;
            for (int i = inLife.Count - 2; i >= 0; i--)
            {
                if (start - inLife[i] >= FightGapSeconds) break;
                start = inLife[i];
            }
            return death - start;
        }

        private static readonly Comparer<(int Kit, bool Bots)> KitOrder = Comparer<(int Kit, bool Bots)>.Create((a, b) =>
        {
            if (a.Bots != b.Bots) return a.Bots ? 1 : -1;
            if ((a.Kit < 0) != (b.Kit < 0)) return a.Kit < 0 ? 1 : -1;
            return a.Kit.CompareTo(b.Kit);
        });

        private static double? Median(List<double> values)
        {
            if (values == null || values.Count == 0) return null;
            var sorted = values.OrderBy(v => v).ToList();
            int mid = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
        }

        // ==================================================================== summary.json

        /// <summary>The small file an automated bot-versus-bot run reads: match length, the kill-time numbers, kills, lock-outs, the average life per
        /// team, the longest stretch without a zone changing owner, the winner and the stalemate flag. Everyone counts, bots included.</summary>
        public static string SummaryJson(ModeReport report)
        {
            FightReport f = report?.FightReport;
            if (f == null) return null;
            FightGroup all = f.Scopes.FirstOrDefault(s => s.Scope == "whole-match")?.All ?? new FightGroup();
            int winner = report.Dominion ? (report.DominionReport?.Winner ?? -1) : (report.ConquestReport?.Winner ?? -1);

            JToken Number(double? value) => value.HasValue ? new JValue(Math.Round(value.Value, 2)) : JValue.CreateNull();
            var lifeByTeam = new JObject();
            foreach (TeamLifeRow row in all.Lives) lifeByTeam[row.Team.ToString(CultureInfo.InvariantCulture)] = Math.Round(row.AverageSeconds, 2);

            var summary = new JObject
            {
                ["matchSeconds"] = Number(report.LengthSeconds),
                ["averageTtkSeconds"] = Number(all.AverageTtk),
                ["medianTtkSeconds"] = Number(all.MedianTtk),
                ["ttkMeasured"] = all.TtkCount,
                ["kills"] = f.Kills,
                ["overheats"] = all.Overheats,
                ["averageLifeSecondsByTeam"] = lifeByTeam,
                ["longestNoOwnerChangeSeconds"] = Number(f.LongestNoChangeSeconds),
                ["winner"] = winner >= 0 ? new JValue(winner) : JValue.CreateNull(),
                ["winnerName"] = winner >= 0 ? new JValue(ArenaNames.TeamName(winner)) : JValue.CreateNull(),
                ["stalemate"] = f.Stalemate,
            };
            // Each team's kits (sorted kit ids) and, in Dominion, every round's winners and points: the comeback and composition checks.
            var kitsByTeam = new JObject();
            foreach (IGrouping<int, RosterEntry> team in report.Roster.Where(r => r.Team >= 0).GroupBy(r => r.Team).OrderBy(g => g.Key))
                kitsByTeam[team.Key.ToString(CultureInfo.InvariantCulture)] = new JArray(team.Select(r => r.Kit).OrderBy(k => k));
            summary["kitsByTeam"] = kitsByTeam;
            if (report.DominionReport != null)
            {
                var rounds = new JArray();
                foreach (RoundRow round in report.DominionReport.Rounds)
                {
                    var points = new JObject();
                    foreach (var pair in round.Points.OrderBy(p => p.Key)) points[pair.Key.ToString(CultureInfo.InvariantCulture)] = pair.Value;
                    rounds.Add(new JObject { ["round"] = round.Number, ["outcome"] = round.Outcome, ["winners"] = new JArray(round.Winners), ["points"] = points });
                }
                summary["rounds"] = rounds;
                // A round's winner may hold fewer points (it took its sudden death), and a 1-1-1 is settled by the match's own sudden death.
                var wins = new JObject();
                foreach (var pair in report.DominionReport.Wins.OrderBy(p => p.Key)) wins[pair.Key.ToString(CultureInfo.InvariantCulture)] = pair.Value;
                summary["roundWins"] = wins;
                SuddenDeathData sudden = report.DominionReport.SuddenDeath;
                summary["matchSuddenDeath"] = sudden != null && sudden.ForRound == 0
                    ? new JObject { ["teams"] = new JArray(sudden.Teams), ["winner"] = sudden.Winner >= 0 ? new JValue(sudden.Winner) : JValue.CreateNull() }
                    : (JToken)JValue.CreateNull();
            }
            BuildTiming.Result build = report.BuildTiming;
            if (build != null)
            {
                summary["fullBuildPlayers"] = build.Players;
                summary["averageFullBuildSeconds"] = Number(build.AverageFullBuild);
                summary["medianFullBuildSeconds"] = Number(build.MedianFullBuild);
                summary["twoTeamsAtSeconds"] = Number(build.TwoTeamsAt);
                summary["lastUpgradesAfterTwoTeamsSeconds"] = new JArray(Number(build.LastAfterTwoTeams[0]), Number(build.LastAfterTwoTeams[1]),
                    Number(build.LastAfterTwoTeams[2]));
            }
            return summary.ToString(Formatting.Indented);
        }
    }
}
