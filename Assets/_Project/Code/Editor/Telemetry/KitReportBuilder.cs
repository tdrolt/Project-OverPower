using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Overpower.Telemetry;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>Which kit each player held when: read from the `kit` key on join, respawn, sample and death lines (-1 = none, never recorded).</summary>
    public sealed class KitTimeline
    {
        private readonly Dictionary<int, List<KeyValuePair<double, int>>> byActor = new Dictionary<int, List<KeyValuePair<double, int>>>();

        public bool Any => byActor.Count > 0;

        public static bool IsKitLine(string eventName) =>
            eventName == TelemetryKeys.Join || eventName == TelemetryKeys.Respawn || eventName == TelemetryKeys.Sample || eventName == TelemetryKeys.Death;

        public static KitTimeline From(TelemetryLog log, Dictionary<string, int> fileActor)
        {
            var timeline = new KitTimeline();
            if (log == null) return timeline;
            foreach (TelemetryEvent e in log.Events)
            {
                if (!IsKitLine(e.Name)) continue;
                int kit = KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Kit, -1);
                if (kit < 0) continue;
                // A join names the player in its own `a`; the other lines are the file owner's (a death's `a` is the killer).
                int actor = e.Name == TelemetryKeys.Join ? KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Actor, -1) : fileActor.GetValueOrDefault(e.File, -1);
                if (actor < 0) continue;
                if (!timeline.byActor.TryGetValue(actor, out var list)) timeline.byActor[actor] = list = new List<KeyValuePair<double, int>>();
                list.Add(new KeyValuePair<double, int>(e.T, kit));
            }
            return timeline;
        }

        /// <summary>The kit held at a moment: the last one recorded at or before it, else the first ever recorded; -1 when the player never had one.</summary>
        public int KitAt(int actor, double t)
        {
            if (!byActor.TryGetValue(actor, out var list) || list.Count == 0) return -1;
            int kit = list[0].Value;
            foreach (var entry in list)
            {
                if (entry.Key <= t) kit = entry.Value;
                else break;
            }
            return kit;
        }

        /// <summary>Every kit the player's lines inside the window name; when none do, the kit held at the window's end (-1: none ever).</summary>
        public List<int> KitsIn(int actor, TimeWindow window)
        {
            var kits = new List<int>();
            if (byActor.TryGetValue(actor, out var list))
                foreach (var entry in list)
                    if (window.Contains(entry.Key) && !kits.Contains(entry.Value)) kits.Add(entry.Value);
            if (kits.Count == 0) kits.Add(KitAt(actor, window.End));
            return kits;
        }

        /// <summary>The kit named by most of the player's lines in the window (the latest wins a tie); the kit at the window's end when there are none.</summary>
        public int MainKit(int actor, TimeWindow window)
        {
            if (!byActor.TryGetValue(actor, out var list)) return -1;
            var counts = new Dictionary<int, int>();
            var last = new Dictionary<int, double>();
            foreach (var entry in list)
            {
                if (!window.Contains(entry.Key)) continue;
                counts[entry.Value] = counts.GetValueOrDefault(entry.Value) + 1;
                last[entry.Value] = entry.Key;
            }
            if (counts.Count == 0) return KitAt(actor, window.End);
            return counts.OrderByDescending(p => p.Value).ThenByDescending(p => last[p.Key]).First().Key;
        }
    }

    /// <summary>What each player carried when: a purchase raises one item to the level logged, an `opKey` start names everything carried at that
    /// moment. Built from the window's lines only, so what a warm-up purchase gave (cleared at going live) never counts.</summary>
    public sealed class ItemTimeline
    {
        private sealed class Entry
        {
            public double T;
            public bool Snapshot;
            public int Code;
            public int Item;
            public int Level;
        }

        private readonly Dictionary<int, List<Entry>> byActor = new Dictionary<int, List<Entry>>();

        public static ItemTimeline From(TelemetryLog log, Dictionary<string, int> fileActor, TimeWindow window)
        {
            var timeline = new ItemTimeline();
            if (log == null) return timeline;
            foreach (TelemetryEvent e in log.Events)
            {
                if (!window.Contains(e.T)) continue;
                int actor = fileActor.GetValueOrDefault(e.File, -1);
                if (actor < 0) continue;
                Entry entry = null;
                if (KitReportBuilder.IsItemPurchase(e, out int item, out int level))
                    entry = new Entry { T = e.T, Item = item, Level = level };
                else if (KitReportBuilder.IsWindowStart(e))
                    entry = new Entry { T = e.T, Snapshot = true, Code = KitReportBuilder.ReadInt(e.Data, TelemetryKeys.Items, 0) };
                if (entry == null) continue;
                if (!timeline.byActor.TryGetValue(actor, out var list)) timeline.byActor[actor] = list = new List<Entry>();
                list.Add(entry);
            }
            return timeline;
        }

        /// <summary>Item number to level, as carried at the moment.</summary>
        public Dictionary<int, int> CarryAt(int actor, double t)
        {
            var carry = new Dictionary<int, int>();
            if (!byActor.TryGetValue(actor, out var list)) return carry;
            foreach (Entry entry in list)
            {
                if (entry.T > t) break;
                if (entry.Snapshot)
                {
                    carry.Clear();
                    foreach (var pair in KitReportBuilder.DecodeCarry(entry.Code)) carry[pair.Key] = pair.Value;
                }
                else
                {
                    carry[entry.Item] = Math.Max(carry.GetValueOrDefault(entry.Item), entry.Level);
                }
            }
            return carry;
        }
    }

    /// <summary>
    /// Log -> the kit rows of a match report (card: "Items by character"): per kit, how many played it, what they bought and how far they levelled it,
    /// how often the X window was opened with each item carried, the most common final builds, and per tab the kills, deaths, damage, healing and win
    /// rate; Dominion adds the picks made in each break. No IO, no scene; names come from KitNames. Null when the log has no kit lines.
    /// </summary>
    public static class KitReportBuilder
    {
        private const string ItemCategory = "item";
        private const int ItemNumberBase = 1000;
        private const int MaxFinalBuildRanks = 3;

        public static bool HasKits(TelemetryLog log)
        {
            if (log == null) return false;
            foreach (TelemetryEvent e in log.Events)
                if (KitTimeline.IsKitLine(e.Name) && ReadInt(e.Data, TelemetryKeys.Kit, -1) >= 0) return true;
            return false;
        }

        /// <summary>The (item, level) pairs an `opKey` start's items code holds: 8 bits a slot, the item number then the level in the low two bits.
        /// A slot with no item or no level, or an item named twice, is skipped (ItemLoadout.Decode does the same).</summary>
        public static List<KeyValuePair<int, int>> DecodeCarry(int code)
        {
            var result = new List<KeyValuePair<int, int>>();
            for (int slot = 0; slot < 3; slot++)
            {
                int bits = (code >> (8 * slot)) & 0xFF;
                int item = bits >> 2;
                int level = bits & 3;
                if (item <= 0 || level <= 0 || result.Any(p => p.Key == item)) continue;
                result.Add(new KeyValuePair<int, int>(item, level));
            }
            return result;
        }

        /// <summary>The item and level a purchase line's number stands for: 1000 plus the item number times 10 plus the level reached (1133 = item 13,
        /// level 3). False for any other number (a weapon, an old armour level).</summary>
        public static bool TryDecodePurchaseNumber(int number, out int item, out int level)
        {
            item = 0;
            level = 0;
            if (number < ItemNumberBase) return false;
            int rest = number - ItemNumberBase;
            level = rest % 10;
            item = rest / 10;
            return item >= 1 && level >= 1 && level <= 3;
        }

        public static bool IsItemPurchase(TelemetryEvent e, out int item, out int level)
        {
            item = 0;
            level = 0;
            if (e.Name != TelemetryKeys.Purchase) return false;
            if ((e.Data[TelemetryKeys.Category]?.ToString() ?? "") != ItemCategory) return false;
            return TryDecodePurchaseNumber(ReadInt(e.Data, TelemetryKeys.ItemId, -1), out item, out level);
        }

        public static bool IsWindowStart(TelemetryEvent e) =>
            e.Name == TelemetryKeys.OverPowerKey && (e.Data[TelemetryKeys.State]?.ToString() ?? "") == "start";

        /// <summary>Each roster entry's main kit (and its name) over the window, so the Players table can say who played what.</summary>
        public static void AnnotateRoster(IEnumerable<RosterEntry> roster, KitTimeline kits, TimeWindow window, KitNames names)
        {
            foreach (RosterEntry r in roster)
            {
                r.Kit = kits.MainKit(r.Actor, window);
                r.KitName = names.KitName(r.Kit, r.Bot);
            }
        }

        /// <summary>The items a player held at a moment as text ("Overclock 3 + Coolant 2"); "" for none.</summary>
        public static string CarryText(Dictionary<int, int> carry, KitNames names) =>
            string.Join(" + ", carry.OrderBy(p => p.Key).Select(p => names.ItemName(p.Key) + " " + p.Value));

        private static string CarryKey(Dictionary<int, int> carry) =>
            string.Join(",", carry.OrderBy(p => p.Key).Select(p => p.Key + ":" + p.Value));

        private static readonly Comparer<(int Kit, bool Bots)> GroupOrder = Comparer<(int Kit, bool Bots)>.Create((a, b) =>
        {
            if (a.Bots != b.Bots) return a.Bots ? 1 : -1;
            bool aNone = a.Kit < 0, bNone = b.Kit < 0;
            if (aNone != bNone) return aNone ? 1 : -1;
            return a.Kit.CompareTo(b.Kit);
        });

        private sealed class PickAcc
        {
            public int Picks, Upgrades;
            public readonly HashSet<int> Buyers = new HashSet<int>();
        }

        private sealed class Acc
        {
            public int Kills, Deaths, Assists, Uses;
            public double Dealt, Taken, Healing;
            public readonly HashSet<int> UsersOfWindow = new HashSet<int>();
        }

        /// <summary>Builds the kit rows. roster is the players and bots of the report (spectators left out); scopes are the tabs; wholeWindow the match
        /// from going live; rounds the Dominion rounds (null elsewhere). Returns null when the log has no kit lines.</summary>
        public static KitReportData Build(TelemetryLog log, IReadOnlyList<RosterEntry> roster, TimeWindow wholeWindow, IReadOnlyList<KitScope> scopes,
                                          DominionRoundTimeline rounds, KitNames names)
        {
            if (!HasKits(log)) return null;
            names ??= new KitNames();
            var fileActor = new Dictionary<string, int>();
            foreach (TelemetrySession s in log.Sessions)
                if (!fileActor.ContainsKey(s.File)) fileActor[s.File] = s.Actor;

            var data = new KitReportData
            {
                KitLines = KitTimeline.From(log, fileActor),
                Carries = ItemTimeline.From(log, fileActor, wholeWindow),
                Names = names,
            };
            var rosterOf = roster.GroupBy(r => r.Actor).ToDictionary(g => g.Key, g => g.First());
            KitTimeline kits = data.KitLines;

            bool Group(int actor, double t, out (int Kit, bool Bots) found)
            {
                found = default;
                if (!rosterOf.TryGetValue(actor, out RosterEntry r)) return false;
                found = (kits.KitAt(actor, t), r.Bot);
                return true;
            }

            Dictionary<(int Kit, bool Bots), HashSet<int>> PlayersIn(TimeWindow window)
            {
                var players = new Dictionary<(int, bool), HashSet<int>>();
                foreach (RosterEntry r in roster)
                    foreach (int kit in kits.KitsIn(r.Actor, window))
                    {
                        var key = (kit, r.Bot);
                        if (!players.TryGetValue(key, out var set)) players[key] = set = new HashSet<int>();
                        set.Add(r.Actor);
                    }
                return players;
            }

            // ---- whole-match item activity
            var buyers = new Dictionary<((int, bool) Group, int Item), Dictionary<int, int>>(); // actor -> highest level
            var windowUses = new Dictionary<((int, bool) Group, int Item), int>();
            var windowUsers = new Dictionary<((int, bool) Group, int Item), HashSet<int>>();
            var fired = new Dictionary<((int, bool) Group, int Item), int>();
            var seenItems = new HashSet<int>();

            foreach (TelemetryEvent e in log.Events)
            {
                if (!wholeWindow.Contains(e.T)) continue;
                int actor = fileActor.GetValueOrDefault(e.File, -1);
                if (!Group(actor, e.T, out var group)) continue;
                if (IsItemPurchase(e, out int item, out int level))
                {
                    seenItems.Add(item);
                    var key = (group, item);
                    if (!buyers.TryGetValue(key, out var byActor)) buyers[key] = byActor = new Dictionary<int, int>();
                    byActor[actor] = Math.Max(byActor.GetValueOrDefault(actor), level);
                }
                else if (IsWindowStart(e))
                {
                    foreach (var pair in DecodeCarry(ReadInt(e.Data, TelemetryKeys.Items, 0)))
                    {
                        seenItems.Add(pair.Key);
                        var key = (group, pair.Key);
                        windowUses[key] = windowUses.GetValueOrDefault(key) + 1;
                        if (!windowUsers.TryGetValue(key, out var set)) windowUsers[key] = set = new HashSet<int>();
                        set.Add(actor);
                    }
                }
                else if (e.Name == TelemetryKeys.ItemEffect)
                {
                    int id = ReadInt(e.Data, TelemetryKeys.ItemId, -1);
                    if (id <= 0) continue;
                    seenItems.Add(id);
                    var key = (group, id);
                    fired[key] = fired.GetValueOrDefault(key) + 1;
                }
            }

            // ---- per-kit summary and items
            Dictionary<(int Kit, bool Bots), HashSet<int>> wholePlayers = PlayersIn(wholeWindow);
            Dictionary<(int Kit, bool Bots), Acc> wholeAcc = Accumulate(log, fileActor, rosterOf, kits, wholeWindow);
            var itemIds = new SortedSet<int>(names.Items.Keys);
            foreach (int id in seenItems) itemIds.Add(id);
            List<int> itemOrder = itemIds.OrderBy(names.PageOrderOf).ThenBy(i => i).ToList();

            foreach ((int Kit, bool Bots) group in wholePlayers.Keys.OrderBy(g => g, GroupOrder))
            {
                int players = wholePlayers[group].Count;
                Acc acc = wholeAcc.GetValueOrDefault(group) ?? new Acc();
                string kitName = names.KitName(group.Kit, group.Bots);
                data.Kits.Add(new KitRow { Kit = group.Kit, Bots = group.Bots, Name = kitName, Players = players, WindowUses = acc.Uses, WindowPlayers = acc.UsersOfWindow.Count });

                bool hasActivity = itemOrder.Any(i => buyers.ContainsKey((group, i)) || windowUses.ContainsKey((group, i)) || fired.ContainsKey((group, i)));
                if (group.Kit < 0 && !hasActivity) continue;
                foreach (int item in itemOrder)
                {
                    var key = (group, item);
                    Dictionary<int, int> byActor = buyers.GetValueOrDefault(key);
                    int bought = byActor?.Count ?? 0;
                    if (group.Kit < 0 && bought == 0 && !windowUses.ContainsKey(key) && !fired.ContainsKey(key)) continue;
                    var row = new KitItemRow
                    {
                        Kit = group.Kit, Bots = group.Bots, KitName = kitName, Item = item, ItemName = names.ItemName(item),
                        Page = names.PageOf(item), PageOrder = names.PageOrderOf(item), Players = players, Buyers = bought,
                        BoughtShare = players > 0 ? bought / (double)players : 0,
                        WindowUses = windowUses.GetValueOrDefault(key), WindowPlayers = windowUsers.GetValueOrDefault(key)?.Count ?? 0,
                        Fired = fired.GetValueOrDefault(key),
                    };
                    if (bought > 0)
                    {
                        row.AverageTopLevel = byActor.Values.Average();
                        foreach (int top in byActor.Values) row.TopLevelCounts[Math.Min(3, Math.Max(1, top)) - 1]++;
                    }
                    data.Items.Add(row);
                }
            }

            // ---- most common final builds
            var finals = new Dictionary<(int Kit, bool Bots), Dictionary<string, (int Count, string Text)>>();
            foreach (RosterEntry r in roster)
            {
                Dictionary<int, int> carry = data.Carries.CarryAt(r.Actor, double.PositiveInfinity);
                var group = (kits.KitAt(r.Actor, wholeWindow.End), r.Bot);
                if (!finals.TryGetValue(group, out var builds)) finals[group] = builds = new Dictionary<string, (int, string)>();
                string key = CarryKey(carry);
                builds[key] = (builds.TryGetValue(key, out var seen) ? seen.Count + 1 : 1, carry.Count == 0 ? "no items" : CarryText(carry, names));
            }
            foreach ((int Kit, bool Bots) group in finals.Keys.OrderBy(g => g, GroupOrder))
            {
                var builds = finals[group];
                if (group.Kit < 0 && builds.Keys.All(k => k.Length == 0)) continue;
                int kitPlayers = builds.Values.Sum(b => b.Count);
                int rank = 0;
                foreach (var pair in builds.OrderByDescending(p => p.Value.Count).ThenBy(p => p.Key, StringComparer.Ordinal).Take(MaxFinalBuildRanks))
                    data.FinalBuilds.Add(new KitBuildRow
                    {
                        Kit = group.Kit, Bots = group.Bots, KitName = names.KitName(group.Kit, group.Bots), Rank = ++rank,
                        Build = pair.Value.Text, Key = pair.Key, Players = pair.Value.Count, KitPlayers = kitPlayers,
                    });
            }

            // ---- per tab
            foreach (KitScope scope in scopes)
            {
                if (scope?.Window == null) continue;
                Dictionary<(int Kit, bool Bots), HashSet<int>> players = PlayersIn(scope.Window);
                Dictionary<(int Kit, bool Bots), Acc> acc = Accumulate(log, fileActor, rosterOf, kits, scope.Window);
                bool decided = scope.Winners != null && scope.Winners.Length > 0;
                foreach ((int Kit, bool Bots) group in players.Keys.OrderBy(g => g, GroupOrder))
                {
                    Acc a = acc.GetValueOrDefault(group) ?? new Acc();
                    int wins = 0, counted = 0;
                    if (decided)
                        foreach (int actor in players[group])
                        {
                            int team = rosterOf[actor].Team;
                            if (team < 0) continue;
                            counted++;
                            if (scope.Winners.Contains(team)) wins++;
                        }
                    data.Performance.Add(new KitPerformanceRow
                    {
                        Scope = scope.Key, Kit = group.Kit, Bots = group.Bots, Name = names.KitName(group.Kit, group.Bots), Players = players[group].Count,
                        Kills = a.Kills, Deaths = a.Deaths, Assists = a.Assists, DamageDealt = Math.Round(a.Dealt, 1), DamageTaken = Math.Round(a.Taken, 1),
                        Healing = Math.Round(a.Healing, 1), WindowUses = a.Uses, Wins = wins, Decided = counted,
                        WinRate = counted > 0 ? wins / (double)counted : (double?)null,
                    });
                }
            }

            // ---- Dominion break picks
            if (rounds != null)
            {
                double previousEnd = wholeWindow.Start;
                foreach (DominionRound round in rounds.Rounds)
                {
                    if (!round.StartT.HasValue) continue;
                    double from = round.BreakStartT ?? previousEnd;
                    double to = round.StartT.Value;
                    previousEnd = round.EndT ?? to;
                    var picks = new Dictionary<((int, bool) Group, int Item), PickAcc>();
                    foreach (TelemetryEvent e in log.Events)
                    {
                        if (e.T < from || e.T >= to || !wholeWindow.Contains(e.T)) continue;
                        if (!IsItemPurchase(e, out int item, out int level)) continue;
                        int actor = fileActor.GetValueOrDefault(e.File, -1);
                        if (!Group(actor, e.T, out var group)) continue;
                        var key = (group, item);
                        if (!picks.TryGetValue(key, out PickAcc seen)) picks[key] = seen = new PickAcc();
                        seen.Buyers.Add(actor);
                        seen.Picks++;
                        if (level >= 2) seen.Upgrades++;
                    }
                    foreach (var pair in picks.OrderBy(p => p.Key.Group, GroupOrder).ThenBy(p => names.PageOrderOf(p.Key.Item)).ThenBy(p => p.Key.Item))
                        data.BreakPicks.Add(new KitPickRow
                        {
                            Round = round.Number, Kit = pair.Key.Group.Item1, Bots = pair.Key.Group.Item2, KitName = names.KitName(pair.Key.Group.Item1, pair.Key.Group.Item2),
                            Item = pair.Key.Item, ItemName = names.ItemName(pair.Key.Item), Page = names.PageOf(pair.Key.Item), PageOrder = names.PageOrderOf(pair.Key.Item),
                            Picks = pair.Value.Picks, Upgrades = pair.Value.Upgrades, Buyers = pair.Value.Buyers.Count,
                        });
                }
            }
            return data;
        }

        /// <summary>Kills, deaths, assists, damage, healing and X window uses by kit over one window, each counted for the kit the player held at that moment.</summary>
        private static Dictionary<(int Kit, bool Bots), Acc> Accumulate(TelemetryLog log, Dictionary<string, int> fileActor, Dictionary<int, RosterEntry> rosterOf,
                                                                       KitTimeline kits, TimeWindow window)
        {
            var result = new Dictionary<(int, bool), Acc>();
            Acc Of(int actor, double t)
            {
                if (!rosterOf.TryGetValue(actor, out RosterEntry r)) return null;
                var key = (kits.KitAt(actor, t), r.Bot);
                if (!result.TryGetValue(key, out Acc acc)) result[key] = acc = new Acc();
                return acc;
            }

            foreach (TelemetryEvent e in log.Events)
            {
                if (!window.Contains(e.T)) continue;
                int owner = fileActor.GetValueOrDefault(e.File, -1);
                if (e.Name == TelemetryKeys.Death)
                {
                    Acc victimAcc = Of(owner, e.T);
                    if (victimAcc != null) victimAcc.Deaths++;
                    int killer = ReadInt(e.Data, TelemetryKeys.Killer, -1);
                    if (killer >= 0)
                    {
                        Acc killerAcc = Of(killer, e.T);
                        if (killerAcc != null) killerAcc.Kills++;
                    }
                    if (e.Data[TelemetryKeys.Assists] is JArray assists)
                        foreach (JToken token in assists)
                        {
                            if (token.Type == JTokenType.Null) continue;
                            Acc assistAcc = Of(token.ToObject<int>(), e.T);
                            if (assistAcc != null) assistAcc.Assists++;
                        }
                }
                else if (e.Name == TelemetryKeys.Hit || e.Name == TelemetryKeys.Dot)
                {
                    // A lethal Burn tick is also logged as a hit; its damage is already in the dot.
                    if (e.Name == TelemetryKeys.Hit && (e.Data[TelemetryKeys.Source]?.ToString() ?? "") == "Burn") continue;
                    double raw = ReadDouble(e.Data, TelemetryKeys.Raw, 0);
                    int attacker = ReadInt(e.Data, TelemetryKeys.Attacker, -1);
                    int victim = ReadInt(e.Data, TelemetryKeys.Victim, -1);
                    Acc dealer = attacker >= 0 ? Of(attacker, e.T) : null;
                    if (dealer != null) dealer.Dealt += raw;
                    Acc taker = victim >= 0 ? Of(victim, e.T) : null;
                    if (taker != null) taker.Taken += raw;
                }
                else if (e.Name == TelemetryKeys.Heal)
                {
                    double sum = 0;
                    if (e.Data[TelemetryKeys.HealTiers] is JArray tiers)
                        foreach (JToken token in tiers)
                            if (token.Type != JTokenType.Null) sum += token.ToObject<double>();
                    Acc healer = Of(owner, e.T);
                    if (healer != null) healer.Healing += sum;
                }
                else if (IsWindowStart(e))
                {
                    Acc user = Of(owner, e.T);
                    if (user == null) continue;
                    user.Uses++;
                    user.UsersOfWindow.Add(owner);
                }
            }
            return result;
        }

        public static int ReadInt(JObject data, string key, int fallback)
        {
            JToken token = data[key];
            return token != null && token.Type != JTokenType.Null ? token.ToObject<int>() : fallback;
        }

        private static double ReadDouble(JObject data, string key, double fallback)
        {
            JToken token = data[key];
            return token != null && token.Type != JTokenType.Null ? token.ToObject<double>() : fallback;
        }
    }
}
