using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>Writes the 12 CSVs from a ReportTables. Formatting only: every number already came out of
    /// TelemetryAggregator, so CsvReportWriter and HtmlReportWriter can never disagree about what a value is, only about how
    /// it's presented.
    ///
    /// RFC-4180: invariant culture, CRLF line endings, a field quoted only when it contains a comma, a quote or a newline, with
    /// inner quotes doubled. Written UTF-8 WITH a BOM so Excel auto-detects the encoding and the comma separator on
    /// double-click; a Dutch-locale Windows install still defaults Excel's list separator to semicolon, so a Dutch reader may
    /// need Data > From Text/CSV and choose "Comma" - the BOM fixes character encoding, not that regional setting.</summary>
    public static class CsvReportWriter
    {
        /// <summary>Exactly the 12 CSVs, straight into folder/csv/. Kept for direct single-scope use (and CsvReportWriterTests, which
        /// counts exactly 12 files); the per-scope layout is the Write(ReportSet, ...) overload below, which calls the same
        /// WriteTables.</summary>
        public static void Write(ReportTables tables, string folder)
        {
            WriteTables(tables, Path.Combine(folder, "csv"), ArenaNames.ZoneName);
        }

        /// <summary>One folder per scope - csv/whole_match/, csv/phase1_3teams/ and, if the match ever had one, csv/phase2_2teams/ -
        /// each with the same 12 files as the overload above (see WriteTables), plus extra files in whole_match only (log_coverage.csv:
        /// which players' logs are in this report, a whole-match fact; see LogCoverageRow).</summary>
        public static void Write(ReportSet reportSet, string folder) => Write(reportSet, folder, ArenaNames.ZoneName);

        /// <summary>As above, with the zone names of the map the match was played on.</summary>
        public static void Write(ReportSet reportSet, string folder, ReportMap map) => Write(reportSet, folder, zone => ReportMaps.ZoneName(map, zone));

        private static void Write(ReportSet reportSet, string folder, Func<int, string> zoneName)
        {
            if (reportSet == null) return;

            string csvRoot = Path.Combine(folder, "csv");

            string wholeMatchFolder = Path.Combine(csvRoot, "whole_match");
            WriteTables(reportSet.WholeMatch, wholeMatchFolder, zoneName);
            WriteLogCoverage(reportSet.WholeMatch?.Header?.LogCoverage, wholeMatchFolder);
            // bugs.csv and console.csv, whole_match only: computed once, written only from the whole-match table, like log_coverage.csv.
            WriteBugs(reportSet.WholeMatch?.Header?.Bugs, wholeMatchFolder);
            WriteConsole(reportSet.WholeMatch?.Header?.ConsoleByPlayer, wholeMatchFolder);

            WriteTables(reportSet.Phase1, Path.Combine(csvRoot, "phase1_3teams"), zoneName);

            if (reportSet.Phase2 != null)
                WriteTables(reportSet.Phase2, Path.Combine(csvRoot, "phase2_2teams"), zoneName);
        }

        /// <summary>The scope folder of one of the mode report's tabs ("round-2" writes into csv/round_2).</summary>
        public static string ScopeFolderName(string tabKey) => (tabKey ?? "").Replace('-', '_');

        /// <summary>The mode's own files, into csv/whole_match (roster.csv for every mode; rounds, points, shields and builds for Dominion; scan for
        /// Conquest), and the 12 tables of each round and sudden-death tab into a folder of its own.</summary>
        public static void WriteModeExtras(ModeReport report, string folder)
        {
            if (report == null) return;
            string csvRoot = Path.Combine(folder, "csv");
            string wholeMatchFolder = Path.Combine(csvRoot, "whole_match");
            Directory.CreateDirectory(wholeMatchFolder);
            ReportMap map = ReportModes.MapOf(report.Mode);
            Func<int, string> zoneName = zone => ReportMaps.ZoneName(map, zone);

            KitReportData kitReport = report.KitReport;
            if (kitReport == null)
                WriteCsv(Path.Combine(wholeMatchFolder, "roster.csv"),
                    new[] { "actor", "name", "team", "teamName", "bot", "build" },
                    report.Roster.Select(r => new[] { N(r.Actor), r.Nick, N(r.Team), ArenaNames.TeamName(r.Team), N(r.Bot), r.Build }));
            else
                WriteCsv(Path.Combine(wholeMatchFolder, "roster.csv"),
                    new[] { "actor", "name", "team", "teamName", "bot", "build", "kit", "kitName" },
                    report.Roster.Select(r => new[] { N(r.Actor), r.Nick, N(r.Team), ArenaNames.TeamName(r.Team), N(r.Bot), r.Build, N(r.Kit), r.KitName }));
            WriteKitReport(kitReport, wholeMatchFolder);
            WriteFightReport(report, csvRoot, wholeMatchFolder);

            foreach (KeyValuePair<string, ReportTables> scope in report.Scopes)
                WriteTables(scope.Value, Path.Combine(csvRoot, ScopeFolderName(scope.Key)), zoneName);

            DominionData d = report.DominionReport;
            if (d != null)
            {
                int[] teams = report.Teams;
                WriteCsv(Path.Combine(wholeMatchFolder, "rounds.csv"),
                    new[] { "round", "winners", "outcome" }.Concat(teams.Select(t => "points" + ArenaNames.TeamName(t))).Concat(new[] { "margin", "start", "end", "seconds", "overtimeSeconds" }).ToArray(),
                    d.Rounds.Select(r => new[] { N(r.Number), string.Join(";", r.Winners.Select(ArenaNames.TeamName)), r.Outcome }
                        .Concat(teams.Select(t => r.Points.TryGetValue(t, out int p) ? N(p) : ""))
                        .Concat(new[] { N(r.Margin), r.StartT.HasValue ? N(r.StartT.Value) : "", r.EndT.HasValue ? N(r.EndT.Value) : "", N(r.LengthSeconds), N(r.OvertimeSeconds) })
                        .ToArray()));
                WriteCsv(Path.Combine(wholeMatchFolder, "points.csv"),
                    new[] { "round", "secondsIntoRound", "team", "teamName", "points" },
                    d.Races.SelectMany(race => race.Series.SelectMany(s => s.Points.Select(p => new[] { N(race.Round), N(p[0]), N(s.Team), ArenaNames.TeamName(s.Team), N(p[1]) }))));
                WriteCsv(Path.Combine(wholeMatchFolder, "shields.csv"),
                    new[] { "t", "actor", "team", "reason", "blocked" },
                    d.Shields.Select(s => new[] { N(s.T), N(s.Actor), N(s.Team), s.Reason, N(s.Blocked) }));
                if (kitReport == null)
                    WriteCsv(Path.Combine(wholeMatchFolder, "builds.csv"),
                        new[] { "round", "actor", "team", "weapon", "attachment", "mobility", "ultimate", "absorbLevel", "rechargeLevel" },
                        d.Builds.Select(b => new[] { N(b.Round), N(b.Actor), N(b.Team), N(b.Weapon), N(b.Attachment), N(b.Mobility), N(b.Ultimate), N(b.Absorb), N(b.Recharge) }));
                else
                    WriteCsv(Path.Combine(wholeMatchFolder, "builds.csv"),
                        new[] { "round", "actor", "team", "weapon", "attachment", "mobility", "ultimate", "absorbLevel", "rechargeLevel", "kit", "kitName", "items" },
                        d.Builds.Select(b => new[] { N(b.Round), N(b.Actor), N(b.Team), N(b.Weapon), N(b.Attachment), N(b.Mobility), N(b.Ultimate), N(b.Absorb), N(b.Recharge), N(b.Kit), b.KitName, b.Items }));
            }

            ConquestData c = report.ConquestReport;
            if (c != null)
                WriteCsv(Path.Combine(wholeMatchFolder, "scan.csv"),
                    new[] { "startT", "holder", "holderName", "caught" },
                    c.ScanWaves.Select(w => new[] { N(w.StartT), N(w.Holder), w.Holder >= 0 ? ArenaNames.TeamName(w.Holder) : "", N(w.Caught) }));
        }

        /// <summary>The pace files, whole_match only: time_to_kill.csv, lives.csv and overheats.csv (per tab, for everyone, the humans and the bots),
        /// stalemates.csv (one row per stretch of live play with no zone changing owner for 3 minutes or more), and csv/summary.json for a script to read.</summary>
        private static void WriteFightReport(ModeReport report, string csvRoot, string folder)
        {
            FightReport f = report.FightReport;
            if (f == null) return;
            var groups = new List<(string Scope, string Who, FightGroup Group)>();
            foreach (FightScope s in f.Scopes)
            {
                groups.Add((s.Scope, "all", s.All));
                groups.Add((s.Scope, "humans", s.Humans));
                groups.Add((s.Scope, "bots", s.Bots));
            }
            WriteCsv(Path.Combine(folder, "time_to_kill.csv"),
                new[] { "scope", "who", "kit", "kitName", "kills", "averageSeconds", "medianSeconds", "skippedDeaths" },
                groups.SelectMany(g => new[] { new[] { g.Scope, g.Who, "", "All kits", N(g.Group.TtkCount), g.Group.AverageTtk.HasValue ? N(g.Group.AverageTtk.Value) : "",
                                                       g.Group.MedianTtk.HasValue ? N(g.Group.MedianTtk.Value) : "", N(g.Group.SkippedDeaths) } }
                    .Concat(g.Group.TtkByKit.Select(k => new[] { g.Scope, g.Who, N(k.Kit), k.Name, N(k.Count), N(k.Average), N(k.Median), "" }))));
            WriteCsv(Path.Combine(folder, "lives.csv"),
                new[] { "scope", "who", "team", "teamName", "lives", "averageSeconds" },
                groups.SelectMany(g => g.Group.Lives.Select(l => new[] { g.Scope, g.Who, N(l.Team), ArenaNames.TeamName(l.Team), N(l.Lives), N(l.AverageSeconds) })));
            WriteCsv(Path.Combine(folder, "overheats.csv"),
                new[] { "scope", "who", "kit", "kitName", "overheats", "perMinute", "perPlayerMinute" },
                groups.SelectMany(g => new[] { new[] { g.Scope, g.Who, "", "All kits", N(g.Group.Overheats), N(g.Group.OverheatsPerMinute), N(g.Group.OverheatsPerPlayerMinute) } }
                    .Concat(g.Group.OverheatByKit.Select(k => new[] { g.Scope, g.Who, N(k.Kit), k.Name, N(k.Overheats), N(k.PerMinute), N(k.PerPlayerMinute) }))));
            WriteCsv(Path.Combine(folder, "stalemates.csv"),
                new[] { "label", "startT", "startClock", "seconds" },
                f.Stalemates.Select(x => new[] { x.Label, N(x.StartT), ReportFormat.Clock(x.StartT, report.LiveSeconds), N(x.Seconds) }));

            string json = FightReportBuilder.SummaryJson(report);
            if (json != null) File.WriteAllText(Path.Combine(csvRoot, "summary.json"), json, new UTF8Encoding(false));
        }

        /// <summary>The kit version's files, whole_match only: kits.csv (players and X window uses per kit), kit_performance.csv (per tab),
        /// kit_items.csv (items by character), kit_final_builds.csv and, for Dominion, kit_break_picks.csv.</summary>
        private static void WriteKitReport(KitReportData kit, string folder)
        {
            if (kit == null) return;
            WriteCsv(Path.Combine(folder, "kits.csv"),
                new[] { "kit", "name", "bots", "players", "windowUses", "windowPlayers" },
                kit.Kits.Select(k => new[] { N(k.Kit), k.Name, N(k.Bots), N(k.Players), N(k.WindowUses), N(k.WindowPlayers) }));
            WriteCsv(Path.Combine(folder, "kit_performance.csv"),
                new[] { "scope", "kit", "name", "bots", "players", "kills", "deaths", "assists", "damageDealt", "damageTaken", "healing", "windowUses", "wins", "decided", "winRate" },
                kit.Performance.Select(r => new[]
                {
                    r.Scope, N(r.Kit), r.Name, N(r.Bots), N(r.Players), N(r.Kills), N(r.Deaths), N(r.Assists), N(r.DamageDealt), N(r.DamageTaken), N(r.Healing),
                    N(r.WindowUses), N(r.Wins), N(r.Decided), r.WinRate.HasValue ? N(r.WinRate.Value) : "",
                }));
            WriteCsv(Path.Combine(folder, "kit_items.csv"),
                new[] { "kit", "kitName", "bots", "item", "itemName", "page", "players", "buyers", "boughtShare", "averageTopLevel", "topLevel1", "topLevel2", "topLevel3",
                        "windowUses", "windowPlayers", "fired" },
                kit.Items.Select(r => new[]
                {
                    N(r.Kit), r.KitName, N(r.Bots), N(r.Item), r.ItemName, r.Page, N(r.Players), N(r.Buyers), N(r.BoughtShare),
                    r.AverageTopLevel.HasValue ? N(r.AverageTopLevel.Value) : "", N(r.TopLevelCounts[0]), N(r.TopLevelCounts[1]), N(r.TopLevelCounts[2]),
                    N(r.WindowUses), N(r.WindowPlayers), N(r.Fired),
                }));
            WriteCsv(Path.Combine(folder, "kit_final_builds.csv"),
                new[] { "kit", "kitName", "bots", "rank", "build", "key", "players", "kitPlayers" },
                kit.FinalBuilds.Select(r => new[] { N(r.Kit), r.KitName, N(r.Bots), N(r.Rank), r.Build, r.Key, N(r.Players), N(r.KitPlayers) }));
            if (kit.BreakPicks.Count > 0)
                WriteCsv(Path.Combine(folder, "kit_break_picks.csv"),
                    new[] { "round", "kit", "kitName", "bots", "item", "itemName", "page", "picks", "upgrades", "players" },
                    kit.BreakPicks.Select(r => new[] { N(r.Round), N(r.Kit), r.KitName, N(r.Bots), N(r.Item), r.ItemName, r.Page, N(r.Picks), N(r.Upgrades), N(r.Buyers) }));
        }

        private static void WriteTables(ReportTables tables, string csvFolder, Func<int, string> zoneName)
        {
            Directory.CreateDirectory(csvFolder);

            WriteGoldTimeline(tables, csvFolder);
            WriteEconomyByMinute(tables, csvFolder);
            WriteZoneIncome(tables, csvFolder, zoneName);
            WriteOwnership(tables, csvFolder, zoneName);
            WriteCaptures(tables, csvFolder, zoneName);
            WritePurchases(tables, csvFolder);
            WriteShopBlocked(tables, csvFolder);
            WriteHits(tables, csvFolder);
            WriteWeapons(tables, csvFolder);
            WriteAbilities(tables, csvFolder);
            WritePlayers(tables, csvFolder);
            WriteDeaths(tables, csvFolder);
        }

        /// <summary>The log-coverage file, whole_match only. One row per actor seen anywhere in the match; "present" is whether their
        /// own log file was found.</summary>
        private static void WriteLogCoverage(System.Collections.Generic.List<LogCoverageRow> rows, string csvFolder)
        {
            rows ??= new System.Collections.Generic.List<LogCoverageRow>();
            Directory.CreateDirectory(csvFolder);
            WriteCsv(
                Path.Combine(csvFolder, "log_coverage.csv"),
                new[] { "actor", "name", "filePresent", "firstT", "lastT" },
                // A missing actor with no join/leave info writes "-" for firstT/lastT rather than a misleading "0".
                rows.Select(r => new[]
                {
                    N(r.Actor), r.Nick, N(r.FilePresent),
                    r.FirstT.HasValue ? N(r.FirstT.Value) : "-",
                    r.LastT.HasValue ? N(r.LastT.Value) : "-",
                }));
        }

        /// <summary>bugs.csv, whole_match only. One row per Ctrl+B mark; the chat note(s) and console-window line count are
        /// summarized (the HTML report holds the full text; see HtmlReportWriter's Bug reports section).</summary>
        private static void WriteBugs(System.Collections.Generic.List<BugRow> rows, string csvFolder)
        {
            rows ??= new System.Collections.Generic.List<BugRow>();
            Directory.CreateDirectory(csvFolder);
            WriteCsv(
                Path.Combine(csvFolder, "bugs.csv"),
                new[] { "t", "actor", "name", "team", "phase", "x", "z", "zone", "alive",
                        "weapon", "attachment", "mobility", "ultimate", "screenshot", "chatNotes", "consoleLines" },
                rows.Select(r => new[]
                {
                    N(r.T), N(r.Actor), r.Nick, N(r.Team), N(r.Phase), N(r.X), N(r.Z), N(r.Zone), N(r.Alive),
                    N(r.Weapon), N(r.Attachment), N(r.Mobility), N(r.Ultimate), r.ScreenshotFile ?? "",
                    string.Join(" | ", r.ChatNotes), N(r.ConsoleWindow.Count),
                }));
        }

        /// <summary>console.csv, whole_match only. Matches the HTML's per-player Console section exactly: every row ConsoleByPlayer
        /// carries (TelemetryAggregator already excluded plain "log" and the "dropped" summary line; see BuildBugsAndConsole), no
        /// further filtering here.</summary>
        private static void WriteConsole(System.Collections.Generic.List<ConsolePlayerGroupRow> rows, string csvFolder)
        {
            rows ??= new System.Collections.Generic.List<ConsolePlayerGroupRow>();
            Directory.CreateDirectory(csvFolder);
            WriteCsv(
                Path.Combine(csvFolder, "console.csv"),
                new[] { "actor", "name", "level", "message", "count", "firstT", "lastT" },
                rows.Select(r => new[]
                {
                    N(r.Actor), r.Nick, r.Level, r.Message, N(r.Count), N(r.FirstT), N(r.LastT),
                }));
        }

        // The 8 row types that carry a Phase field get a Phase column, written for every scope since WriteTables is the one shared
        // path: in a phase-scoped folder every row reads the same constant phase, which still lets a spreadsheet pivot/filter all the
        // CSVs uniformly by this one column.
        private static void WriteGoldTimeline(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "gold_timeline.csv"),
            new[] { "t", "actor", "name", "team", "balance", "earnedSoFar", "spentSoFar", "phase" },
            t.GoldTimeline.Select(r => new[]
            {
                N(r.T), N(r.Actor), r.Nick, N(r.Team), N(r.Balance), N(r.EarnedSoFar), N(r.SpentSoFar), N(r.Phase),
            }));

        private static void WriteEconomyByMinute(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "economy_by_minute.csv"),
            new[] { "minute", "team", "incomeTier1", "incomeTier2", "incomeTier3", "incomeTier4", "incomeUnattributed",
                    "bounty", "refunds", "spent", "zonesTier1", "zonesTier2", "zonesTier3", "zonesTier4", "goldGapToRichest", "phase" },
            t.EconomyByMinute.Select(r => new[]
            {
                N(r.Minute), N(r.Team),
                N(r.IncomeByTier[0]), N(r.IncomeByTier[1]), N(r.IncomeByTier[2]), N(r.IncomeByTier[3]), N(r.UnattributedIncome),
                N(r.Bounty), N(r.Refund), N(r.Spent),
                N(r.ZonesHeldByTier[0]), N(r.ZonesHeldByTier[1]), N(r.ZonesHeldByTier[2]), N(r.ZonesHeldByTier[3]),
                N(r.GoldGapToRichest), N(r.Phase),
            }));

        // A name column right next to the id it names (id kept, never removed), from the same pure ArenaNames mapping the HTML
        // report uses, so a CSV opened on its own reads the same way as the page.
        private static void WriteZoneIncome(ReportTables t, string folder, Func<int, string> zoneName) => WriteCsv(
            Path.Combine(folder, "zone_income.csv"),
            new[] { "zone", "zoneName", "team", "teamName", "tier", "secondsHeld", "goldGenerated" },
            t.ZoneIncome.Select(r => new[] { N(r.Zone), zoneName(r.Zone), N(r.Team), ArenaNames.TeamName(r.Team), N(r.Tier), N(r.SecondsHeld), N(r.GoldGenerated) }));

        private static void WriteOwnership(ReportTables t, string folder, Func<int, string> zoneName) => WriteCsv(
            Path.Combine(folder, "ownership.csv"),
            new[] { "zone", "zoneName", "tier", "team", "teamName", "from", "to", "duration", "howEnded", "phase" },
            t.Ownership.Select(r => new[] { N(r.Zone), zoneName(r.Zone), N(r.Tier), N(r.Team), ArenaNames.TeamName(r.Team), N(r.From), N(r.To), N(r.Duration), r.HowEnded, N(r.Phase) }));

        private static void WriteCaptures(ReportTables t, string folder, Func<int, string> zoneName) => WriteCsv(
            Path.Combine(folder, "captures.csv"),
            new[] { "zone", "zoneName", "tier", "team", "teamName", "start", "end", "outcome", "duration", "players", "phase" },
            t.Captures.Select(r => new[] { N(r.Zone), zoneName(r.Zone), N(r.Tier), N(r.Team), ArenaNames.TeamName(r.Team), N(r.Start), N(r.End), r.Outcome, N(r.Duration), N(r.Players), N(r.Phase) }));

        private static void WritePurchases(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "purchases.csv"),
            new[] { "t", "actor", "name", "team", "kind", "category", "item", "price", "balanceAfter", "zone", "free", "phase" },
            t.Purchases.Select(r => new[]
            {
                N(r.T), N(r.Actor), r.Nick, N(r.Team), r.Kind, r.Category, N(r.ItemId), N(r.Amount), N(r.BalanceAfter), N(r.Zone), N(r.Free), N(r.Phase),
            }));

        private static void WriteShopBlocked(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "shop_blocked.csv"),
            new[] { "t", "actor", "name", "item", "price", "reason", "shortfall", "zone", "phase" },
            t.ShopBlocked.Select(r => new[] { N(r.T), N(r.Actor), r.Nick, N(r.ItemId), N(r.Price), r.Reason, N(r.Shortfall), N(r.Zone), N(r.Phase) }));

        private static void WriteHits(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "hits.csv"),
            // mark: appended at the END, found by header name like every other column - 0 for a non-marking hit.
            new[] { "t", "attacker", "attackerTeam", "victim", "victimTeam", "weapon", "ability", "source",
                    "raw", "armor", "healthLost", "lethal", "distance", "vulnerable", "overpower", "phase", "mark" },
            t.Hits.Select(r => new[]
            {
                N(r.T), N(r.Attacker), N(r.AttackerTeam), N(r.Victim), N(r.VictimTeam), N(r.Weapon), N(r.Ability), r.Source,
                N(r.Raw), N(r.Armor), N(r.HealthLost), N(r.Lethal), r.Distance.HasValue ? N(r.Distance.Value) : "",
                N(r.Vulnerable), N(r.Overpower), N(r.Phase), N(r.Mark),
            }));

        private static void WriteWeapons(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "weapons.csv"),
            // splashHits is counted separately from hits/accuracy, which are Projectile-source only: a rocket's splash falloff must
            // not inflate accuracy past 100%. marksPlaced/marksCashed are appended at the END, found by header name.
            new[] { "weapon", "timeEquippedSeconds", "pulls", "projectiles", "hits", "splashHits", "accuracy",
                    "damageRaw", "armorDamage", "healthDamage", "damagePerEquippedMinute", "kills", "meanDistance", "medianDistance",
                    "marksPlaced", "marksCashed" },
            t.Weapons.Select(r => new[]
            {
                N(r.WeaponId), N(r.TimeEquippedSeconds), N(r.Pulls), N(r.Projectiles), N(r.Hits), N(r.SplashHits), N(r.Accuracy),
                N(r.DamageRaw), N(r.ArmorDamage), N(r.HealthDamage), N(r.DamagePerEquippedMinute), N(r.Kills),
                r.MeanDistance.HasValue ? N(r.MeanDistance.Value) : "",
                r.MedianDistance.HasValue ? N(r.MedianDistance.Value) : "",
                N(r.MarksPlaced), N(r.MarksCashed),
            }));

        private static void WriteAbilities(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "abilities.csv"),
            new[] { "ability", "casts", "damageRaw", "kills", "statusCount", "statusSeconds" },
            t.Abilities.Select(r => new[] { N(r.AbilityId), N(r.Casts), N(r.DamageRaw), N(r.Kills), N(r.StatusCount), N(r.StatusSeconds) }));

        private static void WritePlayers(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "players.csv"),
            new[] { "actor", "name", "team", "teamName", "kills", "deaths", "assists", "damageDealt", "damageTaken",
                    "goldTerritory", "goldBounty", "goldRefund", "goldDebug", "goldOther", "goldSpent",
                    "timeAlive", "timeOwnZone", "timeEnemyZone", "timeNeutralZone", "healing" },
            t.Players.Select(r => new[]
            {
                N(r.Actor), r.Nick, N(r.Team), ArenaNames.TeamName(r.Team), N(r.Kills), N(r.Deaths), N(r.Assists), N(r.DamageDealt), N(r.DamageTaken),
                N(r.GoldTerritory), N(r.GoldBounty), N(r.GoldRefund), N(r.GoldDebug), N(r.GoldOther), N(r.GoldSpent),
                N(r.TimeAlive), N(r.TimeOwnZone), N(r.TimeEnemyZone), N(r.TimeNeutralZone), N(r.Healing),
            }));

        private static void WriteDeaths(ReportTables t, string folder) => WriteCsv(
            Path.Combine(folder, "deaths.csv"),
            new[] { "t", "victim", "victimName", "victimTeam", "killer", "killerTeam", "assists", "weapon", "ability",
                    "x", "z", "unspentGold", "loadoutWeapon", "loadoutAttachment", "loadoutMobility", "loadoutUltimate",
                    "absorbLevel", "rechargeLevel", "phase" },
            t.Deaths.Select(r => new[]
            {
                N(r.T), N(r.Victim), r.VictimNick, N(r.VictimTeam), N(r.Killer), N(r.KillerTeam),
                string.Join(";", r.Assists), N(r.Weapon), N(r.Ability), N(r.X), N(r.Z), N(r.UnspentGold),
                N(r.LoadoutWeapon), N(r.LoadoutAttachment), N(r.LoadoutMobility), N(r.LoadoutUltimate),
                N(r.AbsorbLevel), N(r.RechargeLevel), N(r.Phase),
            }));

        // ---------------------------------------------------------------- CSV mechanics

        private static void WriteCsv(string path, string[] header, IEnumerable<string[]> rows)
        {
            var sb = new StringBuilder();
            AppendRow(sb, header);
            foreach (string[] row in rows)
                AppendRow(sb, row);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static void AppendRow(StringBuilder sb, string[] fields)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(fields[i]));
            }
            sb.Append("\r\n");
        }

        private static string Escape(string field)
        {
            field ??= "";
            bool needsQuote = field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
            if (!needsQuote) return field;
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        }

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string N(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
        private static string N(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
        private static string N(bool value) => value ? "true" : "false";
    }
}
