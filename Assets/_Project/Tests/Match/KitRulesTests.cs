using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Match;

namespace Overpower.Tests
{
    public class KitRulesTests
    {
        private static Dictionary<object, object> Room(params (int team, int kit, int actor)[] claims)
        {
            var room = new Dictionary<object, object> { { "mPhase", 1 }, { "lS", 2 } };
            foreach (var c in claims) room[KitRules.ClaimKey(c.team, c.kit)] = c.actor;
            return room;
        }

        /// <summary>What the server does with a check-and-set: apply only when every expected key holds the expected value (null = absent).</summary>
        private static bool ServerApplies(Dictionary<object, object> room, IDictionary<object, object> props, IDictionary<object, object> expected)
        {
            foreach (var e in expected)
            {
                room.TryGetValue(e.Key, out object now);
                if (!Equals(now, e.Value)) return false;
            }
            foreach (var p in props)
            {
                if (p.Value == null) room.Remove(p.Key);
                else room[p.Key] = p.Value;
            }
            return true;
        }

        [Test]
        public void AClaimKeyReadsBackAsItsTeamAndKit()
        {
            Assert.IsTrue(KitRules.TryParseClaimKey(KitRules.ClaimKey(2, 7), out int team, out int kit));
            Assert.AreEqual(2, team);
            Assert.AreEqual(7, kit);
            Assert.IsFalse(KitRules.TryParseClaimKey("mPhase", out _, out _));
            Assert.IsFalse(KitRules.TryParseClaimKey("kitX_1", out _, out _));
            Assert.IsFalse(KitRules.TryParseClaimKey(5, out _, out _));
        }

        [Test]
        public void TheRoomSaysWhoHoldsAKitAndWhichKitAPlayerHolds()
        {
            var room = Room((0, 1, 11), (1, 1, 21), (0, 3, 12));
            Assert.AreEqual(11, KitRules.TakerOf(room, 0, 1));
            Assert.AreEqual(21, KitRules.TakerOf(room, 1, 1), "another team holds the same kit under its own key");
            Assert.AreEqual(KitRules.NoActor, KitRules.TakerOf(room, 2, 1));
            Assert.AreEqual(3, KitRules.KitOf(room, 0, 12));
            Assert.AreEqual(KitRules.NoKit, KitRules.KitOf(room, 1, 12), "a claim on another team is not this team's kit");
            Assert.AreEqual(KitRules.NoKit, KitRules.KitOf(room, 0, 99));
            room[KitRules.ClaimKey(0, 4)] = "junk";
            Assert.AreEqual(KitRules.NoActor, KitRules.TakerOf(room, 0, 4), "a value of the wrong type is no claim");
        }

        [Test]
        public void TwoTeammatesClickingTheSameKitAtOnceLeaveOneHolder()
        {
            var room = Room();
            var propsA = new Dictionary<object, object>(); var expA = new Dictionary<object, object>();
            var propsB = new Dictionary<object, object>(); var expB = new Dictionary<object, object>();
            // Both decide from the same empty room before either write lands.
            Assert.IsTrue(KitRules.ClaimWrite(0, 11, KitRules.NoKit, 1, propsA, expA));
            Assert.IsTrue(KitRules.ClaimWrite(0, 12, KitRules.NoKit, 1, propsB, expB));

            Assert.IsTrue(ServerApplies(room, propsA, expA), "the first the host hears gets it");
            Assert.IsFalse(ServerApplies(room, propsB, expB), "the second is refused");
            Assert.AreEqual(11, KitRules.TakerOf(room, 0, 1));
            Assert.AreEqual(KitCardState.TakenByTeammate, KitRules.CardState(true, KitRules.TakerOf(room, 0, 1), 12), "the other sees it grey");
            Assert.AreEqual(KitCardState.Mine, KitRules.CardState(true, KitRules.TakerOf(room, 0, 1), 11));
        }

        [Test]
        public void ASwapFreesTheOldKitAndTakesTheNewOneInOneWrite()
        {
            var room = Room((0, 1, 11));
            var props = new Dictionary<object, object>(); var exp = new Dictionary<object, object>();
            Assert.IsTrue(KitRules.ClaimWrite(0, 11, 1, 2, props, exp));
            Assert.IsTrue(ServerApplies(room, props, exp));
            Assert.AreEqual(2, KitRules.KitOf(room, 0, 11));
            Assert.AreEqual(KitRules.NoActor, KitRules.TakerOf(room, 0, 1), "the old kit is free again");
        }

        [Test]
        public void ASwapWhoseOldClaimWasClearedMeanwhileIsRefused()
        {
            var room = Room((0, 2, 12)); // the master cleared this player's kit 1 (they switched team), kit 2 is taken
            var props = new Dictionary<object, object>(); var exp = new Dictionary<object, object>();
            Assert.IsTrue(KitRules.ClaimWrite(0, 11, 1, 3, props, exp));
            Assert.IsFalse(ServerApplies(room, props, exp), "a stale picture of the room never writes");
        }

        [Test]
        public void PickingTheKitYouHoldSendsNothing()
        {
            var props = new Dictionary<object, object>(); var exp = new Dictionary<object, object>();
            Assert.IsFalse(KitRules.ClaimWrite(0, 11, 4, 4, props, exp));
            Assert.AreEqual(0, props.Count);
        }

        [Test]
        public void ATakenOrComingKitCannotBeClaimedAndTheLiveMatchLocksAHeldKit()
        {
            Assert.IsTrue(KitRules.CanClaim(live: false, currentKit: KitRules.NoKit, wantedKit: 1, playable: true, taker: KitRules.NoActor, me: 11));
            Assert.IsTrue(KitRules.CanClaim(false, 2, 1, true, KitRules.NoActor, 11), "swap freely before live");
            Assert.IsFalse(KitRules.CanClaim(false, KitRules.NoKit, 1, true, 12, 11), "a teammate holds it");
            Assert.IsFalse(KitRules.CanClaim(false, KitRules.NoKit, 1, false, KitRules.NoActor, 11), "not playable yet");
            Assert.IsFalse(KitRules.CanClaim(false, 1, 1, true, 11, 11), "already yours");
            Assert.IsFalse(KitRules.CanClaim(true, 2, 1, true, KitRules.NoActor, 11), "locked for the whole match");
            Assert.IsTrue(KitRules.CanClaim(true, KitRules.NoKit, 1, true, KitRules.NoActor, 11), "a late joiner picks from what is left");
            Assert.IsTrue(KitRules.MayChoose(false, true));
            Assert.IsFalse(KitRules.MayChoose(true, true));
            Assert.IsTrue(KitRules.MayChoose(true, false));
        }

        [Test]
        public void TheCardShowsComingBeforeAnythingElse()
        {
            Assert.AreEqual(KitCardState.Coming, KitRules.CardState(false, KitRules.NoActor, 11));
            Assert.AreEqual(KitCardState.Free, KitRules.CardState(true, KitRules.NoActor, 11));
        }

        [Test]
        public void TheDefaultIsTheFirstFreePlayableKitInBuildOrder()
        {
            var ids = new[] { 1, 2, 3, 4 };
            var playable = new[] { false, true, true, true };
            Assert.AreEqual(2, KitRules.FirstFree(ids, playable, Room(), 0));
            Assert.AreEqual(3, KitRules.FirstFree(ids, playable, Room((0, 2, 11)), 0));
            Assert.AreEqual(2, KitRules.FirstFree(ids, playable, Room((1, 2, 21)), 0), "another team's pick does not count");
            Assert.AreEqual(KitRules.NoKit, KitRules.FirstFree(ids, playable, Room((0, 2, 11), (0, 3, 12), (0, 4, 13)), 0));
            Assert.AreEqual(KitRules.NoKit, KitRules.FirstFree(ids, new[] { false, false, false, false }, Room(), 0), "none playable: fall back");
        }

        [Test]
        public void AClaimIsStaleWhenItsTakerLeftChangedTeamOrWatches()
        {
            Assert.IsFalse(KitRules.IsStale(0, takerInRoom: true, takerSpectator: false, takerTeamKnown: true, takerTeam: 0));
            Assert.IsTrue(KitRules.IsStale(0, false, false, true, 0), "gone for good");
            Assert.IsTrue(KitRules.IsStale(0, true, false, true, 1), "moved to another team");
            Assert.IsTrue(KitRules.IsStale(0, true, true, true, 0), "now a spectator");
            Assert.IsFalse(KitRules.IsStale(0, true, false, false, -1), "team not read yet: wait");
        }

        [Test]
        public void AnUnpickedPlayerGetsTheDefaultWhenTheCountdownEndsOrALateJoinersWindowRunsOut()
        {
            Assert.IsFalse(KitRules.AutoPickDue(true, false, StartState.Warmup, false, false, 0f, 15f), "never in the warm-up");
            Assert.IsFalse(KitRules.AutoPickDue(true, false, StartState.CountingDown, false, true, 0f, 15f));
            Assert.IsTrue(KitRules.AutoPickDue(true, false, StartState.CountingDown, true, true, 0f, 15f), "the countdown ended");
            Assert.IsFalse(KitRules.AutoPickDue(true, true, StartState.CountingDown, true, true, 0f, 15f), "already has one");
            Assert.IsFalse(KitRules.AutoPickDue(false, false, StartState.CountingDown, true, true, 0f, 15f), "a spectator takes none");
            Assert.IsTrue(KitRules.AutoPickDue(true, false, StartState.Live, false, true, 0f, 15f), "was there for the countdown: at once");
            Assert.IsFalse(KitRules.AutoPickDue(true, false, StartState.Live, false, false, 14f, 15f), "late joiner still picking");
            Assert.IsTrue(KitRules.AutoPickDue(true, false, StartState.Live, false, false, 15f, 15f), "late joiner's window ran out");
        }

        [Test]
        public void TheHostStartCountdownIsThePickSecondsInTheKitVersion()
        {
            Assert.AreEqual(15f, KitRules.CountdownSeconds(true, 15f, 5f));
            Assert.AreEqual(5f, KitRules.CountdownSeconds(false, 15f, 5f));
            Assert.AreEqual(0f, KitRules.CountdownSeconds(true, -2f, 5f), "a negative length is no countdown");
        }

        [Test]
        public void OnlyTheLastSecondsTick()
        {
            Assert.IsFalse(KitRules.Ticks(6, 5));
            Assert.IsTrue(KitRules.Ticks(5, 5));
            Assert.IsTrue(KitRules.Ticks(1, 5));
            Assert.IsFalse(KitRules.Ticks(0, 5), "nothing shown, nothing ticks");
        }

        [Test]
        public void TheKitShopSellsNoGunsOrAbilities()
        {
            Assert.IsFalse(KitRules.ShopSellsGunsAndAbilities(kitVersion: true));
            Assert.IsTrue(KitRules.ShopSellsGunsAndAbilities(kitVersion: false));
        }
    }
}
