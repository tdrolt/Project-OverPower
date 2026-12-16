using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Totem Tommy, part one (card B8): the element picker opens, picks, cancels and runs out, the totems go where the card says,
    /// his shot takes the element only near the totem, the aura's edge and pulse, and the Water barrier takes one real hit.</summary>
    public class TobiasRuleTests
    {
        private const float Seconds = 5f;

        // ---- the element picker -------------------------------------------------------------------------

        [Test]
        public void ThePickerIsClosedUntilOpenedAndRunsOutAfterItsSeconds()
        {
            var picker = new ElementPicker();
            Assert.IsFalse(picker.IsOpen(0f, Seconds), "closed before Shift");
            picker.Open(10f);
            Assert.IsTrue(picker.IsOpen(10f, Seconds));
            Assert.IsTrue(picker.IsOpen(14.99f, Seconds));
            Assert.IsFalse(picker.IsOpen(15f, Seconds), "5 s and it closes");
            Assert.IsTrue(picker.TimedOut(15f, Seconds));
            Assert.IsFalse(picker.TimedOut(14.99f, Seconds));
            picker.Close();
            Assert.IsFalse(picker.TimedOut(20f, Seconds), "a closed picker does not run out");
        }

        [Test]
        public void TheTimerShrinksFromFullToEmpty()
        {
            var picker = new ElementPicker();
            Assert.AreEqual(0f, picker.TimeLeft01(0f, Seconds), 1e-5f);
            picker.Open(2f);
            Assert.AreEqual(1f, picker.TimeLeft01(2f, Seconds), 1e-5f);
            Assert.AreEqual(0.5f, picker.TimeLeft01(4.5f, Seconds), 1e-5f);
            Assert.AreEqual(0f, picker.TimeLeft01(7f, Seconds), 1e-5f);
        }

        [Test]
        public void EachKeyPlacesItsElementAndLeftClickPlacesNothing()
        {
            Assert.AreEqual(TotemElement.Earth, ElementPicker.ElementOf(PickerKey.RightClick));
            Assert.AreEqual(TotemElement.Fire, ElementPicker.ElementOf(PickerKey.Shift));
            Assert.AreEqual(TotemElement.Ice, ElementPicker.ElementOf(PickerKey.Space), "Water");
            Assert.AreEqual(TotemElement.None, ElementPicker.ElementOf(PickerKey.Shoot));

            foreach (PickerKey key in new[] { PickerKey.RightClick, PickerKey.Shift, PickerKey.Space })
            {
                var picker = new ElementPicker();
                picker.Open(0f);
                Assert.AreEqual(ElementPicker.ElementOf(key), picker.Press(key, 1f, Seconds), key.ToString());
                Assert.IsFalse(picker.IsOpen(1f, Seconds), key + " closes it");
            }
        }

        [Test]
        public void AnyPickPlacesOnlyOnce()
        {
            var picker = new ElementPicker();
            picker.Open(0f);
            Assert.AreEqual(TotemElement.Fire, picker.Press(PickerKey.Shift, 1f, Seconds));
            Assert.AreEqual(TotemElement.None, picker.Press(PickerKey.Shift, 1.1f, Seconds), "closed: nothing more to place");
        }

        [Test]
        public void CancelAndTimeOutPlaceNothingAndSpendNothing()
        {
            var picker = new ElementPicker();
            picker.Open(0f);
            TotemElement cancelled = picker.Press(PickerKey.Shoot, 1f, Seconds);
            Assert.AreEqual(TotemElement.None, cancelled);
            Assert.IsFalse(picker.IsOpen(1f, Seconds), "left click closes it");
            Assert.IsFalse(ElementPicker.SpendsCooldown(cancelled));

            picker.Open(0f);
            TotemElement late = picker.Press(PickerKey.Space, 5.5f, Seconds);
            Assert.AreEqual(TotemElement.None, late, "a pick after the time ran out places nothing");
            Assert.IsFalse(ElementPicker.SpendsCooldown(late));

            Assert.IsTrue(ElementPicker.SpendsCooldown(TotemElement.Fire));
            Assert.IsTrue(ElementPicker.SpendsCooldown(TotemElement.Earth));
            Assert.IsTrue(ElementPicker.SpendsCooldown(TotemElement.Ice));
        }

        [Test]
        public void ReopeningStartsTheFiveSecondsAgain()
        {
            var picker = new ElementPicker();
            picker.Open(0f);
            picker.Press(PickerKey.Shoot, 1f, Seconds);
            picker.Open(10f);
            Assert.IsTrue(picker.IsOpen(14f, Seconds));
            Assert.AreEqual(TotemElement.Earth, picker.Press(PickerKey.RightClick, 14f, Seconds));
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

        [Test]
        public void TheAirTotemsCopyDealsItsShareOfTheShot()
        {
            Assert.AreEqual(0.5f, ElementShotRule.EchoDamageMultiplier(1f, 0.5f), 1e-5f);
            Assert.AreEqual(0.6f, ElementShotRule.EchoDamageMultiplier(1.2f, 0.5f), 1e-5f, "an item's boost on his shot carries over");
            Assert.AreEqual(1f, ElementShotRule.EchoDamageMultiplier(1f, 1.5f), 1e-5f, "never more than his own shot");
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
        public void TheBarrierHoldsUpToItsCapOfChargesAndEachPulseRefreshesThemAll()
        {
            var state = new StatusEffectState(0.6f, 0.6f);
            var pulse = new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44, stackCap = 3 };
            state.Apply(pulse);
            state.Tick(2f);
            state.Apply(pulse);
            state.Apply(pulse);
            state.Apply(pulse);
            Assert.AreEqual(3, state.StackCount(StatusKind.Barrier), "never past the cap");
            Assert.AreEqual(0.35f, state.Magnitude(StatusKind.Barrier), 1e-5f, "one charge's share, not the sum");
            Assert.AreEqual(3f, state.Remaining(StatusKind.Barrier), 1e-5f, "a pulse restarts every charge");
            state.Apply(new StatusEffectSpec { kind = StatusKind.Barrier, duration = 1f, magnitude = 0.35f, abilityId = 44, stackCap = 3 });
            Assert.AreEqual(3f, state.Remaining(StatusKind.Barrier), 1e-5f, "a shorter pulse never cuts the charges short");
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Barrier, 3f, 0.5f), 1e-5f, "a protection keeps its length");
        }

        [Test]
        public void AHitUsesUpOneChargeAtATime()
        {
            var state = new StatusEffectState(0.6f, 0.6f);
            var pulse = new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44, stackCap = 3 };
            state.Apply(pulse);
            state.Apply(pulse);
            Assert.AreEqual(0.35f, state.TakeOne(StatusKind.Barrier), 1e-5f);
            Assert.AreEqual(1, state.StackCount(StatusKind.Barrier));
            Assert.IsTrue(state.IsActive(StatusKind.Barrier));
            Assert.AreEqual(0.35f, state.TakeOne(StatusKind.Barrier), 1e-5f);
            Assert.IsFalse(state.IsActive(StatusKind.Barrier));
            Assert.AreEqual(0f, state.TakeOne(StatusKind.Barrier), 1e-5f, "none left");
        }

        [Test]
        public void WithoutACapTheBarrierIsOneCharge()
        {
            var state = new StatusEffectState(0.6f, 0.6f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44 });
            state.Apply(new StatusEffectSpec { kind = StatusKind.Barrier, duration = 3f, magnitude = 0.35f, abilityId = 44 });
            Assert.AreEqual(1, state.StackCount(StatusKind.Barrier));
        }

        [Test]
        public void TheLastPulseKeepsTheChargesUntilAfterSecondsPastTheTotemsEnd()
        {
            Assert.AreEqual(3f, TotemAuraRule.BarrierSeconds(5f, 2.5f, 3f, 3f), 1e-5f, "another pulse is coming");
            Assert.AreEqual(4f, TotemAuraRule.BarrierSeconds(1f, 2.5f, 3f, 3f), 1e-5f, "1 s of totem left, then 3 s more");
            Assert.AreEqual(5.5f, TotemAuraRule.BarrierSeconds(2.5f, 2.5f, 3f, 3f), 1e-5f, "the next pulse would fall at the end: none comes");
            Assert.AreEqual(3f, TotemAuraRule.BarrierSeconds(0f, 2.5f, 3f, 0f), 1e-5f, "never shorter than Barrier Seconds");
        }

        [Test]
        public void OneIceTotemGivesEachAllyThreeChargesInItsLife()
        {
            Assert.IsTrue(TotemAuraRule.GivesCharge(0, 3));
            Assert.IsTrue(TotemAuraRule.GivesCharge(2, 3));
            Assert.IsFalse(TotemAuraRule.GivesCharge(3, 3), "used charges do not come back");
            Assert.AreEqual(3f, TotemAuraRule.ChargeSeconds(1, 3, 6f, 2.5f, 3f, 3f), 1e-5f, "more pulses to come: the usual 3 s");
            Assert.AreEqual(9f, TotemAuraRule.ChargeSeconds(3, 3, 6f, 2.5f, 3f, 3f), 1e-5f, "the last charge: kept until 3 s after the totem");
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
