using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Totem Tobias, part one (card B8): the shuffle steps and stops, the totems go where the card says, his shot takes the
    /// element only near the totem, the aura's edge and pulse, and the Ice barrier takes one real hit.</summary>
    public class TobiasRuleTests
    {
        private const float Step = 0.6f;
        private const float Max = 6f;

        // ---- the shuffle --------------------------------------------------------------------------------

        [Test]
        public void TheShuffleStepsThroughTheThreeElementsInOrderFromItsStart()
        {
            var shuffle = new ElementShuffle();
            Assert.AreEqual(TotemElement.None, shuffle.Showing(0f, Step, Max), "nothing shows before Shift");
            shuffle.Start(1, 10f);
            Assert.AreEqual(ShufflePhase.Shuffling, shuffle.Phase);
            Assert.AreEqual(TotemElement.Earth, shuffle.Showing(10f, Step, Max));
            Assert.AreEqual(TotemElement.Earth, shuffle.Showing(10.59f, Step, Max));
            Assert.AreEqual(TotemElement.Ice, shuffle.Showing(10.61f, Step, Max));
            Assert.AreEqual(TotemElement.Fire, shuffle.Showing(11.21f, Step, Max), "wraps round");
            Assert.AreEqual(TotemElement.Earth, shuffle.Showing(11.81f, Step, Max));
        }

        [Test]
        public void StoppingKeepsTheElementShowingUntilItIsPlaced()
        {
            var shuffle = new ElementShuffle();
            shuffle.Start(0, 0f);
            Assert.AreEqual(TotemElement.Earth, shuffle.Stop(0.7f, Step, Max));
            Assert.AreEqual(ShufflePhase.Chosen, shuffle.Phase);
            Assert.AreEqual(TotemElement.Earth, shuffle.Showing(5f, Step, Max), "the clock no longer moves it");
            shuffle.Clear();
            Assert.AreEqual(ShufflePhase.Idle, shuffle.Phase);
            Assert.AreEqual(TotemElement.None, shuffle.Showing(5f, Step, Max));
            Assert.AreEqual(TotemElement.None, shuffle.Stop(5f, Step, Max), "nothing to stop");
        }

        [Test]
        public void RunningOutKeepsTheElementShowingAtTheEnd()
        {
            var shuffle = new ElementShuffle();
            shuffle.Start(0, 0f);
            Assert.IsFalse(shuffle.RunsOut(5.9f, Max));
            Assert.IsTrue(shuffle.RunsOut(6f, Max));
            // 6 s / 0.6 s = step 10 would be the 11th element; the shuffle never shows past its end, so the last one (step 9: Fire) stays.
            Assert.AreEqual(TotemElement.Fire, shuffle.Showing(9f, Step, Max));
            Assert.AreEqual(TotemElement.Fire, shuffle.Stop(9f, Step, Max));
        }

        [Test]
        public void TheCastersStopMessageDecidesTheElementOnEveryClient()
        {
            var shuffle = new ElementShuffle();
            shuffle.Start(0, 0f);
            shuffle.Choose(TotemElement.Ice);
            Assert.AreEqual(ShufflePhase.Chosen, shuffle.Phase);
            Assert.AreEqual(TotemElement.Ice, shuffle.Showing(0.1f, Step, Max));
        }

        [Test]
        public void TheStartIsOneOfTheThreeForAnySeed()
        {
            foreach (int seed in new[] { int.MinValue, -7, -1, 0, 1, 2, 3, 1234567, int.MaxValue })
            {
                int start = ElementShuffle.StartIndexFromSeed(seed);
                Assert.That(start, Is.InRange(0, 2), seed.ToString());
            }
            Assert.AreNotEqual(ElementShuffle.StartIndexFromSeed(0), ElementShuffle.StartIndexFromSeed(1));
        }

        // ---- placing ------------------------------------------------------------------------------------

        [Test]
        public void TheElementTotemGoesToTheCursorAtMostMaxTossAway()
        {
            Vector3 him = new Vector3(1f, 0f, 1f);
            Assert.AreEqual(new Vector3(1f, 0f, 7f), TotemPlacementRule.ElementPoint(him, new Vector3(1f, 2f, 7f), 10f), "the cursor's spot, on his floor");
            Vector3 far = TotemPlacementRule.ElementPoint(him, new Vector3(1f, 0f, 31f), 10f);
            Assert.AreEqual(10f, Vector3.Distance(him, far), 1e-4f);
            Assert.AreEqual(him, TotemPlacementRule.ElementPoint(him, him, 10f));
        }

        [Test]
        public void ItIsTossedOnlyBeyondTossBeyond()
        {
            Assert.IsFalse(TotemPlacementRule.Tossed(Vector3.zero, new Vector3(0f, 0f, 1.9f), 2f), "set down at his feet");
            Assert.IsTrue(TotemPlacementRule.Tossed(Vector3.zero, new Vector3(0f, 0f, 2.1f), 2f));
        }

        [Test]
        public void TheAirTotemSitsTowardTheCursorBetweenMinAndMax()
        {
            Vector3 him = new Vector3(5f, 1f, 5f);
            Assert.AreEqual(new Vector3(2f, 0f, 0f), TotemPlacementRule.AirOffset(him, him + new Vector3(2f, 3f, 0f), Vector3.forward, 1f, 3.5f));
            Assert.AreEqual(new Vector3(0f, 0f, 3.5f), TotemPlacementRule.AirOffset(him, him + new Vector3(0f, 0f, 20f), Vector3.right, 1f, 3.5f));
            Assert.AreEqual(new Vector3(-1f, 0f, 0f), TotemPlacementRule.AirOffset(him, him + new Vector3(-0.2f, 0f, 0f), Vector3.forward, 1f, 3.5f));
            Assert.AreEqual(new Vector3(1f, 0f, 0f), TotemPlacementRule.AirOffset(him, him, Vector3.right, 1f, 3.5f), "cursor on him: the aim");
        }

        // ---- his shot -----------------------------------------------------------------------------------

        [Test]
        public void HisShotTakesTheElementOnlyWithinRangeOfTheTotem()
        {
            Vector3 totem = new Vector3(10f, 0f, 0f);
            Assert.AreEqual(TotemElement.Ice, ElementShotRule.ShotElement(TotemElement.Ice, totem, new Vector3(-4.9f, 3f, 0f), 15f));
            Assert.AreEqual(TotemElement.None, ElementShotRule.ShotElement(TotemElement.Ice, totem, new Vector3(-5.1f, 0f, 0f), 15f));
            Assert.AreEqual(TotemElement.None, ElementShotRule.ShotElement(TotemElement.None, totem, totem, 15f), "no totem out");
        }

        [Test]
        public void TheAirTotemFiresFromItselfTowardTheCursor()
        {
            Vector3 d = ElementShotRule.EchoDirection(new Vector3(0f, 1.2f, 2f), new Vector3(10f, 0f, 2f), Vector3.forward);
            Assert.AreEqual(Vector3.right, d);
            Assert.AreEqual(Vector3.forward, ElementShotRule.EchoDirection(new Vector3(3f, 1f, 3f), new Vector3(3f, 0f, 3f), Vector3.forward));
        }

        // ---- the aura -----------------------------------------------------------------------------------

        [Test]
        public void TheAuraReachesItsRadiusOnTheFloorPlane()
        {
            Assert.IsTrue(TotemAuraRule.Inside(Vector3.zero, new Vector3(3.4f, 2f, 0f), 3.5f));
            Assert.IsFalse(TotemAuraRule.Inside(Vector3.zero, new Vector3(3.6f, 0f, 0f), 3.5f));
        }

        [Test]
        public void TheBarrierPulsesEveryFewSeconds()
        {
            Assert.IsTrue(TotemAuraRule.PulseDue(float.NegativeInfinity, 0f, 2.5f), "the first pulse at once");
            Assert.IsFalse(TotemAuraRule.PulseDue(1f, 3.4f, 2.5f));
            Assert.IsTrue(TotemAuraRule.PulseDue(1f, 3.5f, 2.5f));
        }

        // ---- the barrier --------------------------------------------------------------------------------

        [Test]
        public void TheBarrierTakesAShotABlastOrATouchButNotABurnAZoneOrHisOwnBlast()
        {
            Assert.IsTrue(BarrierRule.Takes(DamageSource.Projectile, 17f, false));
            Assert.IsTrue(BarrierRule.Takes(DamageSource.Splash, 27f, false));
            Assert.IsTrue(BarrierRule.Takes(DamageSource.Contact, 10f, false));
            Assert.IsFalse(BarrierRule.Takes(DamageSource.Burn, 3f, false));
            Assert.IsFalse(BarrierRule.Takes(DamageSource.Zone, 8f, false));
            Assert.IsFalse(BarrierRule.Takes(DamageSource.SuddenDeath, 8f, false));
            Assert.IsFalse(BarrierRule.Takes(DamageSource.Splash, 27f, true), "his own blast");
            Assert.IsFalse(BarrierRule.Takes(DamageSource.Projectile, 0f, false), "nothing to soften");
        }

        [Test]
        public void TheBarrierSoftensTheHitByItsShare()
        {
            Assert.AreEqual(13f, BarrierRule.Reduced(20f, 0.35f), 1e-4f);
            Assert.AreEqual(20f, BarrierRule.Reduced(20f, 0f), 1e-4f);
            Assert.AreEqual(0f, BarrierRule.Reduced(20f, 1.5f), 1e-4f, "never heals");
        }

        [Test]
        public void TheShellBurstsOnlyWhenAHitUsedTheBarrierUpBeforeItsEnd()
        {
            Assert.IsTrue(BarrierShellRule.EndedEarly(5000, 3000), "two seconds left: a hit took it");
            Assert.IsFalse(BarrierShellRule.EndedEarly(5000, 4950), "gone at its end: it ran out");
            Assert.IsFalse(BarrierShellRule.EndedEarly(0, 3000), "there was none");
            Assert.IsTrue(BarrierShellRule.EndedEarly(int.MinValue + 500, int.MaxValue - 500), "server time wraps");
        }

        [Test]
        public void ABarrierIsOneAtATimeAndANewOneRestartsIt()
        {
            var state = new StatusEffectState(0.6f, 0.6f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44 });
            state.Tick(2f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44 });
            Assert.AreEqual(1, state.StackCount(StatusKind.Barrier));
            Assert.AreEqual(0.35f, state.Magnitude(StatusKind.Barrier), 1e-5f);
            Assert.AreEqual(3f, state.Remaining(StatusKind.Barrier), 1e-5f);
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Barrier, 3f, 0.5f), 1e-5f, "a protection keeps its length");
        }

        [Test]
        public void TheEarthSlowIsOneSlowThatCountsInsideSlowAndTenacityShortensIt()
        {
            var state = new StatusEffectState(0.6f, 0.6f);
            for (int i = 0; i < 4; i++)
                state.Apply(new StatusEffectSpec { kind = StatusKind.AuraSlow, duration = 0.4f, magnitude = 0.2f, abilityId = 44 });
            Assert.AreEqual(0.2f, state.Magnitude(StatusKind.Slow), 1e-5f, "standing in it is 20%, however often it is renewed");
            Assert.AreEqual(0.4f, state.Remaining(StatusKind.Slow), 1e-5f, "the SLOWED label sees it");
            state.Apply(new StatusEffectSpec { kind = StatusKind.Slow, duration = 1f, magnitude = 0.35f, abilityId = 34 });
            Assert.AreEqual(0.55f, state.Magnitude(StatusKind.Slow), 1e-5f, "a flame wall's slow adds on top");
            Assert.AreEqual(0.2f, StatusDurationRule.Effective(StatusKind.AuraSlow, 0.4f, 0.5f), 1e-5f);
        }
    }
}
