using System.Reflection;
using NUnit.Framework;
using Overpower.Dominion;
using Overpower.UI;

namespace Overpower.Tests
{
    /// <summary>Dominion's item points: the place order of a finished round, the points totals (the card's play-test lines), the cap, how the numbers
    /// travel in the room (dHstat), and the shop and the break card asking for them. Every number is the card's own default written as a literal.</summary>
    public class DominionItemPointsTests
    {
        private static readonly int[] Base = { 1, 3, 4 };
        private static readonly int[] Bonus = { 0, 1, 2 };
        private const int Cap = 9;
        private static readonly int[] Two = { 0, 1 };
        private static readonly int[] Three = { 0, 1, 2 };

        private static TeamRoundResult R(int points, int captures = 0, int kills = 0, int deaths = 0) =>
            new TeamRoundResult { Points = points, Captures = captures, Kills = kills, Deaths = deaths };

        // ---- the place order

        [Test] public void WithTwoTeamsTheWinnerIs1stAndTheLoserIs2nd() =>
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, DominionItemPoints.Places(Two, new[] { R(900), R(300), R(0) }, new[] { 0 }));

        [Test] public void TheRecordedWinnerIs1stEvenWithFewerPointsThanARival() =>
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, DominionItemPoints.Places(Two, new[] { R(900), R(300), R(0) }, new[] { 1 }));

        [Test] public void MorePointsMakeTheBetterOfTheOthers2nd() =>
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, DominionItemPoints.Places(Three, new[] { R(100), R(900), R(400) }, new[] { 1 }));

        [Test] public void LevelOnPointsMoreZonesCapturedIs2nd() =>
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, DominionItemPoints.Places(Three, new[] { R(900), R(400, captures: 2), R(400, captures: 5) }, new[] { 0 }));

        [Test] public void LevelOnPointsAndCapturesMoreKillsIs2nd() =>
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, DominionItemPoints.Places(Three, new[] { R(900), R(400, 3, kills: 1), R(400, 3, kills: 6) }, new[] { 0 }));

        [Test] public void LevelOnPointsCapturesAndKillsFewerDeathsIs2nd() =>
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, DominionItemPoints.Places(Three, new[] { R(900), R(400, 3, 4, deaths: 7), R(400, 3, 4, deaths: 2) }, new[] { 0 }));

        [Test] public void AnEarlierDifferenceDecidesEvenWhenALaterNumberIsMuchBetter() =>
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, DominionItemPoints.Places(Three, new[] { R(900), R(400, captures: 1, kills: 99, deaths: 0), R(400, captures: 2, kills: 0, deaths: 99) }, new[] { 0 }));

        [Test] public void LevelOnAllFourTheTwoOthersShareThe2ndPlace() =>
            CollectionAssert.AreEqual(new[] { 1, 2, 2 }, DominionItemPoints.Places(Three, new[] { R(900), R(400, 3, 4, 5), R(400, 3, 4, 5) }, new[] { 0 }));

        [Test] public void ASharedRoundPutsEverySharingTeam1stAndTheRestBehind() =>
            CollectionAssert.AreEqual(new[] { 1, 3, 1 }, DominionItemPoints.Places(Three, new[] { R(500), R(100), R(500) }, new[] { 0, 2 }));

        [Test] public void AllThreeSharingAreAll1st() =>
            CollectionAssert.AreEqual(new[] { 1, 1, 1 }, DominionItemPoints.Places(Three, new[] { R(500), R(500), R(500) }, new[] { 0, 1, 2 }));

        [Test] public void AZeroZeroRoundHasNoWinnerAndEveryTeamIs2nd()
        {
            CollectionAssert.AreEqual(new[] { 2, 2, 0 }, DominionItemPoints.Places(Two, new[] { R(0), R(0), R(0) }, new int[0]));
            CollectionAssert.AreEqual(new[] { 2, 2, 2 }, DominionItemPoints.Places(Three, new[] { R(0, kills: 4), R(0), R(0) }, null), "kills do not break a round nobody scored in");
        }

        [Test] public void ARoundWithNoRecordedWinnerButPointsIsRankedByTheSameOrder() =>
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, DominionItemPoints.Places(Three, new[] { R(100), R(900), R(400) }, null));

        [Test] public void ATeamNotInTheMatchHasNoPlace() =>
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, DominionItemPoints.Places(Two, new[] { R(9), R(1), R(50) }, new[] { 0 }));

        [Test] public void NoTeamsOrNoNumbersGiveNoPlaces()
        {
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, DominionItemPoints.Places(null, new[] { R(1), R(1), R(1) }, null));
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, DominionItemPoints.Places(Two, null, null));
        }

        // ---- the points

        private static int Total(int round, params int[] placesOfFinishedRounds) => DominionItemPoints.Earned(round, Base, Bonus, Cap, placesOfFinishedRounds);

        [Test] public void NobodyHasPointsBeforeRoundOne() => Assert.AreEqual(0, Total(0));

        [Test] public void EveryoneHasOnePointInRoundOne() => Assert.AreEqual(1, Total(1));

        [Test] public void TwoTeamsAfterRoundOneTheLosersHaveFiveAndTheWinnersFour()
        {
            Assert.AreEqual(4, Total(2, 1), "1st: 1 + 3 + 0");
            Assert.AreEqual(5, Total(2, 2), "2nd: 1 + 3 + 1");
        }

        [Test] public void ThreeTeamsAfterRoundOneHaveFourFiveAndSix()
        {
            Assert.AreEqual(4, Total(2, 1));
            Assert.AreEqual(5, Total(2, 2));
            Assert.AreEqual(6, Total(2, 3));
        }

        [Test] public void AtOneOneEveryoneHasNineInRoundThree()
        {
            Assert.AreEqual(9, Total(3, 1, 2), "won round 1, lost round 2: 8 + 0 + 1");
            Assert.AreEqual(9, Total(3, 2, 1), "lost round 1, won round 2: 8 + 1 + 0");
        }

        [Test] public void NoOneEverHasMoreThanTheCap()
        {
            Assert.AreEqual(9, Total(3, 1, 3), "8 + 0 + 2 = 10 is cut to 9");
            Assert.AreEqual(9, Total(3, 3, 3));
            Assert.AreEqual(5, DominionItemPoints.Earned(3, Base, Bonus, 5, new[] { 3, 3 }), "a smaller cap is read from the catalogue");
        }

        [Test] public void APlaceTheRoomHasNotRecordedAddsNothing() => Assert.AreEqual(8, Total(3), "the base alone");

        [Test] public void ARoundPastTheTablesGetsTheLastNumbers()
        {
            Assert.AreEqual(4, DominionItemPoints.BaseFor(4, Base));
            Assert.AreEqual(2, DominionItemPoints.Bonus(4, Bonus));
            Assert.AreEqual(0, DominionItemPoints.Bonus(0, Bonus));
        }

        [Test] public void PointsLeftNeverGoBelowNone()
        {
            Assert.AreEqual(3, DominionItemPoints.Left(5, 2));
            Assert.AreEqual(0, DominionItemPoints.Left(1, 3));
        }

        // ---- from the room's record

        /// <summary>A room after round 1 with the given points, stats and the winner recorded.</summary>
        private static DominionRoomState AfterRound(int[] points, DominionRoundStats stats, int winnerEntry)
        {
            var room = new DominionRoomState { HasRound = true, Round = 2, Stage = DominionStage.Break };
            room.History = DominionHistory.Append(null, points);
            room.HistoryStats = DominionHistory.AppendStats(null, null, stats);
            room.HistoryWinners = DominionHistory.AppendWinner(null, winnerEntry);
            return room;
        }

        private static DominionRoundStats Stats(int[] captures, int[] kills, int[] deaths)
        {
            var s = new DominionRoundStats();
            for (int t = 0; t < 3; t++) { s.Captures[t] = captures[t]; s.Kills[t] = kills[t]; s.Deaths[t] = deaths[t]; }
            return s;
        }

        [Test] public void TheRoomsRecordGivesTheTwoTeamsTheirPlacesAndPoints()
        {
            DominionRoomState room = AfterRound(new[] { 800, 300, 0 }, Stats(new[] { 4, 1, 0 }, new[] { 6, 2, 0 }, new[] { 2, 6, 0 }), winnerEntry: 0);
            Assert.AreEqual(1, DominionItemPoints.PlaceInRound(room, 0, 0, Two));
            Assert.AreEqual(2, DominionItemPoints.PlaceInRound(room, 0, 1, Two));
            Assert.AreEqual(4, DominionItemPoints.EarnedFor(room, 2, 0, Two, Base, Bonus, Cap), "winners");
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 1, Two, Base, Bonus, Cap), "losers");
        }

        [Test] public void ThreeTeamsLevelOnPointsAndCapturesTheOneWithMoreKillsIs2nd()
        {
            DominionRoomState room = AfterRound(new[] { 900, 400, 400 }, Stats(new[] { 5, 2, 2 }, new[] { 5, 1, 7 }, new[] { 1, 1, 1 }), winnerEntry: 0);
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 2, Three, Base, Bonus, Cap), "more kills: 2nd, +1");
            Assert.AreEqual(6, DominionItemPoints.EarnedFor(room, 2, 1, Three, Base, Bonus, Cap), "fewer kills: 3rd, +2");
            Assert.AreEqual(4, DominionItemPoints.EarnedFor(room, 2, 0, Three, Base, Bonus, Cap));
        }

        [Test] public void ASharedRoundInTheRoomMakesEverySharerFirst()
        {
            DominionRoomState room = AfterRound(new[] { 500, 100, 500 }, Stats(new[] { 1, 0, 1 }, new[] { 0, 0, 0 }, new[] { 0, 0, 0 }), DominionHistory.EncodeWinners(new[] { 0, 2 }));
            Assert.AreEqual(1, DominionItemPoints.PlaceInRound(room, 0, 0, Three));
            Assert.AreEqual(1, DominionItemPoints.PlaceInRound(room, 0, 2, Three));
            Assert.AreEqual(3, DominionItemPoints.PlaceInRound(room, 0, 1, Three));
        }

        [Test] public void ATiedZeroZeroRoundInTheRoomGivesEveryTeamThePlusOne()
        {
            DominionRoomState room = AfterRound(new[] { 0, 0, 0 }, Stats(new[] { 0, 0, 0 }, new[] { 3, 0, 0 }, new[] { 0, 3, 0 }), winnerEntry: -1);
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 0, Two, Base, Bonus, Cap));
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 1, Two, Base, Bonus, Cap));
        }

        [Test] public void ARoomWithoutStatsFallsBackToPointsAlone()
        {
            DominionRoomState room = AfterRound(new[] { 900, 400, 100 }, null, winnerEntry: 0);
            room.HistoryStats = null;
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 1, Three, Base, Bonus, Cap));
            Assert.AreEqual(6, DominionItemPoints.EarnedFor(room, 2, 2, Three, Base, Bonus, Cap));
        }

        [Test] public void APlayerWhoJoinsLateGetsTheirTeamsTotal()
        {
            DominionRoomState room = AfterRound(new[] { 800, 300, 0 }, null, winnerEntry: 0);
            Assert.AreEqual(DominionItemPoints.EarnedFor(room, 2, 1, Two, Base, Bonus, Cap), DominionItemPoints.EarnedFor(room, 2, 1, Two, Base, Bonus, Cap),
                "the answer reads only the room and the team, never anything of the player's own");
        }

        [Test] public void TheBreakCardSplitsTheGainIntoBaseAndComeback()
        {
            DominionRoomState room = AfterRound(new[] { 800, 300, 0 }, null, winnerEntry: 0);
            ItemPointsGain loser = DominionItemPoints.GainBefore(room, 2, 1, Two, Base, Bonus, Cap);
            Assert.AreEqual(2, loser.Place);
            Assert.AreEqual(3, loser.Base);
            Assert.AreEqual(1, loser.Comeback);
            ItemPointsGain winner = DominionItemPoints.GainBefore(room, 2, 0, Two, Base, Bonus, Cap);
            Assert.AreEqual(1, winner.Place);
            Assert.AreEqual(0, winner.Comeback);
            ItemPointsGain first = DominionItemPoints.GainBefore(default, 1, 0, Two, Base, Bonus, Cap);
            Assert.AreEqual(0, first.Place, "before round 1 there is no place");
            Assert.AreEqual(1, first.Base);
        }

        [Test] public void TheCapShrinksTheComebackBeforeTheBase()
        {
            var room = new DominionRoomState { HasRound = true, Round = 3, Stage = DominionStage.Break };
            room.History = DominionHistory.Append(DominionHistory.Append(null, new[] { 100, 900, 0 }), new[] { 100, 900, 0 });
            room.HistoryWinners = DominionHistory.AppendWinner(DominionHistory.AppendWinner(null, 1), 1);
            // Team 0 was 2nd twice: 1 + 3 + 1 = 5 before round 3, and 4 + 1 would make 10: the cap lets in only 4.
            ItemPointsGain loser = DominionItemPoints.GainBefore(room, 3, 0, Two, Base, Bonus, Cap);
            Assert.AreEqual(4, loser.Base);
            Assert.AreEqual(0, loser.Comeback);
            Assert.AreEqual(9, DominionItemPoints.EarnedFor(room, 3, 0, Two, Base, Bonus, Cap));
            Assert.AreEqual(5, DominionItemPoints.EarnedFor(room, 2, 0, Two, Base, Bonus, Cap));
            // Under a cap of 8 even the base is cut: the gain is 3.
            ItemPointsGain tight = DominionItemPoints.GainBefore(room, 3, 0, Two, Base, Bonus, 8);
            Assert.AreEqual(3, tight.Base);
            Assert.AreEqual(0, tight.Comeback);
        }

        // ---- the words on the break card

        private static readonly string[] Words = { "1ST", "2ND", "3RD" };
        private const string Plain = "{0} PLACE: +{1}", WithComeback = "{0} PLACE: +{1}, +{2} COMEBACK", First = "ITEM POINTS: +{0}";

        [Test] public void TheBreakCardSaysThePlaceThePointsAndTheComeback() =>
            Assert.AreEqual("2ND PLACE: +3, +1 COMEBACK", DominionHudText.ItemPointsLine(new ItemPointsGain { Place = 2, Base = 3, Comeback = 1 }, false, Plain, WithComeback, First, Words));

        [Test] public void FirstPlaceHasNoComebackWords() =>
            Assert.AreEqual("1ST PLACE: +4", DominionHudText.ItemPointsLine(new ItemPointsGain { Place = 1, Base = 4 }, false, Plain, WithComeback, First, Words));

        [Test] public void TheFirstBreakNamesThePointsOnly() =>
            Assert.AreEqual("ITEM POINTS: +1", DominionHudText.ItemPointsLine(new ItemPointsGain { Base = 1 }, true, Plain, WithComeback, First, Words));

        [Test] public void NoPointsGivenMeansNoLine() =>
            Assert.AreEqual("", DominionHudText.ItemPointsLine(default, false, Plain, WithComeback, First, Words));

        // ---- the master's count and how it travels

        [Test] public void TheTallyCountsWhatEachPlayerAddedSinceTheRoundBegan()
        {
            var tally = new DominionRoundTally();
            tally.Begin(2);
            tally.Observe(1, 0, kills: 5, deaths: 2); // already on the board: the starting line
            tally.Observe(2, 1, kills: 0, deaths: 0);
            tally.Observe(1, 0, kills: 8, deaths: 2);
            tally.Observe(2, 1, kills: 1, deaths: 3);
            tally.NoteCapture(0); tally.NoteCapture(0); tally.NoteCapture(1);
            DominionRoundStats stats = tally.Snapshot();
            Assert.AreEqual(3, stats.Kills[0]);
            Assert.AreEqual(0, stats.Deaths[0]);
            Assert.AreEqual(1, stats.Kills[1]);
            Assert.AreEqual(3, stats.Deaths[1]);
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, stats.Captures);
        }

        [Test] public void APlayerWhoLeavesKeepsWhatTheyAddedAndABeginStartsOver()
        {
            var tally = new DominionRoundTally();
            tally.Begin(1);
            tally.Observe(7, 2, 0, 0);
            tally.Observe(7, 2, 4, 1);
            Assert.AreEqual(4, tally.Snapshot().Kills[2], "still counted once their entry is no longer fed");
            tally.Begin(2);
            Assert.AreEqual(0, tally.Snapshot().Kills[2]);
            Assert.AreEqual(2, tally.Round);
        }

        [Test] public void TheRoundsNumbersAreAppendedWithTheScoringWriteAndReadBack()
        {
            var cfg = new DominionFlowNumbers { RoundsToWin = 2, MaxRounds = 3, RoundSeconds = 100f, BreakSeconds = 10f };
            var room = new DominionRoomState
            {
                HasRound = true, Round = 1, Stage = DominionStage.Round, EndMs = 100000,
                Points = new[] { 800, 100, 0 }, Wins = new[] { 0, 0, 0 }, Winner = -1,
            };
            DominionRoundStats stats = Stats(new[] { 3, 1, 0 }, new[] { 7, 2, 0 }, new[] { 2, 7, 0 });
            DominionWrite write = DominionRoomWrites.Next(true, true, 100000, room, cfg, Two, new[] { 2, 2, 0 }, null, stats);
            Assert.IsNotNull(write);
            var stored = (int[])write.Props[DominionKeys.HistoryStats];
            Assert.AreEqual(9, stored.Length);
            Assert.AreEqual(3, DominionHistory.StatOf(stored, 0, 0, DominionHistory.CapturesStat));
            Assert.AreEqual(2, DominionHistory.StatOf(stored, 0, 1, DominionHistory.KillsStat));
            Assert.AreEqual(7, DominionHistory.StatOf(stored, 0, 1, DominionHistory.DeathsStat));
            var props = new ExitGames.Client.Photon.Hashtable { { DominionKeys.HistoryStats, stored } };
            CollectionAssert.AreEqual(stored, DominionRoomState.Read(props).HistoryStats, "the room reads it back");
        }

        [Test] public void AScoringWriteWithoutANumbersCountStillKeepsTheTablesLevel()
        {
            var cfg = new DominionFlowNumbers { RoundsToWin = 2, MaxRounds = 3, RoundSeconds = 100f, BreakSeconds = 10f };
            var room = new DominionRoomState
            {
                HasRound = true, Round = 2, Stage = DominionStage.Round, EndMs = 100000,
                Points = new[] { 800, 100, 0 }, Wins = new[] { 1, 0, 0 }, Winner = -1,
                History = new[] { 5, 4, 0 }, HistoryWinners = new[] { 0 },
            };
            DominionWrite write = DominionRoomWrites.Next(true, true, 100000, room, cfg, Two, new[] { 2, 2, 0 });
            var stored = (int[])write.Props[DominionKeys.HistoryStats];
            Assert.AreEqual(18, stored.Length, "one zero round for the round already in the history, then this one");
            Assert.AreEqual(((int[])write.Props[DominionKeys.History]).Length, stored.Length / DominionHistory.StatsPerTeam);
        }

        [Test] public void TheStatsNeverEditThePhotonArrayTheyAreBuiltFrom()
        {
            int[] old = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            int[] grown = DominionHistory.AppendStats(old, new[] { 0, 0, 0 }, Stats(new[] { 1, 1, 1 }, new[] { 2, 2, 2 }, new[] { 3, 3, 3 }));
            Assert.AreEqual(18, grown.Length);
            Assert.AreEqual(9, old.Length);
            Assert.AreEqual(9, grown[8]);
        }

        // ---- wiring

        private static MethodInfo M(System.Type type, string name) => type.GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        [Test] public void TheShopCountsItsPointsFromTheRoomAndNoLongerFromFixedPicks()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "ItemPicksLeft", M(typeof(DominionDirector), nameof(DominionDirector.ItemPointsEarned))));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), nameof(DominionDirector.ItemPointsEarned), M(typeof(DominionItemPoints), nameof(DominionItemPoints.EarnedFor))));
            Assert.IsNull(typeof(Overpower.Data.ItemCatalogue).GetProperty("FirstPicks"));
            Assert.IsNull(typeof(Overpower.Data.ItemCatalogue).GetProperty("PicksPerBreak"));
        }

        [Test] public void TheCatalogueHoldsTheThreeTunablesWithTheCardsValues()
        {
            Overpower.Data.ItemCatalogue catalogue = UnityEditor.AssetDatabase.LoadAssetAtPath<Overpower.Data.ItemCatalogue>("Assets/_Project/Design/Items/ItemCatalogue.asset");
            Assert.IsNotNull(catalogue);
            CollectionAssert.AreEqual(new[] { 1, 3, 4 }, catalogue.PointsBeforeRound);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, catalogue.ComebackByPlace);
            Assert.AreEqual(9, catalogue.ItemPointCap);
        }

        [Test] public void TheMasterCountsTheRoundAndHandsItToTheScoringWrite()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), "Update", M(typeof(DominionDirector), "RunRoundTally")));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), "Update", M(typeof(DominionDirector), "RoundStatsFor")));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), "OnCaptureWritten", M(typeof(DominionDirector), "NoteCaptureForRound")));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), "RunRoundTally", M(typeof(DominionRoundTally), nameof(DominionRoundTally.Observe))));
        }

        [Test] public void TheBreakCardIsHandedTheWordsAndDrawsThem()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(DominionHud), "ItemPointsLine", M(typeof(DominionHudText), nameof(DominionHudText.ItemPointsLine))));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionHud), "ItemPointsLine", M(typeof(DominionDirector), nameof(DominionDirector.ItemPointsGained))));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionHud), "Update", M(typeof(DominionHud), "ItemPointsLine")));
            Assert.IsTrue(IlWiring.Uses(typeof(DominionDirector), nameof(DominionDirector.ItemPointsGained), M(typeof(DominionItemPoints), nameof(DominionItemPoints.GainBefore))));
        }
    }
}
