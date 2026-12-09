using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Overpower.Dominion;
using Overpower.EditorTools.Telemetry;

namespace Overpower.Tests
{
    /// <summary>
    /// The kit version's report rows from hand-written match lines: who played which kit, what each kit's players bought and how far they levelled
    /// it, how often the X window was opened with an item carried, the most common final builds, the kills, damage and win rate per kit and tab,
    /// and Dominion's picks per break. A log without kit lines gives no kit rows and the old report.
    /// </summary>
    public class KitReportBuilderTests
    {
        private string root;
        private static readonly TimeWindow Whole = new TimeWindow(0, 1000, true);

        [SetUp]
        public void MakeRoot()
        {
            root = Path.Combine(Path.GetTempPath(), "KitReportBuilderTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void RemoveRoot()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        // ---------------------------------------------------------------- hand-written lines (single quotes become JSON's double quotes)

        private static string Num(double v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Session(int actor, string nick, int team, string mode = "Conquest 3v3v3") =>
            "{'e':'session','t':1,'schema':1,'m':'M1','a':" + actor + ",'nick':'" + nick + "','tm':" + team + ",'master':" + (actor == 1 ? "true" : "false") + ",'mode':'" + mode + "'}";

        private static string Sample(double t, int kit) =>
            "{'e':'sample','t':" + Num(t) + ",'bal':0,'alive':true,'zone':0,'tm':0,'w':1,'eq':-1,'mob':-1,'ult':-1,'abl':0,'rcl':0" + (kit >= 0 ? ",'kit':" + kit : "") + "}";

        private static string Respawn(double t, int kit) => "{'e':'respawn','t':" + Num(t) + ",'x':1,'z':1,'deadSec':5,'uaSpawn':false,'kit':" + kit + "}";

        private static string Buy(double t, int item, int level) =>
            "{'e':'purchase','t':" + Num(t) + ",'cat':'item','item':" + (1000 + item * 10 + level) + ",'price':0,'bal':0,'zone':0,'free':true}";

        private static string WindowStart(double t, params (int Item, int Level)[] carried) =>
            "{'e':'opKey','t':" + Num(t) + ",'state':'start','items':" + Code(carried) + ",'hp':100}";

        private static string Fired(double t, int item) => "{'e':'itemFx','t':" + Num(t) + ",'item':" + item + ",'mag':0.2}";

        private static string Death(double t, int killer, params int[] assists) =>
            "{'e':'death','t':" + Num(t) + ",'a':" + killer + ",'at':0,'w':1,'ab':-1,'assists':[" + string.Join(",", assists) + "],'x':1,'z':1,'timeAlive':10,'gold':0}";

        private static string Hit(double t, int attacker, int victim, double raw, string source = "Projectile") =>
            "{'e':'hit','t':" + Num(t) + ",'a':" + attacker + ",'v':" + victim + ",'src':'" + source + "','raw':" + Num(raw) + "}";

        private static string Dot(double t, int attacker, int victim, double raw) =>
            "{'e':'dot','t':" + Num(t) + ",'a':" + attacker + ",'v':" + victim + ",'raw':" + Num(raw) + "}";

        private static string Heal(double t, params double[] tiers) => "{'e':'heal','t':" + Num(t) + ",'tiers':[" + string.Join(",", tiers.Select(Num)) + "]}";

        private static int Code(params (int Item, int Level)[] carried)
        {
            int code = 0;
            for (int i = 0; i < carried.Length; i++) code |= ((carried[i].Item << 2) | carried[i].Level) << (8 * i);
            return code;
        }

        private TelemetryLog Load(params (string File, string[] Lines)[] files)
        {
            string folder = Path.Combine(root, "match");
            Directory.CreateDirectory(folder);
            foreach (var (file, lines) in files)
                File.WriteAllLines(Path.Combine(folder, file), lines.Select(l => l.Replace('\'', '"')));
            return TelemetryLog.Load(folder);
        }

        private static List<RosterEntry> Roster(params (int Actor, int Team, bool Bot)[] players) =>
            players.Select(p => new RosterEntry { Actor = p.Actor, Nick = "p" + p.Actor, Team = p.Team, Bot = p.Bot }).ToList();

        private static KitNames Names()
        {
            var names = new KitNames();
            names.Kits[3] = "Lazer Larry";
            names.Kits[5] = "Bruno Bounce";
            names.Items[6] = new ItemInfo { Name = "Coolant", Page = "Damage", PageOrder = 0 };
            names.Items[13] = new ItemInfo { Name = "Extra Plating", Page = "Durability", PageOrder = 1 };
            names.Items[14] = new ItemInfo { Name = "Overclock", Page = "Damage", PageOrder = 0 };
            return names;
        }

        private static KitScope WholeScope(int[] winners = null) => new KitScope { Key = "whole-match", Window = Whole, Winners = winners };

        // Actors 1 and 2 play kit 3 (team 0), actor 3 plays kit 5 (team 1), actor 4 is a bot (team 1, no kit).
        private TelemetryLog TwoKitsAndABot() => Load(
            ("1_a.jsonl", new[]
            {
                Session(1, "a", 0), Sample(10, 3),
                Buy(20, 14, 1), Buy(30, 14, 2), Buy(40, 14, 3), Buy(45, 6, 1),
                WindowStart(50, (14, 3), (6, 1)), Fired(52, 14),
                Hit(55, 1, 3, 30), Hit(56, 1, 3, 99, "Burn"), Dot(57, 1, 3, 10),
                Death(60, 3, 2),
            }),
            ("2_b.jsonl", new[]
            {
                Session(2, "b", 0), Sample(10, 3),
                Buy(20, 14, 1), Buy(25, 14, 2), Buy(26, 6, 1),
                WindowStart(70, (14, 2), (6, 1)), Hit(71, 2, 4, 20), Heal(72, 10, 5),
            }),
            ("3_c.jsonl", new[]
            {
                Session(3, "c", 1), Sample(10, 5), Buy(22, 13, 1), Death(80, 1),
            }),
            ("4_bot.jsonl", new[]
            {
                Session(4, "bot", 1), Sample(10, -1), Death(90, 2),
            }));

        private static List<RosterEntry> TwoKitsRoster() => Roster((1, 0, false), (2, 0, false), (3, 1, false), (4, 1, true));

        // ---------------------------------------------------------------- reading the lines

        [Test] public void ALogWithKitLinesHasKitsAndOneWithoutDoesNot()
        {
            Assert.IsTrue(KitReportBuilder.HasKits(TwoKitsAndABot()));
            string without = Path.Combine(root, "plain");
            Directory.CreateDirectory(without);
            File.WriteAllLines(Path.Combine(without, "1_a.jsonl"), new[] { Session(1, "a", 0), Sample(10, -1) }.Select(l => l.Replace('\'', '"')));
            TelemetryLog log = TelemetryLog.Load(without);
            Assert.IsFalse(KitReportBuilder.HasKits(log));
            Assert.IsNull(KitReportBuilder.Build(log, Roster((1, 0, false)), Whole, new[] { WholeScope() }, null, Names()));
        }

        [Test] public void ACarryCodeDecodesItemsAndLevelsAndSkipsEmptySlots()
        {
            List<KeyValuePair<int, int>> carry = KitReportBuilder.DecodeCarry(Code((14, 3), (6, 1)));
            CollectionAssert.AreEqual(new[] { 14, 6 }, carry.Select(p => p.Key));
            CollectionAssert.AreEqual(new[] { 3, 1 }, carry.Select(p => p.Value));
            Assert.AreEqual(0, KitReportBuilder.DecodeCarry(0).Count);
            Assert.AreEqual(1, KitReportBuilder.DecodeCarry(Code((14, 1), (14, 2))).Count, "an item named twice counts once");
        }

        [Test] public void APurchaseNumberDecodesToItemAndLevelAndAnythingElseIsNotAnItem()
        {
            Assert.IsTrue(KitReportBuilder.TryDecodePurchaseNumber(1133, out int item, out int level));
            Assert.AreEqual((13, 3), (item, level));
            Assert.IsFalse(KitReportBuilder.TryDecodePurchaseNumber(101, out _, out _), "an old armour level");
            Assert.IsFalse(KitReportBuilder.TryDecodePurchaseNumber(5, out _, out _), "a weapon number");
            Assert.IsFalse(KitReportBuilder.TryDecodePurchaseNumber(1140, out _, out _), "level 0");
        }

        [Test] public void TheKitHeldAtAMomentIsTheLastOneLoggedBeforeIt()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, "a", 0), Sample(10, 3), Respawn(100, 5), Sample(105, 5) }));
            KitTimeline kits = KitTimeline.From(log, log.Sessions.ToDictionary(s => s.File, s => s.Actor));
            Assert.AreEqual(3, kits.KitAt(1, 50));
            Assert.AreEqual(5, kits.KitAt(1, 100));
            Assert.AreEqual(3, kits.KitAt(1, 0), "before the first line it is the first kit logged");
            Assert.AreEqual(-1, kits.KitAt(9, 50), "a player with no kit line");
        }

        [Test] public void WhatAPlayerCarriesIsTheLastWindowSnapshotPlusLaterPurchases()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[]
            {
                Session(1, "a", 0), Buy(20, 14, 1), Buy(30, 14, 2), WindowStart(40, (14, 2)), Buy(50, 6, 1), Buy(60, 14, 3),
            }));
            ItemTimeline carries = ItemTimeline.From(log, log.Sessions.ToDictionary(s => s.File, s => s.Actor), Whole);
            Assert.AreEqual(1, carries.CarryAt(1, 25)[14]);
            Assert.AreEqual(2, carries.CarryAt(1, 35)[14]);
            Dictionary<int, int> end = carries.CarryAt(1, double.PositiveInfinity);
            Assert.AreEqual(3, end[14]);
            Assert.AreEqual(1, end[6]);
            Assert.AreEqual(0, carries.CarryAt(1, 10).Count);
        }

        [Test] public void APurchaseBeforeGoingLiveIsNotCarried()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, "a", 0), Buy(5, 14, 1), Buy(30, 6, 1) }));
            var live = new TimeWindow(10, 1000, true);
            ItemTimeline carries = ItemTimeline.From(log, log.Sessions.ToDictionary(s => s.File, s => s.Actor), live);
            Dictionary<int, int> end = carries.CarryAt(1, double.PositiveInfinity);
            Assert.IsFalse(end.ContainsKey(14));
            Assert.AreEqual(1, end[6]);
        }

        // ---------------------------------------------------------------- items by character

        [Test] public void EachKitCountsItsPlayersAndTheBotsSitApart()
        {
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { WholeScope() }, null, Names());
            Assert.AreEqual(2, report.Kits.Single(k => k.Kit == 3).Players);
            Assert.AreEqual("Lazer Larry", report.Kits.Single(k => k.Kit == 3).Name);
            Assert.AreEqual(1, report.Kits.Single(k => k.Kit == 5).Players);
            KitRow bots = report.Kits.Single(k => k.Bots);
            Assert.AreEqual(-1, bots.Kit);
            Assert.AreEqual("No kit (bots)", bots.Name);
            Assert.AreEqual(1, bots.Players);
        }

        [Test] public void AnItemShowsWhoBoughtItHowHighTheyWentAndHowOftenTheWindowCarriedIt()
        {
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { WholeScope() }, null, Names());
            KitItemRow overclock = report.Items.Single(r => r.Kit == 3 && r.Item == 14);
            Assert.AreEqual("Overclock", overclock.ItemName);
            Assert.AreEqual("Damage", overclock.Page);
            Assert.AreEqual(2, overclock.Players);
            Assert.AreEqual(2, overclock.Buyers);
            Assert.AreEqual(1.0, overclock.BoughtShare, 1e-9);
            Assert.AreEqual(2.5, overclock.AverageTopLevel.Value, 1e-9, "one buyer reached 3, the other 2");
            CollectionAssert.AreEqual(new[] { 0, 1, 1 }, overclock.TopLevelCounts);
            Assert.AreEqual(2, overclock.WindowUses, "both players opened the window with it carried");
            Assert.AreEqual(2, overclock.WindowPlayers);
            Assert.AreEqual(1, overclock.Fired);

            KitItemRow coolant = report.Items.Single(r => r.Kit == 3 && r.Item == 6);
            Assert.AreEqual(2, coolant.Buyers);
            Assert.AreEqual(1.0, coolant.AverageTopLevel.Value, 1e-9);
            Assert.AreEqual(2, coolant.WindowUses);
        }

        [Test] public void AnItemNobodyOfTheKitBoughtStillShowsWithZeroes()
        {
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { WholeScope() }, null, Names());
            KitItemRow plating = report.Items.Single(r => r.Kit == 3 && r.Item == 13);
            Assert.AreEqual(0, plating.Buyers);
            Assert.AreEqual(0.0, plating.BoughtShare, 1e-9);
            Assert.IsNull(plating.AverageTopLevel);
            Assert.AreEqual(0, plating.WindowUses);
            KitItemRow bruno = report.Items.Single(r => r.Kit == 5 && r.Item == 13);
            Assert.AreEqual(1, bruno.Buyers);
        }

        [Test] public void ItemsAreListedByPageThenNumberAndBotsOnlyShowItemsTheyUsed()
        {
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { WholeScope() }, null, Names());
            CollectionAssert.AreEqual(new[] { 6, 14, 13 }, report.Items.Where(r => r.Kit == 3).Select(r => r.Item), "Damage page (6, 14) before the Durability page (13)");
            Assert.AreEqual(0, report.Items.Count(r => r.Bots), "the bot bought and carried nothing");
        }

        [Test] public void TheMostCommonFinalBuildIsRankedFirstAndEachRankCountsItsPlayers()
        {
            // Three kit-3 players: two end with Overclock 3 + Coolant 1, one with Overclock 1.
            TelemetryLog log = Load(
                ("1_a.jsonl", new[] { Session(1, "a", 0), Sample(10, 3), Buy(20, 14, 1), Buy(21, 14, 2), Buy(22, 14, 3), Buy(23, 6, 1) }),
                ("2_b.jsonl", new[] { Session(2, "b", 0), Sample(10, 3), Buy(20, 14, 1) }),
                ("3_c.jsonl", new[] { Session(3, "c", 0), Sample(10, 3), Buy(20, 14, 1), Buy(21, 14, 2), Buy(22, 14, 3), Buy(23, 6, 1) }));
            KitReportData report = KitReportBuilder.Build(log, Roster((1, 0, false), (2, 0, false), (3, 0, false)), Whole, new[] { WholeScope() }, null, Names());
            List<KitBuildRow> builds = report.FinalBuilds.Where(b => b.Kit == 3).OrderBy(b => b.Rank).ToList();
            Assert.AreEqual(2, builds.Count);
            Assert.AreEqual("Coolant 1 + Overclock 3", builds[0].Build);
            Assert.AreEqual("6:1,14:3", builds[0].Key);
            Assert.AreEqual(2, builds[0].Players);
            Assert.AreEqual(3, builds[0].KitPlayers);
            Assert.AreEqual("Overclock 1", builds[1].Build);
            Assert.AreEqual(1, builds[1].Players);
        }

        [Test] public void APlayerWhoBoughtNothingEndsWithNoItems()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, "a", 0), Sample(10, 3) }));
            KitReportData report = KitReportBuilder.Build(log, Roster((1, 0, false)), Whole, new[] { WholeScope() }, null, Names());
            Assert.AreEqual("no items", report.FinalBuilds.Single(b => b.Kit == 3).Build);
        }

        // ---------------------------------------------------------------- per kit and tab

        [Test] public void KillsDeathsAssistsDamageAndHealingAreCountedForTheKitHeldAtThatMoment()
        {
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { WholeScope() }, null, Names());
            KitPerformanceRow larry = report.Performance.Single(r => r.Scope == "whole-match" && r.Kit == 3);
            Assert.AreEqual(2, larry.Players);
            Assert.AreEqual(2, larry.Kills, "actor 1 killed actor 3 (t=80) and actor 2 killed the bot (t=90)");
            Assert.AreEqual(1, larry.Deaths);
            Assert.AreEqual(1, larry.Assists);
            Assert.AreEqual(60.0, larry.DamageDealt, 1e-6, "30 projectile + 10 burn from the dot, the Burn hit line left out, + 20 from the other player");
            Assert.AreEqual(0.0, larry.DamageTaken, 1e-6);
            Assert.AreEqual(15.0, larry.Healing, 1e-6);
            Assert.AreEqual(2, larry.WindowUses);

            KitPerformanceRow bruno = report.Performance.Single(r => r.Scope == "whole-match" && r.Kit == 5);
            Assert.AreEqual(1, bruno.Kills);
            Assert.AreEqual(1, bruno.Deaths);
            Assert.AreEqual(40.0, bruno.DamageTaken, 1e-6);

            KitPerformanceRow bots = report.Performance.Single(r => r.Bots);
            Assert.AreEqual(1, bots.Deaths);
            Assert.AreEqual(20.0, bots.DamageTaken, 1e-6);
        }

        [Test] public void AKitSwitchedForMidMatchIsCreditedWithEachKitsOwnDeaths()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[]
            {
                Session(1, "a", 0), Sample(10, 3), Death(60, 9), Respawn(100, 5), Sample(105, 5), Death(120, 9),
            }));
            KitReportData report = KitReportBuilder.Build(log, Roster((1, 0, false)), Whole, new[] { WholeScope() }, null, Names());
            Assert.AreEqual(1, report.Performance.Single(r => r.Kit == 3).Deaths);
            Assert.AreEqual(1, report.Performance.Single(r => r.Kit == 5).Deaths);
        }

        [Test] public void WinRateIsThePlayersOnAWinningTeamAndBlankWhereNothingWasDecided()
        {
            var scopes = new[]
            {
                WholeScope(new[] { 0 }),
                new KitScope { Key = "phase-1", Window = Whole, Winners = null },
            };
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, scopes, null, Names());
            KitPerformanceRow larry = report.Performance.Single(r => r.Scope == "whole-match" && r.Kit == 3);
            Assert.AreEqual(2, larry.Wins);
            Assert.AreEqual(2, larry.Decided);
            Assert.AreEqual(1.0, larry.WinRate.Value, 1e-9);
            Assert.AreEqual(0.0, report.Performance.Single(r => r.Scope == "whole-match" && r.Kit == 5).WinRate.Value, 1e-9);
            KitPerformanceRow phase = report.Performance.Single(r => r.Scope == "phase-1" && r.Kit == 3);
            Assert.IsNull(phase.WinRate);
            Assert.AreEqual(0, phase.Decided);
        }

        [Test] public void ATabOnlyCountsWhatHappenedInsideItsWindow()
        {
            var late = new KitScope { Key = "round-2", Window = new TimeWindow(65, 1000, true) };
            KitReportData report = KitReportBuilder.Build(TwoKitsAndABot(), TwoKitsRoster(), Whole, new[] { late }, null, Names());
            KitPerformanceRow larry = report.Performance.Single(r => r.Kit == 3);
            Assert.AreEqual(1, larry.WindowUses, "only the window opened at 70");
            Assert.AreEqual(0, larry.Deaths, "the death at 60 is before the tab");
            Assert.AreEqual(20.0, larry.DamageDealt, 1e-6);
        }

        [Test] public void ARosterEntryIsAnnotatedWithItsMainKit()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, "a", 0), Sample(10, 3), Sample(15, 5), Sample(20, 5), Respawn(25, 5) }));
            List<RosterEntry> roster = Roster((1, 0, false), (2, 1, true));
            KitReportData report = KitReportBuilder.Build(log, roster, Whole, new[] { WholeScope() }, null, Names());
            KitReportBuilder.AnnotateRoster(roster, report.KitLines, Whole, Names());
            Assert.AreEqual(5, roster[0].Kit);
            Assert.AreEqual("Bruno Bounce", roster[0].KitName);
            Assert.AreEqual(-1, roster[1].Kit);
            Assert.AreEqual("No kit (bots)", roster[1].KitName);
        }

        // ---------------------------------------------------------------- Dominion picks per break

        [Test] public void DominionPicksAreGroupedByTheBreakTheyWereMadeIn()
        {
            int[] teams = { 0, 1 };
            DominionRoundTimeline rounds = DominionRoundTimeline.From(new[]
            {
                (10.0, DominionMarkerNotes.BreakStart(1)), (20.0, DominionMarkerNotes.RoundStart(1)),
                (80.0, DominionMarkerNotes.RoundEnd(1, 0, teams, new[] { 100, 20 })),
                (90.0, DominionMarkerNotes.BreakStart(2)), (100.0, DominionMarkerNotes.RoundStart(2)),
            });
            TelemetryLog log = Load(
                ("1_a.jsonl", new[] { Session(1, "a", 0, "Dominion 2v2"), Sample(10, 3), Buy(12, 14, 1), Buy(92, 14, 2), Buy(93, 6, 1) }),
                ("2_b.jsonl", new[] { Session(2, "b", 0, "Dominion 2v2"), Sample(10, 3), Buy(13, 14, 1), Buy(94, 13, 1) }));
            KitReportData report = KitReportBuilder.Build(log, Roster((1, 0, false), (2, 0, false)), new TimeWindow(10, 1000, true), new[] { WholeScope() }, rounds, Names());

            KitPickRow first = report.BreakPicks.Single(p => p.Round == 1 && p.Item == 14);
            Assert.AreEqual(2, first.Picks);
            Assert.AreEqual(0, first.Upgrades);
            Assert.AreEqual(2, first.Buyers);
            Assert.AreEqual("Lazer Larry", first.KitName);

            KitPickRow upgrade = report.BreakPicks.Single(p => p.Round == 2 && p.Item == 14);
            Assert.AreEqual(1, upgrade.Picks);
            Assert.AreEqual(1, upgrade.Upgrades, "level 2 raises the item bought in the first break");
            Assert.AreEqual(1, report.BreakPicks.Count(p => p.Round == 1), "round 1: Overclock only");
            Assert.AreEqual(3, report.BreakPicks.Count(p => p.Round == 2), "round 2: Overclock, Coolant, Extra Plating");
        }

        // ---------------------------------------------------------------- through the whole report

        private string KitMatchFolder(string folderName)
        {
            string folder = Path.Combine(root, folderName);
            Directory.CreateDirectory(folder);
            int[] teams = { 0, 1 };
            string M(double t, string note) => "{'e':'marker','t':" + Num(t) + ",'a':1,'note':'" + note + "'}";
            File.WriteAllLines(Path.Combine(folder, "1_Kim.jsonl"), new[]
            {
                "{'e':'session','t':1,'schema':1,'m':'M1','a':1,'nick':'Kim','tm':0,'master':true,'mode':'Dominion 2v2','map':'Dominion 2v2','teamSize':2,'tuning':{}}",
                "{'e':'join','t':1.5,'a':1,'tm':0,'nick':'Kim','kit':3}",
                "{'e':'phase','t':2,'num':0,'remain':[]}",
                "{'e':'phase','t':10,'num':2,'remain':[0,1]}",
                M(10, DominionMarkerNotes.BreakStart(1)),
                Buy(12, 14, 1),
                M(20, DominionMarkerNotes.RoundStart(1)),
                Sample(30, 3),
                WindowStart(40, (14, 1)),
                M(80, DominionMarkerNotes.RoundEnd(1, 0, teams, new[] { 50, 20 })),
                M(80, DominionMarkerNotes.MatchOver(0, teams, new[] { 2, 0 })),
            }.Select(l => l.Replace('\'', '"')));
            return folder;
        }

        [Test] public void AKitMatchGetsTheKitSectionsAndTheRosterAndBuildsNameTheKit()
        {
            string folder = KitMatchFolder("2026-01-02_0304_Dominion-2v2_Test-lobby");
            TelemetryLog log = TelemetryLog.Load(folder);
            ModeReport report = ModeReportBuilder.Build(log, ReportMode.Dominion2v2, TelemetryAggregator.BuildSet(log), Names());

            Assert.IsNotNull(report.KitReport);
            ReportTab whole = report.Tabs.Single(t => t.Key == "whole-match");
            CollectionAssert.Contains(whole.Sections, "kits");
            CollectionAssert.Contains(whole.Sections, "items");
            ReportTab round = report.Tabs.Single(t => t.Key == "round-1");
            CollectionAssert.Contains(round.Sections, "kits");
            CollectionAssert.DoesNotContain(round.Sections, "items", "the items are a whole-match section");
            Assert.AreEqual("Lazer Larry", report.Roster.Single().KitName);
            BuildRow build = report.DominionReport.Builds.Single(b => b.Round == 1);
            Assert.AreEqual(3, build.Kit);
            Assert.AreEqual("Overclock 1", build.Items);
            KitPerformanceRow row = report.KitReport.Performance.Single(r => r.Scope == "whole-match");
            Assert.AreEqual(1.0, row.WinRate.Value, 1e-9, "Orange won the match");
        }

        [Test] public void ALogWithoutKitsGivesTheOldReport()
        {
            string folder = Path.Combine(root, "2026-01-02_0304_Dominion-2v2_Plain");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "1_Kim.jsonl"), new[]
            {
                "{'e':'session','t':1,'schema':1,'m':'M1','a':1,'nick':'Kim','tm':0,'master':true,'mode':'Dominion 2v2','map':'Dominion 2v2','teamSize':2,'tuning':{}}",
                "{'e':'phase','t':2,'num':0,'remain':[]}",
                "{'e':'phase','t':10,'num':2,'remain':[0,1]}",
                Sample(30, -1),
            }.Select(l => l.Replace('\'', '"')));
            TelemetryLog log = TelemetryLog.Load(folder);
            ModeReport report = ModeReportBuilder.Build(log, ReportMode.Dominion2v2, TelemetryAggregator.BuildSet(log), Names());
            Assert.IsNull(report.KitReport);
            Assert.IsFalse(report.Tabs.Any(t => t.Sections.Contains("kits") || t.Sections.Contains("items")));
            Assert.AreEqual("", report.Roster.Single().KitName);
        }

        [Test] public void TheKitMatchWritesItsPageSectionsAndCsvFiles()
        {
            string folder = KitMatchFolder("2026-01-02_0304_Dominion-2v2_Kits");
            string html = File.ReadAllText(TelemetryMenu.BuildReport(folder, false));
            StringAssert.Contains("id='section-items-whole-match'", html);
            StringAssert.Contains("id='section-kits-round-1'", html);
            StringAssert.Contains("\"kitReport\":{", html);
            string csv = Path.Combine(folder, "csv", "whole_match");
            foreach (string file in new[] { "kits.csv", "kit_performance.csv", "kit_items.csv", "kit_final_builds.csv", "kit_break_picks.csv" })
                Assert.IsTrue(File.Exists(Path.Combine(csv, file)), file);
            StringAssert.Contains("kitName", File.ReadAllText(Path.Combine(csv, "roster.csv")));
            StringAssert.Contains("items", File.ReadAllText(Path.Combine(csv, "builds.csv")));
        }

        [Test] public void ALogWithoutKitsWritesNoKitFilesAndTheOldRosterColumns()
        {
            string folder = Path.Combine(root, "2026-01-02_0304_Dominion-2v2_PlainCsv");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "1_Kim.jsonl"), new[]
            {
                "{'e':'session','t':1,'schema':1,'m':'M1','a':1,'nick':'Kim','tm':0,'master':true,'mode':'Dominion 2v2','map':'Dominion 2v2','teamSize':2,'tuning':{}}",
                "{'e':'phase','t':2,'num':0,'remain':[]}",
                "{'e':'phase','t':10,'num':2,'remain':[0,1]}",
                Sample(30, -1),
            }.Select(l => l.Replace('\'', '"')));
            TelemetryMenu.BuildReport(folder, false);
            string csv = Path.Combine(folder, "csv", "whole_match");
            Assert.IsFalse(File.Exists(Path.Combine(csv, "kit_items.csv")));
            Assert.IsFalse(File.ReadAllText(Path.Combine(csv, "roster.csv")).Contains("kitName"));
        }
    }
}
