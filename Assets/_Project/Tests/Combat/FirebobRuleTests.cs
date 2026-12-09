using NUnit.Framework;
using Overpower.Combat;
using Overpower.Net;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Firebob (card B4): his burn stacks to a cap and restarts as one, the stacks show on every copy, the wall catches a
    /// crossing once, the trail's pieces burn where they lie, and the Fuse goes off only at the end of its time.</summary>
    public class FirebobRuleTests
    {
        private static StatusEffectState State(int cap) => new StatusEffectState(0.6f, 0.6f, cap);

        private static StatusEffectSpec Stack(float perStack, float seconds) =>
            BurnStackRule.Landed(BurnStackRule.OneStack(77), perStack, seconds);

        // ---- the burn ------------------------------------------------------------------------------------

        [Test]
        public void EachStackAddsUpToTheCap()
        {
            StatusEffectState state = State(3);
            for (int i = 1; i <= 5; i++)
            {
                state.Apply(Stack(3f, 3f));
                Assert.AreEqual(Mathf.Min(i, 3), state.StackCount(StatusKind.BurnStack), "after stack " + i);
            }
            Assert.AreEqual(9f, state.Magnitude(StatusKind.BurnStack), 1e-5f, "three stacks of 3 a second");
        }

        [Test]
        public void ANewStackRestartsTheTimerOfEveryStack()
        {
            StatusEffectState state = State(3);
            state.Apply(Stack(3f, 3f));
            state.Tick(2.5f);
            state.Apply(Stack(3f, 3f));
            Assert.AreEqual(3f, state.Remaining(StatusKind.BurnStack), 1e-5f);
            state.Tick(2.9f);
            Assert.AreEqual(2, state.StackCount(StatusKind.BurnStack), "the first stack was restarted too");
            state.Tick(0.2f);
            Assert.AreEqual(0, state.StackCount(StatusKind.BurnStack), "they all end together");
        }

        [Test]
        public void AStackAtTheCapStillRestartsTheTimer()
        {
            StatusEffectState state = State(2);
            state.Apply(Stack(3f, 3f));
            state.Apply(Stack(3f, 3f));
            state.Tick(2f);
            state.Apply(Stack(3f, 3f));
            Assert.AreEqual(2, state.StackCount(StatusKind.BurnStack));
            Assert.AreEqual(3f, state.Remaining(StatusKind.BurnStack), 1e-5f);
        }

        [Test]
        public void TheStackedBurnPaysPerStackAndStopsWhereItEnds()
        {
            StatusEffectState state = State(3);
            state.Apply(Stack(3f, 3f));
            state.Apply(Stack(3f, 3f));
            Assert.AreEqual(6f * 0.5f, state.ConsumeStackedBurnDamage(0.5f), 1e-5f);
            state.Tick(2.9f);
            Assert.AreEqual(6f * 0.1f, state.ConsumeStackedBurnDamage(0.5f), 1e-4f, "only the 0.1 s left");
            Assert.AreEqual(0f, state.ConsumeBurnDamage(0.5f), 1e-5f, "today's burn is a different status");
        }

        [Test]
        public void TodaysBurnStillRefreshesAndNeverStacks()
        {
            StatusEffectState state = State(3);
            var burn = new StatusEffectSpec { kind = StatusKind.Burn, duration = 5f, magnitude = 5f, abilityId = 21 };
            state.Apply(burn);
            state.Apply(burn);
            Assert.AreEqual(1, state.StackCount(StatusKind.Burn));
            Assert.AreEqual(5f, state.Magnitude(StatusKind.Burn), 1e-5f);
        }

        [Test]
        public void TheVictimLandsAStackWithItsOwnNumbersAndLeavesOtherStatusesAlone()
        {
            StatusEffectSpec landed = BurnStackRule.Landed(BurnStackRule.OneStack(36, 1234), 3f, 3.5f);
            Assert.AreEqual(StatusKind.BurnStack, landed.kind);
            Assert.AreEqual(3f, landed.magnitude, 1e-5f);
            Assert.AreEqual(3.5f, landed.duration, 1e-5f);
            Assert.AreEqual(36, landed.abilityId);
            Assert.AreEqual(1234, landed.effectPlacedMs);

            var slow = new StatusEffectSpec { kind = StatusKind.Slow, duration = 1.5f, magnitude = 0.35f, abilityId = 34 };
            StatusEffectSpec same = BurnStackRule.Landed(slow, 3f, 3f);
            Assert.AreEqual(0.35f, same.magnitude, 1e-5f);
            Assert.AreEqual(1.5f, same.duration, 1e-5f);
        }

        [Test]
        public void AStackIsDueOnFirstContactThenOnceEveryInterval()
        {
            Assert.IsTrue(BurnStackRule.StackDue(float.NegativeInfinity, 10f, 1f), "first touch");
            Assert.IsFalse(BurnStackRule.StackDue(10f, 10.6f, 1f));
            Assert.IsTrue(BurnStackRule.StackDue(10f, 11f, 1f));
        }

        [Test]
        public void TheStacksTravelToEveryCopyAndShowUntilTheirEnd()
        {
            object raw = BurnStackProperty.Encode(2, 5000);
            Assert.IsTrue(BurnStackProperty.TryDecode(raw, out int stacks, out int endMs));
            Assert.AreEqual(2, stacks);
            Assert.AreEqual(5000, endMs);
            Assert.AreEqual(2, BurnStackProperty.ShownStacks(stacks, endMs, 4000));
            Assert.AreEqual(0, BurnStackProperty.ShownStacks(stacks, endMs, 5001), "over");
            Assert.AreEqual(2, BurnStackProperty.ShownStacks(stacks, int.MinValue + 10, int.MaxValue - 10), "server time wraps");
            Assert.IsFalse(BurnStackProperty.TryDecode(BurnStackProperty.None(), out _, out _));
            Assert.IsFalse(BurnStackProperty.TryDecode(null, out _, out _));
            Assert.IsFalse(BurnStackProperty.TryDecode("junk", out _, out _));
        }

        // ---- the flame wall ------------------------------------------------------------------------------

        [Test]
        public void TheWallLandsAtTheCursorButNoFurtherThanItsRange()
        {
            Vector3 near = FlameWallRule.Centre(Vector3.zero, new Vector3(3f, 0.2f, 4f), 10f);
            Assert.AreEqual(3f, near.x, 1e-4f);
            Assert.AreEqual(4f, near.z, 1e-4f);
            Vector3 far = FlameWallRule.Centre(Vector3.zero, new Vector3(0f, 0f, 30f), 10f);
            Assert.AreEqual(10f, far.z, 1e-4f);
            Assert.AreEqual(0f, far.x, 1e-4f);
        }

        [Test]
        public void TheWallRunsAcrossHisAim()
        {
            Vector3 along = FlameWallRule.Along(new Vector3(0f, 0f, 1f));
            Assert.AreEqual(0f, Vector3.Dot(along, Vector3.forward), 1e-4f);
            Assert.AreEqual(1f, along.magnitude, 1e-4f);
            Assert.AreEqual(0f, along.y, 1e-5f);
        }

        [Test]
        public void InsideTheWallMeansWithinItsLengthAndThickness()
        {
            Vector3 along = Vector3.right;
            Assert.IsTrue(FlameWallRule.Inside(Vector3.zero, along, 4f, 1f, new Vector3(1.9f, 0f, 0.4f)));
            Assert.IsFalse(FlameWallRule.Inside(Vector3.zero, along, 4f, 1f, new Vector3(2.1f, 0f, 0f)), "past its end");
            Assert.IsFalse(FlameWallRule.Inside(Vector3.zero, along, 4f, 1f, new Vector3(0f, 0f, 0.6f)), "beside it");
            Assert.IsTrue(FlameWallRule.Inside(Vector3.zero, along, 4f, 1f, new Vector3(0f, 1.5f, 0f)), "height does not matter");
        }

        [Test]
        public void ACrossingCountsOnceWhenTheBodyStepsIn()
        {
            Assert.IsTrue(FlameWallRule.Entered(false, true));
            Assert.IsFalse(FlameWallRule.Entered(true, true), "standing in it is the same crossing");
            Assert.IsFalse(FlameWallRule.Entered(true, false));
            Assert.IsFalse(FlameWallRule.Entered(false, false));
        }

        // ---- the fire trail ------------------------------------------------------------------------------

        [Test]
        public void TheTrailDropsAPieceEverySpacingItTravels()
        {
            Assert.IsTrue(FireTrailRule.DropsPiece(false, Vector3.zero, Vector3.zero, 1f), "the first piece at once");
            Assert.IsFalse(FireTrailRule.DropsPiece(true, Vector3.zero, new Vector3(0.6f, 0f, 0.6f), 1f));
            Assert.IsTrue(FireTrailRule.DropsPiece(true, Vector3.zero, new Vector3(0.8f, 3f, 0.8f), 1f), "flat distance only");
        }

        [Test]
        public void APieceBurnsForItsLifeAndOnlyUnderTheFeet()
        {
            Assert.IsTrue(FireTrailRule.PieceBurns(4f, 5.9f, 2f));
            Assert.IsFalse(FireTrailRule.PieceBurns(4f, 6f, 2f));
            Assert.IsTrue(FireTrailRule.StandsIn(new Vector3(1f, 0f, 1f), new Vector3(1.5f, 1f, 1f), 0.7f));
            Assert.IsFalse(FireTrailRule.StandsIn(new Vector3(1f, 0f, 1f), new Vector3(1.8f, 0f, 1f), 0.7f));
        }

        [Test]
        public void APieceSpreadsByItsShareOnceItHasBurntLongEnough()
        {
            Assert.AreEqual(0.8f, FireTrailRule.PieceRadius(4f, 4f, 0.8f, 1.5f, 0.5f), 1e-5f, "dropped");
            Assert.AreEqual(0.8f, FireTrailRule.PieceRadius(4f, 5.49f, 0.8f, 1.5f, 0.5f), 1e-5f, "not yet");
            Assert.AreEqual(1.2f, FireTrailRule.PieceRadius(4f, 5.5f, 0.8f, 1.5f, 0.5f), 1e-5f, "half as wide again");
            Assert.AreEqual(1.2f, FireTrailRule.PieceRadius(4f, 9f, 0.8f, 1.5f, 0.5f), 1e-5f, "and stays so");
            Assert.AreEqual(0.8f, FireTrailRule.PieceRadius(4f, 9f, 0.8f, 1.5f, 0f), 1e-5f, "no spread");
        }

        [Test]
        public void AnEnemyAtTheSpreadEdgeBurnsOnlyAfterTheSpread()
        {
            var piece = new Vector3(1f, 0f, 1f);
            var body = new Vector3(2f, 0f, 1f);
            Assert.IsFalse(FireTrailRule.StandsIn(piece, body, FireTrailRule.PieceRadius(0f, 1f, 0.8f, 1.5f, 0.5f)));
            Assert.IsTrue(FireTrailRule.StandsIn(piece, body, FireTrailRule.PieceRadius(0f, 1.6f, 0.8f, 1.5f, 0.5f)));
        }

        [Test]
        public void ALongerWallCatchesFurtherAlongItsLengthOnly()
        {
            Vector3 along = Vector3.right;
            Assert.IsTrue(FlameWallRule.Inside(Vector3.zero, along, 6f, 1f, new Vector3(2.9f, 0f, 0.4f)));
            Assert.IsFalse(FlameWallRule.Inside(Vector3.zero, along, 6f, 1f, new Vector3(3.1f, 0f, 0f)), "past its end");
            Assert.IsFalse(FlameWallRule.Inside(Vector3.zero, along, 6f, 1f, new Vector3(0f, 0f, 0.6f)), "as thin as before");
        }

        // ---- the Fuse ------------------------------------------------------------------------------------

        [Test]
        public void AWiderFuseCatchesAndRingsToItsWholeReach()
        {
            Assert.IsTrue(FuseRule.Catches(Vector3.zero, new Vector3(0f, 0f, 6.4f), 6.5f));
            Assert.IsFalse(FuseRule.Catches(Vector3.zero, new Vector3(0f, 0f, 6.6f), 6.5f));
            Assert.AreEqual(6.5f, FuseRule.RingRadius(3f, 3f, 6.5f), 1e-5f);
        }

        [Test]
        public void TheFuseGoesOffOnlyAtTheEndOfItsTime()
        {
            Assert.IsFalse(FuseRule.Explodes(2.99f, 3f));
            Assert.IsTrue(FuseRule.Explodes(3f, 3f));
        }

        [Test]
        public void TheRingGrowsToTheBlastOverTheFuse()
        {
            Assert.AreEqual(0f, FuseRule.RingRadius(0f, 3f, 5f), 1e-5f);
            Assert.AreEqual(2.5f, FuseRule.RingRadius(1.5f, 3f, 5f), 1e-5f);
            Assert.AreEqual(5f, FuseRule.RingRadius(9f, 3f, 5f), 1e-5f);
            Assert.AreEqual(5f, FuseRule.RingRadius(0f, 0f, 5f), 1e-5f, "no fuse: full at once");
        }

        [Test]
        public void TheBlastCatchesEveryoneWithinItsRadiusOnTheFloor()
        {
            Assert.IsTrue(FuseRule.Catches(Vector3.zero, new Vector3(3f, 2f, 4f), 5f));
            Assert.IsFalse(FuseRule.Catches(Vector3.zero, new Vector3(3.1f, 0f, 4f), 5f));
        }

        [Test]
        public void HeBurstsOnceTheMomentHisHeatLocksOut()
        {
            Assert.IsTrue(FuseRule.OverheatBursts(false, true, 5f, true));
            Assert.IsFalse(FuseRule.OverheatBursts(true, true, 5f, true), "only on the moment it starts");
            Assert.IsFalse(FuseRule.OverheatBursts(false, false, 5f, true));
            Assert.IsFalse(FuseRule.OverheatBursts(false, true, 0f, true), "no reach = no burst");
            Assert.IsFalse(FuseRule.OverheatBursts(false, true, 5f, false), "not when dead");
        }
    }
}
