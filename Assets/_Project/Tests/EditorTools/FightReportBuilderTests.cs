using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Overpower.EditorTools.Telemetry;

namespace Overpower.Tests
{
    /// <summary>
    /// The pace numbers from hand-written match lines: time to kill (the fight starts at the first damage after 3 s without any), the average life
    /// per team, the overheat lock-outs, the stalemate check and the summary.json a script reads. Actor 1 (team 0) and actor 2 (team 1) are people
    /// on kits 3 and 5, actor 3 (team 1) is a bot without a kit.
    /// </summary>
    public class FightReportBuilderTests
    {
        private string root;
        private static readonly TimeWindow Whole = new TimeWindow(0, 600, true);

        [SetUp]
        public void MakeRoot()
        {
            root = Path.Combine(Path.GetTempPath(), "FightReportBuilderTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void RemoveRoot()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static string Num(double v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Session(int actor, int team, string mode = "Conquest 3v3v3") =>
            "{'e':'session','t':1,'schema':1,'m':'M1','a':" + actor + ",'nick':'p" + actor + "','tm':" + team + ",'master':" + (actor == 1 ? "true" : "false") + ",'mode':'" + mode + "'}";

        private static string Sample(double t, int kit) =>
            "{'e':'sample','t':" + Num(t) + ",'bal':0,'alive':true,'zone':0,'tm':0,'w':1" + (kit >= 0 ? ",'kit':" + kit : "") + "}";

        private static string Hit(double t, int attacker, int victim, string source = "Projectile") =>
            "{'e':'hit','t':" + Num(t) + ",'a':" + attacker + ",'v':" + victim + ",'src':'" + source + "','raw':10}";

        private static string Dot(double t, int attacker, int victim) => "{'e':'dot','t':" + Num(t) + ",'a':" + attacker + ",'v':" + victim + ",'raw':4}";

        private static string Death(double t, int killer) =>
            "{'e':'death','t':" + Num(t) + ",'a':" + killer + ",'at':0,'w':1,'ab':-1,'assists':[],'x':1,'z':1,'timeAlive':10,'gold':0}";

        private static string Respawn(double t) => "{'e':'respawn','t':" + Num(t) + ",'x':1,'z':1,'deadSec':5,'uaSpawn':false}";

        private static string Overheat(double t, string state = "silenced") => "{'e':'overheat','t':" + Num(t) + ",'state':'" + state + "','w':1}";

        private static string Owner(double t, int zone, int team) =>
            "{'e':'ownership','t':" + Num(t) + ",'zone':" + zone + ",'tier':1,'old':-1,'new':" + team + ",'since':" + Num(t) + "}";

        private TelemetryLog Load(params (string File, string[] Lines)[] files)
        {
            string folder = Path.Combine(root, "match");
            Directory.CreateDirectory(folder);
            foreach (var (file, lines) in files)
                File.WriteAllLines(Path.Combine(folder, file), lines.Select(l => l.Replace('\'', '"')));
            return TelemetryLog.Load(folder);
        }

        private static List<RosterEntry> Roster() => new List<RosterEntry>
        {
            new RosterEntry { Actor = 1, Nick = "p1", Team = 0 },
            new RosterEntry { Actor = 2, Nick = "p2", Team = 1 },
            new RosterEntry { Actor = 3, Nick = "p3", Team = 1, Bot = true },
        };

        private static KitNames Names()
        {
            var names = new KitNames();
            names.Kits[3] = "Lazer Larry";
            names.Kits[5] = "Bruno Bounce";
            return names;
        }

        private static List<ReportTab> Tabs() => new List<ReportTab>
        {
            new ReportTab { Key = "whole-match", Label = "Whole match", Start = 0, End = 600 },
            new ReportTab { Key = "round-1", Label = "Round 1", Start = 100, End = 130 },
        };

        private static List<(string Label, double Start, double End)> MatchSpan() => new List<(string, double, double)> { ("Match", 0, 600) };

        // Actor 1 dies at 105 (fight from 100: the hit at 90 is 10 s earlier), at 133 (fight from 130) and at 160 (no damage: skipped, the circle's
        // hit at 158 is not damage); actor 2 dies at 206 (the hit at 197 is exactly 3 s before the one at 200, so the fight starts at 200).
        private TelemetryLog Match() => Load(
            ("1_a.jsonl", new[]
            {
                Session(1, 0), Sample(10, 3),
                Hit(90, 3, 1), Hit(100, 2, 1), Hit(102, 2, 1), Dot(103.5, 2, 1), Hit(105, 2, 1), Death(105, 2),
                Respawn(120), Hit(130, 3, 1), Hit(132, 3, 1), Death(133, 3),
                Respawn(150), Hit(158, -1, 1, "SuddenDeath"), Death(160, -1),
                Overheat(70),
            }),
            ("2_b.jsonl", new[]
            {
                Session(2, 1), Sample(10, 5),
                Overheat(50), Overheat(55, "recovered"), Hit(197, 1, 2), Hit(200, 1, 2), Hit(201.5, 1, 2), Hit(204, 1, 2), Death(206, 1),
                Respawn(220), Overheat(300),
            }),
            ("3_bot.jsonl", new[]
            {
                Session(3, 1), Sample(10, -1), Overheat(400),
            }));

        private FightReport Build(TelemetryLog log, IReadOnlyList<(string Label, double Start, double End)> spans = null) =>
            FightReportBuilder.Build(log, Roster(), Whole, Tabs(), spans ?? MatchSpan(), Names());

        private static FightScope Scope(FightReport report, string key) => report.Scopes.Single(s => s.Scope == key);

        // ---------------------------------------------------------------- time to kill

        [Test] public void TheFightStartsAtTheFirstDamageAfterThreeQuietSecondsAndTheDeathEndsIt()
        {
            FightGroup all = Scope(Build(Match()), "whole-match").All;
            Assert.AreEqual(3, all.TtkCount);
            Assert.AreEqual((5.0 + 3.0 + 6.0) / 3.0, all.AverageTtk.Value, 1e-9);
            Assert.AreEqual(5.0, all.MedianTtk.Value, 1e-9);
        }

        [Test] public void ADeathWithNoDamageBeforeItIsLeftOutAndCounted()
        {
            FightGroup all = Scope(Build(Match()), "whole-match").All;
            Assert.AreEqual(1, all.SkippedDeaths, "the death at 160: only the sudden-death circle hit, and not within 3 s");
        }

        [Test] public void ADeathLongAfterTheLastHitHasNoFightEither()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, 0), Sample(10, 3), Hit(100, 2, 1), Death(110, 2) }));
            FightGroup all = Scope(Build(log), "whole-match").All;
            Assert.AreEqual(0, all.TtkCount);
            Assert.AreEqual(1, all.SkippedDeaths);
            Assert.IsNull(all.AverageTtk);
        }

        [Test] public void DamageBeforeTheLastRespawnIsNotPartOfTheFight()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, 0), Sample(10, 3), Hit(100, 2, 1), Death(101, 2), Respawn(102), Death(103, 2) }));
            FightGroup all = Scope(Build(log), "whole-match").All;
            Assert.AreEqual(1, all.TtkCount, "the second death had no damage since the respawn");
            Assert.AreEqual(1.0, all.AverageTtk.Value, 1e-9);
            Assert.AreEqual(1, all.SkippedDeaths);
        }

        [Test] public void TheTimeToKillIsSplitByTheKillersKitBotsLast()
        {
            List<KitTtkRow> rows = Scope(Build(Match()), "whole-match").All.TtkByKit;
            CollectionAssert.AreEqual(new[] { "Lazer Larry", "Bruno Bounce", "No kit (bots)" }, rows.Select(r => r.Name));
            Assert.AreEqual(6.0, rows[0].Average, 1e-9, "actor 1 (kit 3) killed actor 2");
            Assert.AreEqual(5.0, rows[1].Average, 1e-9, "actor 2 (kit 5) killed actor 1");
            Assert.AreEqual(3.0, rows[2].Average, 1e-9, "the bot killed actor 1");
            Assert.IsTrue(rows[2].Bots);
        }

        [Test] public void ALogWithoutKitsHasNoKitRows()
        {
            TelemetryLog log = Load(("1_a.jsonl", new[] { Session(1, 0), Sample(10, -1), Hit(100, 2, 1), Death(101, 2) }));
            FightReport report = Build(log);
            Assert.IsFalse(report.HasKits);
            Assert.AreEqual(1, Scope(report, "whole-match").All.TtkCount);
            Assert.AreEqual(0, Scope(report, "whole-match").All.TtkByKit.Count);
        }

        [Test] public void HumansAndBotsAreSplitByTheVictim()
        {
            TelemetryLog log = Load(
                ("1_a.jsonl", new[] { Session(1, 0), Sample(10, 3), Hit(100, 3, 1), Death(102, 3) }),
                ("3_bot.jsonl", new[] { Session(3, 1), Sample(10, -1), Hit(200, 1, 3), Hit(201, 1, 3), Death(204, 1) }));
            FightScope scope = Scope(Build(log), "whole-match");
            Assert.AreEqual(2, scope.All.TtkCount);
            Assert.AreEqual(2.0, scope.Humans.AverageTtk.Value, 1e-9);
            Assert.AreEqual(1, scope.Humans.TtkCount);
            Assert.AreEqual(4.0, scope.Bots.AverageTtk.Value, 1e-9);
            Assert.AreEqual(1, scope.Bots.TtkCount);
        }

        [Test] public void ATabCountsOnlyTheDeathsInsideItsWindow()
        {
            FightScope round = Scope(Build(Match()), "round-1");
            Assert.AreEqual(1, round.All.TtkCount);
            Assert.AreEqual(5.0, round.All.AverageTtk.Value, 1e-9);
        }

        // ---------------------------------------------------------------- lives

        [Test] public void ALifeRunsFromGoingLiveOrARespawnToTheDeathOrTheEndOfThePlayersLog()
        {
            List<TeamLifeRow> lives = Scope(Build(Match()), "whole-match").All.Lives;
            Assert.AreEqual(2, lives.Count);
            Assert.AreEqual(0, lives[0].Team);
            Assert.AreEqual(3, lives[0].Lives);
            Assert.AreEqual((105.0 + 13.0 + 10.0) / 3.0, lives[0].AverageSeconds, 1e-9);
            Assert.AreEqual(1, lives[1].Team);
            Assert.AreEqual(3, lives[1].Lives, "actor 2: 0 to 206 and 220 to 300; the bot: 0 to 400");
            Assert.AreEqual((206.0 + 80.0 + 400.0) / 3.0, lives[1].AverageSeconds, 1e-9);
        }

        [Test] public void TheHumansLivesLeaveTheBotOut()
        {
            FightScope scope = Scope(Build(Match()), "whole-match");
            TeamLifeRow team1 = scope.Humans.Lives.Single(l => l.Team == 1);
            Assert.AreEqual(2, team1.Lives);
            Assert.AreEqual(143.0, team1.AverageSeconds, 1e-9);
            Assert.AreEqual(400.0, scope.Bots.Lives.Single().AverageSeconds, 1e-9);
        }

        [Test] public void ATabClipsEachLifeToItsWindow()
        {
            List<TeamLifeRow> lives = Scope(Build(Match()), "round-1").All.Lives;
            Assert.AreEqual(2, lives.Single(l => l.Team == 0).Lives);
            Assert.AreEqual(7.5, lives.Single(l => l.Team == 0).AverageSeconds, 1e-9, "100 to 105 and 120 to 130");
            Assert.AreEqual(30.0, lives.Single(l => l.Team == 1).AverageSeconds, 1e-9);
        }

        // ---------------------------------------------------------------- overheats

        [Test] public void OnlyTheLockOutCountsAsAnOverheatNotTheRecovery()
        {
            FightScope scope = Scope(Build(Match()), "whole-match");
            Assert.AreEqual(4, scope.All.Overheats);
            Assert.AreEqual(3, scope.Humans.Overheats);
            Assert.AreEqual(1, scope.Bots.Overheats);
            Assert.AreEqual(0.4, scope.All.OverheatsPerMinute, 1e-9, "4 in the 10 minutes of the tab");
            Assert.AreEqual(4.0 / ((128.0 + 286.0 + 400.0) / 60.0), scope.All.OverheatsPerPlayerMinute, 1e-9);
            Assert.AreEqual(0, Scope(Build(Match()), "round-1").All.Overheats);
        }

        [Test] public void TheOverheatsAreSplitByTheKitHeld()
        {
            List<KitOverheatRow> rows = Scope(Build(Match()), "whole-match").All.OverheatByKit;
            CollectionAssert.AreEqual(new[] { "Lazer Larry", "Bruno Bounce", "No kit (bots)" }, rows.Select(r => r.Name));
            CollectionAssert.AreEqual(new[] { 1, 2, 1 }, rows.Select(r => r.Overheats));
            Assert.AreEqual(1.0 / (128.0 / 60.0), rows[0].PerPlayerMinute, 1e-9);
            Assert.AreEqual(0.2, rows[1].PerMinute, 1e-9);
        }

        // ---------------------------------------------------------------- stalemates

        private FightReport Stalemates(IReadOnlyList<(string, double, double)> spans, params string[] ownerLines) =>
            Build(Load(("1_a.jsonl", new[] { Session(1, 0), Sample(10, 3) }.Concat(ownerLines).ToArray())), spans);

        [Test] public void ThreeMinutesWithoutAZoneChangingOwnerIsAStalemateAndIsListedWithItsStartAndLength()
        {
            FightReport report = Stalemates(MatchSpan(), Owner(100, 1, 0), Owner(250, 2, 1), Owner(480, 3, 0));
            Assert.IsTrue(report.Stalemate);
            StalemateStretch stretch = report.Stalemates.Single();
            Assert.AreEqual(250.0, stretch.StartT, 1e-9);
            Assert.AreEqual(230.0, stretch.Seconds, 1e-9);
            Assert.AreEqual("Match", stretch.Label);
            Assert.AreEqual(230.0, report.LongestNoChangeSeconds, 1e-9);
        }

        [Test] public void ChangesEveryHundredSecondsAreNoStalemate()
        {
            FightReport report = Stalemates(MatchSpan(), Owner(100, 1, 0), Owner(200, 2, 1), Owner(300, 1, 1), Owner(400, 2, 0), Owner(500, 3, 0));
            Assert.IsFalse(report.Stalemate);
            Assert.AreEqual(0, report.Stalemates.Count);
            Assert.AreEqual(100.0, report.LongestNoChangeSeconds, 1e-9);
        }

        [Test] public void ExactlyThreeMinutesCounts()
        {
            FightReport report = Stalemates(MatchSpan(), Owner(180, 1, 0), Owner(300, 2, 1), Owner(400, 2, 0), Owner(500, 3, 0));
            Assert.IsTrue(report.Stalemate);
            Assert.AreEqual(180.0, report.Stalemates.Single().Seconds, 1e-9);
            Assert.AreEqual(0.0, report.Stalemates.Single().StartT, 1e-9);
        }

        [Test] public void AMatchWithNoOwnerChangeAtAllIsOneStretchTheLengthOfTheLivePlay()
        {
            FightReport report = Stalemates(MatchSpan());
            Assert.AreEqual(600.0, report.Stalemates.Single().Seconds, 1e-9);
        }

        [Test] public void ABreakBetweenDominionRoundsIsNotCounted()
        {
            var rounds = new List<(string, double, double)> { ("Round 1", 0, 100), ("Round 2", 160, 400) };
            FightReport report = Stalemates(rounds, Owner(50, 1, 0), Owner(170, 2, 1));
            StalemateStretch stretch = report.Stalemates.Single();
            Assert.AreEqual("Round 2", stretch.Label);
            Assert.AreEqual(170.0, stretch.StartT, 1e-9);
            Assert.AreEqual(230.0, stretch.Seconds, 1e-9);
        }

        // ---------------------------------------------------------------- summary.json

        [Test] public void TheSummaryHoldsTheNumbersAScriptNeeds()
        {
            FightReport fights = Stalemates(MatchSpan(), Owner(100, 1, 0), Owner(250, 2, 1), Owner(480, 3, 0));
            var report = new ModeReport { LengthSeconds = 600, FightReport = fights, ConquestReport = new ConquestData { Winner = 1 } };
            JObject summary = JObject.Parse(FightReportBuilder.SummaryJson(report));
            Assert.AreEqual(600.0, summary.Value<double>("matchSeconds"), 1e-9);
            Assert.IsTrue(summary.Value<bool>("stalemate"));
            Assert.AreEqual(230.0, summary.Value<double>("longestNoOwnerChangeSeconds"), 1e-9);
            Assert.AreEqual(1, summary.Value<int>("winner"));
            Assert.AreEqual(JTokenType.Null, summary["averageTtkSeconds"].Type, "no fights in this log");
            Assert.IsNotNull(summary["averageLifeSecondsByTeam"]);
            Assert.AreEqual(0, summary.Value<int>("overheats"));
        }

        [Test] public void TheSummaryNamesNoWinnerAsNullAndTheKillNumbersFromTheMatch()
        {
            var report = new ModeReport { LengthSeconds = 600, FightReport = Build(Match()) };
            JObject summary = JObject.Parse(FightReportBuilder.SummaryJson(report));
            Assert.AreEqual(JTokenType.Null, summary["winner"].Type);
            Assert.AreEqual(4.67, summary.Value<double>("averageTtkSeconds"), 1e-9);
            Assert.AreEqual(5.0, summary.Value<double>("medianTtkSeconds"), 1e-9);
            Assert.AreEqual(3, summary.Value<int>("kills"));
            Assert.AreEqual(4, summary.Value<int>("overheats"));
            Assert.AreEqual(42.67, summary["averageLifeSecondsByTeam"].Value<double>("0"), 1e-9);
            Assert.AreEqual(228.67, summary["averageLifeSecondsByTeam"].Value<double>("1"), 1e-9);
        }

        [Test] public void TheSummaryCarriesWhenBuildsWereFinished()
        {
            var report = new ModeReport
            {
                LengthSeconds = 1000, FightReport = Build(Match()),
                BuildTiming = BuildTiming.From(new[] { (1, 300.0), (1, 700.0), (2, 500.0) }, 0.0, 600.0),
            };
            JObject summary = JObject.Parse(FightReportBuilder.SummaryJson(report));
            Assert.AreEqual(600.0, summary.Value<double>("averageFullBuildSeconds"), 1e-9);
            Assert.AreEqual(2, summary.Value<int>("fullBuildPlayers"));
            Assert.AreEqual(600.0, summary.Value<double>("twoTeamsAtSeconds"), 1e-9);
            Assert.AreEqual(0.0, summary["lastUpgradesAfterTwoTeamsSeconds"][0].Value<double>(), 1e-9, "(100 + -100) / 2");
            Assert.AreEqual(-300.0, summary["lastUpgradesAfterTwoTeamsSeconds"][1].Value<double>(), 1e-9);
            Assert.AreEqual(JTokenType.Null, summary["lastUpgradesAfterTwoTeamsSeconds"][2].Type);
        }

        [Test] public void TheSummaryCarriesEachTeamsKitsAndEveryRoundsWinnersAndPoints()
        {
            var report = new ModeReport
            {
                LengthSeconds = 600, FightReport = Build(Match()),
                Roster = new List<RosterEntry> { new RosterEntry { Actor = 1, Team = 0, Kit = 4 }, new RosterEntry { Actor = 2, Team = 0, Kit = 1 },
                                                 new RosterEntry { Actor = 3, Team = 1, Kit = 3 } },
                DominionReport = new DominionData { Winner = 0 },
            };
            var round = new RoundRow { Number = 1, Winners = new[] { 1 } };
            round.Points[0] = 120; round.Points[1] = 300;
            report.DominionReport.Rounds.Add(round);
            JObject summary = JObject.Parse(FightReportBuilder.SummaryJson(report));
            CollectionAssert.AreEqual(new[] { 1, 4 }, summary["kitsByTeam"]["0"].ToObject<int[]>(), "sorted kit ids");
            CollectionAssert.AreEqual(new[] { 3 }, summary["kitsByTeam"]["1"].ToObject<int[]>());
            Assert.AreEqual(1, summary["rounds"][0].Value<int>("round"));
            CollectionAssert.AreEqual(new[] { 1 }, summary["rounds"][0]["winners"].ToObject<int[]>());
            Assert.AreEqual(300, summary["rounds"][0]["points"].Value<int>("1"));
        }

        [Test] public void TheSummarySaysHowEachRoundEndedAndWhetherASuddenDeathSettledTheMatch()
        {
            var report = new ModeReport
            {
                LengthSeconds = 900, FightReport = Build(Match()),
                DominionReport = new DominionData { Winner = 2, SuddenDeath = new SuddenDeathData { Teams = new[] { 0, 1, 2 }, Winner = 2, ForRound = 0 } },
            };
            var round = new RoundRow { Number = 3, Winners = new[] { 1 }, Outcome = "won in sudden death" };
            round.Points[1] = 1965; round.Points[2] = 2120;
            report.DominionReport.Rounds.Add(round);
            report.DominionReport.Wins[0] = 1; report.DominionReport.Wins[1] = 1; report.DominionReport.Wins[2] = 1;
            JObject summary = JObject.Parse(FightReportBuilder.SummaryJson(report));
            Assert.AreEqual("won in sudden death", summary["rounds"][0].Value<string>("outcome"), "a winner on fewer points is labelled");
            Assert.AreEqual(1, summary["roundWins"].Value<int>("2"));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, summary["matchSuddenDeath"]["teams"].ToObject<int[]>());
            Assert.AreEqual(2, summary["matchSuddenDeath"].Value<int>("winner"));

            report.DominionReport.SuddenDeath.ForRound = 3;
            Assert.AreEqual(JTokenType.Null, JObject.Parse(FightReportBuilder.SummaryJson(report))["matchSuddenDeath"].Type, "a round's own sudden death is its outcome");
        }

        [Test] public void NoReportWithoutALogGivesNoSummary()
        {
            Assert.IsNull(FightReportBuilder.SummaryJson(new ModeReport()));
        }

        // ---------------------------------------------------------------- the whole report

        [Test] public void ABuiltReportWritesThePageSectionTheCsvFilesAndTheSummary()
        {
            string folder = Path.Combine(root, "2026-01-02_0304_Conquest-3v3v3_Pace");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "1_a.jsonl"), new[]
            {
                Session(1, 0), Sample(10, 3), Owner(10, 1, 0), Hit(100, 2, 1), Death(102, 2), Overheat(150), Sample(700, 3),
            }.Select(l => l.Replace('\'', '"')));

            string html = File.ReadAllText(TelemetryMenu.BuildReport(folder, false));
            StringAssert.Contains("id='section-pace-whole-match'", html);
            StringAssert.Contains("\"fightReport\":{", html);
            StringAssert.Contains("\"stalemate\":true", html);

            string csv = Path.Combine(folder, "csv");
            foreach (string file in new[] { "time_to_kill.csv", "lives.csv", "overheats.csv", "stalemates.csv" })
                Assert.IsTrue(File.Exists(Path.Combine(csv, "whole_match", file)), file);
            Assert.IsTrue(File.Exists(Path.Combine(csv, "summary.json")));
            JObject summary = JObject.Parse(File.ReadAllText(Path.Combine(csv, "summary.json")));
            Assert.IsTrue(summary.Value<bool>("stalemate"), "no zone changed owner after 10 s, in a match of 700 s");
            Assert.AreEqual(1, summary.Value<int>("overheats"));
            Assert.AreEqual(1, summary.Value<int>("kills"));
            Assert.AreEqual(2.0, summary.Value<double>("averageTtkSeconds"), 1e-9);
            StringAssert.Contains("Match", File.ReadAllText(Path.Combine(csv, "whole_match", "stalemates.csv")));
        }
    }
}
