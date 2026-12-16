using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.Net;

namespace Overpower.Tests
{
    /// <summary>Items and the OverPower key (cards C1, C2): the level and window rules, prices and Dominion picks, the carry, the key's
    /// window and cooldown, and each effect as the number the game computes with. Literal numbers, never the tuning asset's.</summary>
    public class ItemRuleTests
    {
        private static readonly float[] Levels = { 0.3f, 0.45f, 0.6f };

        // ---- level, window, permanent share ---------------------------------------------------------

        [Test]
        public void AnItemGivesItsLevelsNumberOnlyWhileTheWindowIsOpen()
        {
            Assert.AreEqual(0.3f, ItemRules.Value(Levels, 1, true, 0.25f), 1e-6f);
            Assert.AreEqual(0.45f, ItemRules.Value(Levels, 2, true, 0.25f), 1e-6f);
            Assert.AreEqual(0f, ItemRules.Value(Levels, 1, false, 0.25f), 1e-6f);
            Assert.AreEqual(0f, ItemRules.Value(Levels, 2, false, 0.25f), 1e-6f);
            Assert.AreEqual(0f, ItemRules.Value(Levels, 0, true, 0.25f), 1e-6f, "not carried");
        }

        [Test]
        public void LevelThreeKeepsAQuarterOfLevelOneOutsideTheWindow()
        {
            Assert.AreEqual(0.075f, ItemRules.Value(Levels, 3, false, 0.25f), 1e-6f);
            Assert.AreEqual(0f, ItemRules.Value(Levels, 3, false, 0f), 1e-6f);
        }

        [Test]
        public void LevelThreeInsideTheWindowGivesLevelTwosNumber()
        {
            Assert.AreEqual(0.45f, ItemRules.Value(Levels, 3, true, 0.25f), 1e-6f, "level 3 is no stronger than level 2 in the window");
            Assert.AreEqual(ItemRules.Value(Levels, 2, true, 0.25f), ItemRules.Value(Levels, 3, true, 0.25f), 1e-6f);
        }

        [Test]
        public void LevelThreesOnlyGainIsTheSmallPermanentPartOutsideTheWindow()
        {
            Assert.AreEqual(0f, ItemRules.Value(Levels, 2, false, 0.25f), 1e-6f);
            Assert.AreEqual(0.075f, ItemRules.Value(Levels, 3, false, 0.25f), 1e-6f, "a quarter of level 1's number, not of level 3's");
        }

        [Test]
        public void ALevelPastTheTableCountsAsTheTopLevel()
        {
            Assert.AreEqual(0.45f, ItemRules.Value(Levels, 5, true, 0.25f), 1e-6f);
            Assert.AreEqual(0.3f, ItemRules.Value(new[] { 0.3f }, 3, true, 0.25f), 1e-6f, "a short table uses its last number");
            Assert.AreEqual(0f, ItemRules.Value(null, 2, true, 0.25f), 1e-6f);
        }

        [Test]
        public void EachLevelHasItsOwnPrice()
        {
            int[] light = { 700, 900, 1100 };
            Assert.AreEqual(700, ItemRules.Price(1, light));
            Assert.AreEqual(900, ItemRules.Price(2, light));
            Assert.AreEqual(1100, ItemRules.Price(3, light));
            Assert.AreEqual(0, ItemRules.Price(4, light));
            Assert.AreEqual(0, ItemRules.Price(0, light));
        }

        [Test]
        public void DominionGivesOnePickBeforeRoundOneAndTwoAtEveryBreak()
        {
            Assert.AreEqual(0, ItemRules.PicksEarned(0, 1, 2));
            Assert.AreEqual(1, ItemRules.PicksEarned(1, 1, 2));
            Assert.AreEqual(3, ItemRules.PicksEarned(2, 1, 2));
            Assert.AreEqual(5, ItemRules.PicksEarned(3, 1, 2));
            Assert.AreEqual(2, ItemRules.PicksLeft(5, 3));
            Assert.AreEqual(0, ItemRules.PicksLeft(1, 3), "never below none");
        }

        // ---- the carry ------------------------------------------------------------------------------

        [Test]
        public void UpToThreeItemsEachBoughtLevelByLevel()
        {
            var carry = new ItemLoadout();
            Assert.AreEqual(ItemBuy.NewItem, carry.Check(4, 3));
            Assert.IsTrue(carry.Buy(4, 3));
            Assert.AreEqual(1, carry.LevelOf(4));
            Assert.AreEqual(ItemBuy.NextLevel, carry.Check(4, 3));
            Assert.IsTrue(carry.Buy(4, 3));
            Assert.IsTrue(carry.Buy(4, 3));
            Assert.AreEqual(3, carry.LevelOf(4));
            Assert.AreEqual(ItemBuy.TopLevel, carry.Check(4, 3));
            Assert.IsFalse(carry.Buy(4, 3));

            Assert.IsTrue(carry.Buy(9, 3));
            Assert.IsTrue(carry.Buy(15, 3));
            Assert.AreEqual(3, carry.Count);
            Assert.AreEqual(ItemBuy.SlotsFull, carry.Check(1, 3));
            Assert.IsFalse(carry.Buy(1, 3));
            Assert.AreEqual(5, carry.TotalLevels);
            Assert.AreEqual(ItemBuy.NotAnItem, carry.Check(0, 3));
        }

        [Test]
        public void ASmallerCarryLimitIsKept()
        {
            var carry = new ItemLoadout();
            carry.Buy(2, 2);
            carry.Buy(3, 2);
            Assert.AreEqual(ItemBuy.SlotsFull, carry.Check(5, 2));
            Assert.AreEqual(ItemBuy.NextLevel, carry.Check(3, 2));
        }

        [Test]
        public void ACarriedItemTheCatalogueNoLongerHasIsLeftOut()
        {
            var old = new ItemLoadout();
            old.Buy(8, 3); old.Buy(1, 3); old.Buy(1, 3); old.Buy(6, 3);
            var copy = new ItemLoadout();
            copy.DecodeKnown(old.Encode(), id => id != 8 && id != 6);
            Assert.AreEqual(1, copy.Count);
            Assert.AreEqual(1, copy.IdAt(0));
            Assert.AreEqual(2, copy.LevelOf(1));
            Assert.AreEqual(0, copy.LevelOf(8));
            Assert.AreEqual(ItemBuy.NewItem, copy.Check(3, 3), "the slots a removed item held are free again");

            copy.DecodeKnown(old.Encode(), null);
            Assert.AreEqual(3, copy.Count, "no filter keeps everything");
        }

        [Test]
        public void TheCarryCrossesTheWireInOneInt()
        {
            var carry = new ItemLoadout();
            carry.Buy(15, 3); carry.Buy(15, 3); carry.Buy(15, 3);
            carry.Buy(1, 3);
            carry.Buy(11, 3); carry.Buy(11, 3);
            int code = carry.Encode();
            Assert.AreNotEqual(0, code);

            var copy = new ItemLoadout();
            copy.Decode(code);
            Assert.AreEqual(3, copy.Count);
            Assert.AreEqual(3, copy.LevelOf(15));
            Assert.AreEqual(1, copy.LevelOf(1));
            Assert.AreEqual(2, copy.LevelOf(11));
            Assert.AreEqual(15, copy.IdAt(0), "the order bought is kept");

            copy.Decode(0);
            Assert.AreEqual(0, copy.Count);
            Assert.AreEqual(0, new ItemLoadout().Encode());
        }

        [Test]
        public void ClearEmptiesTheCarry()
        {
            var carry = new ItemLoadout();
            carry.Buy(3, 3);
            carry.Clear();
            Assert.AreEqual(0, carry.Count);
            Assert.AreEqual(0, carry.TotalLevels);
        }

        // ---- the key --------------------------------------------------------------------------------

        [Test]
        public void APressOpensTheWindowAndStartsTheCooldownFromThePress()
        {
            var key = new OverPowerKeyState(10f, 75f);
            Assert.IsTrue(key.IsReady);
            Assert.AreEqual(KeyPress.Opened, key.TryPress(true, false, true, true, true));
            Assert.IsTrue(key.IsOpen);
            Assert.AreEqual(1f, key.CooldownFraction, 1e-5f);
            Assert.IsFalse(key.Tick(9.9f, true, true));
            Assert.IsTrue(key.IsOpen);
            Assert.IsTrue(key.Tick(0.2f, true, true), "the tick the window runs out");
            Assert.IsFalse(key.IsOpen);
            Assert.AreEqual(64.9f, key.CooldownLeft, 1e-3f, "counted from the press");
            Assert.AreEqual(KeyPress.Cooling, key.TryPress(true, false, true, true, true));
            key.Tick(65f, true, true);
            Assert.IsTrue(key.IsReady);
        }

        [Test]
        public void APressIsRefusedDeadStunnedOrWithNoItems()
        {
            var key = new OverPowerKeyState(10f, 75f);
            Assert.AreEqual(KeyPress.Dead, key.TryPress(false, false, true, true, true));
            Assert.AreEqual(KeyPress.Stunned, key.TryPress(true, true, true, true, true));
            Assert.AreEqual(KeyPress.NoItems, key.TryPress(true, false, false, true, true));
            Assert.IsFalse(key.IsOpen, "nothing refused opened it");
            Assert.AreEqual(KeyPress.Opened, key.TryPress(true, true, true, false, true), "a stun blocks only while that rule is on");
        }

        [Test]
        public void WithoutTheItemRuleAPressOpensAnEmptyWindow()
        {
            var key = new OverPowerKeyState(10f, 75f);
            Assert.AreEqual(KeyPress.Opened, key.TryPress(true, false, false, true, false));
        }

        [Test]
        public void TheCooldownRunsWhileDeadOnlyWhenSet()
        {
            var key = new OverPowerKeyState(10f, 75f);
            key.TryPress(true, false, true, true, true);
            key.Tick(20f, false, false);
            Assert.AreEqual(75f, key.CooldownLeft, 1e-4f);
            key.Tick(20f, false, true);
            Assert.AreEqual(55f, key.CooldownLeft, 1e-4f);
        }

        [Test]
        public void DeathEndsTheWindowAndARoundStartMakesItReady()
        {
            var key = new OverPowerKeyState(10f, 75f);
            key.TryPress(true, false, true, true, true);
            Assert.IsTrue(key.EndWindow());
            Assert.IsFalse(key.IsOpen);
            Assert.IsFalse(key.EndWindow(), "already closed");
            key.MakeReady();
            Assert.IsTrue(key.IsReady);
            Assert.AreEqual(0f, key.CooldownFraction, 1e-6f);
        }

        [Test]
        public void TheEndWarningIsTheWindowsLastSeconds()
        {
            var key = new OverPowerKeyState(10f, 75f);
            Assert.IsFalse(key.InEndWarning(3f));
            key.TryPress(true, false, true, true, true);
            Assert.IsFalse(key.InEndWarning(3f));
            key.Tick(7.5f, true, true);
            Assert.IsTrue(key.InEndWarning(3f));
            Assert.AreEqual(0.25f, key.WindowFraction, 1e-4f);
        }

        [Test]
        public void TheWindowPropertyShowsWhileItsEndIsAhead()
        {
            int end = ItemProperties.EncodeWindow(5000);
            Assert.IsTrue(ItemProperties.TryDecodeWindow(end, out int decoded));
            Assert.IsTrue(ItemProperties.WindowOpen(decoded, 4000));
            Assert.IsFalse(ItemProperties.WindowOpen(decoded, 5000));
            Assert.IsFalse(ItemProperties.TryDecodeWindow(ItemProperties.NoWindow(), out _));
            Assert.IsFalse(ItemProperties.TryDecodeWindow("x", out _));
            Assert.IsTrue(ItemProperties.TryDecodeWindow(ItemProperties.EncodeWindow(0), out _), "a real end at server time 0 still reads as open");
            Assert.IsTrue(ItemProperties.WindowOpen(int.MinValue + 10, int.MaxValue - 10), "server time wraps");
            Assert.AreEqual(0, ItemProperties.ReadItems(null));
            Assert.AreEqual(0, ItemProperties.ReadItems("x"));
            Assert.AreEqual(77, ItemProperties.ReadItems(77));
        }

        // ---- effects as multipliers -----------------------------------------------------------------

        [Test]
        public void EachEffectBecomesTheNumberTheGameComputesWith()
        {
            Assert.AreEqual(1.3f, ItemRules.MoveSpeedMultiplier(0.3f), 1e-6f);
            Assert.AreEqual(1.2f, ItemRules.DamageMultiplier(0.2f), 1e-6f);
            Assert.AreEqual(1.25f * 1.2f, ItemRules.FireRateMultiplier(0.25f, 0.2f), 1e-6f, "Overclock and Afterburner multiply");
            Assert.AreEqual(0.4f, ItemRules.HeatMultiplier(0.6f), 1e-6f);
            Assert.AreEqual(0f, ItemRules.HeatMultiplier(1.5f), 1e-6f, "never negative heat");
            Assert.AreEqual(1.8f, ItemRules.ChargeRateMultiplier(0.8f), 1e-6f);
            Assert.AreEqual(0.5f, ItemRules.StatusLengthMultiplier(0.5f), 1e-6f);
            Assert.AreEqual(1.6f, ItemRules.ArmourDamageMultiplier(0.6f), 1e-6f);
            Assert.AreEqual(2f, ItemRules.HealAfterWound(10f, 0.8f), 1e-5f);
            Assert.AreEqual(0f, ItemRules.HealAfterWound(10f, 1.2f), 1e-5f);
            Assert.AreEqual(10f, ItemRules.HealAfterWound(10f, 0f), 1e-5f);
            Assert.AreEqual(0.5f, ItemRules.StoredShare(0.5f), 1e-6f);
            Assert.AreEqual(1f, ItemRules.StoredShare(3f), 1e-6f);
            Assert.AreEqual(0.45f, ItemRules.CooldownCut(0.45f), 1e-6f);
        }

        [Test]
        public void PlatingAddsHealthAndTakesAwayOnlyWhatIsAboveTheNewTop()
        {
            Assert.AreEqual(125f, ItemRules.HealthAfterPlatingChange(100f, 0f, 25f, 100f), 1e-5f);
            Assert.AreEqual(100f, ItemRules.HealthAfterPlatingChange(125f, 25f, 0f, 100f), 1e-5f);
            Assert.AreEqual(70f, ItemRules.HealthAfterPlatingChange(70f, 25f, 0f, 100f), 1e-5f, "the damage came off the plating first");
            Assert.AreEqual(3f, ItemRules.HealthAfterPlatingChange(3f, 55f, 0f, 100f), 1e-5f, "never kills");
            Assert.AreEqual(106f, ItemRules.HealthAfterPlatingChange(125f, 25f, 6f, 100f), 1e-5f, "a permanent share stays");
        }

        [Test]
        public void OnlyAWeaponsOwnHitsCountAsWeaponHits()
        {
            Assert.IsTrue(ItemRules.IsWeaponHit(3, -1, DamageSource.Projectile));
            Assert.IsTrue(ItemRules.IsWeaponHit(2, -1, DamageSource.Splash));
            Assert.IsFalse(ItemRules.IsWeaponHit(2, -1, DamageSource.Burn), "a burning ground the shot left");
            Assert.IsFalse(ItemRules.IsWeaponHit(-1, 12, DamageSource.Projectile), "an ability");
            Assert.IsFalse(ItemRules.IsWeaponHit(-1, -1, DamageSource.Zone));
        }

        // ---- Delay, Third Strike --------------------------------------------------------------------

        [Test]
        public void StoredDamageIsPaidEvenlyOverItsSecondsAndThenStops()
        {
            var ledger = new DelayedDamageLedger();
            var due = new List<DelayedDue>();
            ledger.Add(20f, 4f, 7, 2);
            Assert.AreEqual(20f, ledger.Pending, 1e-4f);
            ledger.Tick(1f, due);
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual(5f, due[0].Amount, 1e-4f);
            Assert.AreEqual(7, due[0].Actor);
            Assert.AreEqual(2, due[0].Team);
            due.Clear();
            ledger.Tick(5f, due);
            Assert.AreEqual(15f, due[0].Amount, 1e-4f, "never more than what was stored");
            Assert.AreEqual(0, ledger.Count);
            due.Clear();
            ledger.Tick(1f, due);
            Assert.AreEqual(0, due.Count);
        }

        [Test]
        public void EachStoredHitPaysOnItsOwnClockAndDeathClearsThem()
        {
            var ledger = new DelayedDamageLedger();
            var due = new List<DelayedDue>();
            ledger.Add(8f, 4f, 1, 1);
            ledger.Tick(2f, due);
            ledger.Add(8f, 4f, 3, 2);
            due.Clear();
            ledger.Tick(1f, due);
            Assert.AreEqual(2, due.Count);
            Assert.AreEqual(2f, due[0].Amount + 0f, 1e-4f);
            Assert.AreEqual(2f, due[1].Amount, 1e-4f);
            ledger.Clear();
            Assert.AreEqual(0f, ledger.Pending, 1e-6f);
            ledger.Add(0f, 4f, 1, 1);
            Assert.AreEqual(0, ledger.Count, "nothing stored, nothing kept");
        }

        [Test]
        public void EveryThirdHitFromOneAttackerStrikes()
        {
            var counter = new HitStreakCounter();
            Assert.IsFalse(counter.Count(5, 3));
            Assert.IsFalse(counter.Count(6, 3), "another attacker counts on its own");
            Assert.IsFalse(counter.Count(5, 3));
            Assert.IsTrue(counter.Count(5, 3));
            Assert.IsFalse(counter.Count(5, 3));
            Assert.IsFalse(counter.Count(5, 3));
            Assert.IsTrue(counter.Count(5, 3));
            counter.Clear();
            Assert.IsFalse(counter.Count(6, 3));
            Assert.IsFalse(counter.Count(6, 3));
            Assert.IsTrue(counter.Count(6, 3));
        }

        // ---- the hooks in the systems that already compute -------------------------------------------

        [Test]
        public void ArmourBreakerMultipliesOnlyWhatHitsTheArmour()
        {
            DamageResult plain = DamageResolver.Resolve(20f, false, 100f, 25f, 0f, 0f, 1f);
            Assert.AreEqual(20f, plain.ArmorAbsorbed, 1e-4f);
            DamageResult broken = DamageResolver.Resolve(20f, false, 100f, 25f, 0f, 0f, 1.5f);
            Assert.AreEqual(25f, broken.ArmorAbsorbed, 1e-4f, "30 against the armour, capped at the 25 there");
            Assert.AreEqual(20f - 25f / 1.5f, broken.HealthLost, 1e-4f, "the rest of the hit lands at its plain size");
            Assert.IsTrue(broken.ArmorBroke);
            DamageResult noArmour = DamageResolver.Resolve(20f, false, 100f, 0f, 0f, 0f, 1.5f);
            Assert.AreEqual(20f, noArmour.HealthLost, 1e-4f, "health takes no extra");
        }

        [Test]
        public void ItemSlowsAddToOtherSlowsUpToTheCapAndDoNotStackWithThemselves()
        {
            var state = new StatusEffectState(0.9f, 0.6f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Slow, duration = 2f, magnitude = 0.3f });
            state.Apply(new StatusEffectSpec { kind = StatusKind.ChillSlow, duration = 1f, magnitude = 0.1f });
            state.Apply(new StatusEffectSpec { kind = StatusKind.ChillSlow, duration = 1f, magnitude = 0.1f });
            Assert.AreEqual(0.4f, state.Magnitude(StatusKind.Slow), 1e-5f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.StrikeSlow, duration = 1f, magnitude = 0.5f });
            Assert.AreEqual(0.9f, state.Magnitude(StatusKind.Slow), 1e-5f, "capped");
            state.Tick(1.5f);
            Assert.AreEqual(0.3f, state.Magnitude(StatusKind.Slow), 1e-5f);
            Assert.AreEqual(0.5f, state.Remaining(StatusKind.Slow), 1e-5f);
        }

        [Test]
        public void ItemSlowsCountForTheSlowedLabel()
        {
            var state = new StatusEffectState(0.9f, 0.6f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.StrikeSlow, duration = 1f, magnitude = 0.5f });
            Assert.AreEqual(1f, state.Remaining(StatusKind.Slow), 1e-5f);
        }

        [Test]
        public void AWeakerWoundNeverReplacesAStrongerOneButRestartsItsTime()
        {
            var state = new StatusEffectState(0.9f, 0.6f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Wound, duration = 3f, magnitude = 0.8f });
            state.Tick(2f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Wound, duration = 3f, magnitude = 0.5f });
            Assert.AreEqual(0.8f, state.Magnitude(StatusKind.Wound), 1e-5f);
            Assert.AreEqual(3f, state.Remaining(StatusKind.Wound), 1e-5f);
            state.Tick(3.1f);
            state.Apply(new StatusEffectSpec { kind = StatusKind.Wound, duration = 3f, magnitude = 0.5f });
            Assert.AreEqual(0.5f, state.Magnitude(StatusKind.Wound), 1e-5f, "an ended wound is gone");
        }

        [Test]
        public void TenacityShortensStunsHoldsGroundingAndSlowsOnly()
        {
            Assert.AreEqual(1f, StatusDurationRule.Effective(StatusKind.ChillSlow, 2f, 0.5f), 1e-5f);
            Assert.AreEqual(1f, StatusDurationRule.Effective(StatusKind.StrikeSlow, 2f, 0.5f), 1e-5f);
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Burn, 3f, 0.5f), 1e-5f, "not a burn");
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.BurnStack, 3f, 0.5f), 1e-5f);
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Vulnerability, 3f, 0.5f), 1e-5f);
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Wound, 3f, 0.5f), 1e-5f);
        }

        [Test]
        public void MomentumCutsTheChargeNowRecharging()
        {
            var pool = new ChargePool(1, 10f);
            pool.TryConsume();
            pool.Tick(2f);
            pool.CutRemaining(0.25f);
            Assert.AreEqual(0.4f, pool.RechargeProgress, 1e-4f, "8 s left becomes 6");
            pool.CutRemaining(1f);
            Assert.AreEqual(1, pool.Available, "a full cut returns the charge");
            var full = new ChargePool(2, 10f);
            full.CutRemaining(0.5f);
            Assert.AreEqual(2, full.Available);
            Assert.AreEqual(0f, full.RechargeProgress, 1e-6f, "nothing recharging, nothing cut");
        }

        [Test]
        public void BatteryFillsTheMeterFasterFromTheFightOnly()
        {
            var meter = new UltimateChargeState(1000f, 1f, 0.5f, 150f, 75f) { RateMultiplier = 1.4f };
            meter.AddDamageDealt(100f);
            Assert.AreEqual(140f, meter.Current, 1e-3f);
            meter.AddDamageTaken(100f);
            Assert.AreEqual(210f, meter.Current, 1e-3f);
            meter.AddKill();
            Assert.AreEqual(420f, meter.Current, 1e-3f);
            meter.AddAssist();
            Assert.AreEqual(525f, meter.Current, 1e-3f);
            meter.AddFraction(0.1f);
            Assert.AreEqual(625f, meter.Current, 1e-3f, "a charge pack is not faster");
        }
        // ---- round 3: Vampiric Rounds and Afterburner ------------------------------------------------

        [Test]
        public void VampiricRoundsHealsItsShareOfTheDamageTheHitCanStillDeal()
        {
            Assert.AreEqual(4.8f, ItemRules.LifestealHeal(40f, 100f, 0.12f), 1e-5f);
            Assert.AreEqual(1.2f, ItemRules.LifestealHeal(40f, 10f, 0.12f), 1e-5f, "no more than the enemy had left");
            Assert.AreEqual(0f, ItemRules.LifestealHeal(40f, 100f, 0f), 1e-5f, "not carried or outside the window");
            Assert.AreEqual(0f, ItemRules.LifestealHeal(-5f, 100f, 0.16f), 1e-5f);
            Assert.AreEqual(0f, ItemRules.LifestealHeal(40f, -1f, 0.16f), 1e-5f, "a dead enemy gives nothing");
            Assert.AreEqual(40f, ItemRules.LifestealHeal(40f, 100f, 3f), 1e-5f, "never more than the damage");
        }

        [Test]
        public void OnlyAWeaponHitOnALiveUnprotectedEnemyHeals()
        {
            Assert.IsTrue(ItemRules.LifestealCounts(true, true, true, false));
            Assert.IsFalse(ItemRules.LifestealCounts(false, true, true, false), "an ability or a burn");
            Assert.IsFalse(ItemRules.LifestealCounts(true, false, true, false), "a teammate");
            Assert.IsFalse(ItemRules.LifestealCounts(true, true, false, false), "already dead");
            Assert.IsFalse(ItemRules.LifestealCounts(true, true, true, true), "immune or behind the respawn shield");
        }

        [Test]
        public void AfterburnerAndOverclockMultiplyTheFireRate()
        {
            Assert.AreEqual(1f, ItemRules.FireRateMultiplier(0f, 0f), 1e-6f);
            Assert.AreEqual(1.3f, ItemRules.FireRateMultiplier(0f, 0.3f), 1e-6f);
            Assert.AreEqual(1.15f * 1.2f, ItemRules.FireRateMultiplier(0.15f, 0.2f), 1e-6f);
            Assert.AreEqual(1f, ItemRules.FireRateMultiplier(-0.5f, -0.5f), 1e-6f, "never slower");
            Assert.AreEqual(1f, ItemRules.MoveSpeedMultiplier(-0.5f), 1e-6f, "Trackstar never slows");
        }

        [Test]
        public void ExtraExhaustOnlyEverMakesTheBarBigger()
        {
            Assert.AreEqual(100f, ItemRules.HeatMax(100f, 0f), 1e-5f, "not carried or outside the window");
            Assert.AreEqual(115f, ItemRules.HeatMax(100f, 115f), 1e-5f);
            Assert.AreEqual(130f, ItemRules.HeatMax(100f, 130f), 1e-5f);
            Assert.AreEqual(115f, ItemRules.Value(new[] { 115f, 130f, 130f }, 3, false, 1f), 1e-5f, "level 3: level 1's bar all the time");
            Assert.AreEqual(130f, ItemRules.Value(new[] { 115f, 130f, 130f }, 3, true, 1f), 1e-5f, "the window never goes past level 2");
        }

        [Test]
        public void TheBarGrowsKeepingTheWarningShare()
        {
            var state = new OverheatState(100f, 0.5f, 28f, 80f, 2f, 0.8f);
            state.SetMax(130f);
            Assert.AreEqual(130f, state.Max, 1e-5f);
            state.Add(105f);
            Assert.IsTrue(state.IsWarning, "80% of 130 = 104");
            Assert.IsFalse(state.IsSilenced);
            state.SetMax(100f);
            Assert.IsFalse(state.IsSilenced, "shrinking the bar never locks out");
            Assert.Less(state.Heat, 100f);
        }

        [Test]
        public void ThirdStrikesMarkMakesTheMarkersHitsLandHarder()
        {
            Assert.AreEqual(1.15f, ItemRules.VulnerableMultiplier(0.15f), 1e-6f);
            Assert.AreEqual(1.25f, ItemRules.VulnerableMultiplier(0.25f), 1e-6f);
            Assert.AreEqual(1f, ItemRules.VulnerableMultiplier(-1f), 1e-6f);
        }

        [Test]
        public void AnItemCanSetItsOwnLevelThreeNumberOutsideTheWindow()
        {
            float[] strike = { 0.15f, 0.25f, 0.25f };
            Assert.AreEqual(0.1f, ItemRules.Value(strike, 3, false, 0.5f, 0.1f), 1e-6f, "Third Strike keeps +10%, not half of 15%");
            Assert.AreEqual(0.075f, ItemRules.Value(strike, 3, false, 0.5f, -1f), 1e-6f, "-1 = the usual share");
            Assert.AreEqual(0.25f, ItemRules.Value(strike, 3, true, 0.5f, 0.1f), 1e-6f, "the window still gives level 2's number");
            Assert.AreEqual(0f, ItemRules.Value(strike, 2, false, 0.5f, 0.1f), 1e-6f, "only level 3 keeps anything");
        }

        [Test]
        public void OnlyTheShiftAbilityLightsTheAfterburner()
        {
            Assert.IsTrue(ItemRules.AfterburnerTriggers(true, 0.2f));
            Assert.IsFalse(ItemRules.AfterburnerTriggers(false, 0.2f), "right click, the ultimate, the gun");
            Assert.IsFalse(ItemRules.AfterburnerTriggers(true, 0f), "not carried or outside the window");
        }

        [Test]
        public void TheTwoNewItemsHaveTheirOwnNetworkNumbers()
        {
            Assert.AreEqual(16, (int)ItemEffect.VampiricRounds);
            Assert.AreEqual(17, (int)ItemEffect.Afterburner);
            var carry = new ItemLoadout();
            carry.Buy((int)ItemEffect.VampiricRounds, 3);
            carry.Buy((int)ItemEffect.Afterburner, 3);
            carry.Buy((int)ItemEffect.Afterburner, 3);
            var copy = new ItemLoadout();
            copy.Decode(carry.Encode());
            Assert.AreEqual(1, copy.LevelOf((int)ItemEffect.VampiricRounds));
            Assert.AreEqual(2, copy.LevelOf((int)ItemEffect.Afterburner));
        }
    }
}
