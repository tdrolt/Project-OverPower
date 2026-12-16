using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Missile Marcel (card B7): the game asks the guided rocket and Link rules where it matters, the turn travels as a fire RPC,
    /// his own blast reaches his health, and the kit's assets hold together (structure, never tuning numbers).</summary>
    public class MarcelKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string MarcelPath = "Assets/_Project/Design/Kits/07 Missile Marcel.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;
        private static KitDefinition Marcel() => AssetDatabase.LoadAssetAtPath<KitDefinition>(MarcelPath);

        // ---- the guided rocket ----------------------------------------------------------------------------

        [Test]
        public void APressTurnsHisWaitingRocketElseFiresAndHoldingNeverFiresIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.OnPress))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponFiring), nameof(WeaponFiring.GuidedRocketInReach))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_GuidedRocketInReach", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.InRedirectReach))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_GuidedRocketInReach", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.GuidedRedirectRange))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponFiring), nameof(WeaponFiring.GuidedRocketWaiting))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Of(typeof(WeaponFiring), "TryRedirect")));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_GuidedRocketWaiting", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.Waiting))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "Update", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.IsGuided))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HandlePrimaryPressed", Of(typeof(WeaponFiring), nameof(WeaponFiring.TryFire), System.Type.EmptyTypes)));
        }

        private static MethodInfo Of(System.Type type, string name, System.Type[] parameters) => type.GetMethod(name, Any, null, parameters, null);

        [Test]
        public void HeSeesTheRedirectReachRoundHimWhileARocketFlies()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Of(typeof(GuidedReachRingView), nameof(GuidedReachRingView.Ensure))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedReachRingView), "LateUpdate", Getter(typeof(WeaponFiring), nameof(WeaponFiring.GuidedRocketInFlight))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedReachRingView), "LateUpdate", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.GuidedRedirectRange))));
            Assert.Greater(Marcel().Weapon.GuidedRedirectRange, 0f, "his rocket has a reach");
        }

        // ---- Blink's after-image ----------------------------------------------------------------------------

        [Test]
        public void HisBlinkLeavesAnAfterImageHeCanGoBackToAndTheCooldownWaitsForIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BlinkAbility), nameof(BlinkAbility.TryBuildCast), Of(typeof(BlinkAfterImageRule), nameof(BlinkAfterImageRule.OnPress))));
            Assert.IsTrue(IlWiring.Uses(typeof(BlinkAbility), "get_AfterImageStands", Of(typeof(BlinkAfterImageRule), nameof(BlinkAfterImageRule.Stands))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BlinkAbility), nameof(BlinkAbility.OwnerTick), Getter(typeof(BlinkAbility), nameof(BlinkAbility.AfterImageStands))));
            Assert.IsTrue(IlWiring.Uses(typeof(BlinkAbility), "EndAfterImage", typeof(AbilityModule).GetMethod("SpendCharge", Any)), "the cooldown starts at the return or the fade");
            Assert.IsTrue(IlWiring.Uses(typeof(BlinkAbility), nameof(BlinkAbility.ExecuteCast), Of(typeof(BlinkAbility), "ShowAfterImage")));
            Assert.IsTrue(IlWiring.Uses(typeof(BlinkAbility), "ShowAfterImage", Of(typeof(AfterImageView), nameof(AfterImageView.Create))));
            Assert.IsTrue(IlWiring.Uses(typeof(AfterImageView), "LateUpdate", Of(typeof(BlinkAfterImageRule), nameof(BlinkAfterImageRule.Stands))));
        }

        [Test]
        public void HisBlinkLeavesNoAfterImageNowHisUltimateDoes()
        {
            // Tudor, round 7: the after-image moved from his Blink to his ultimate, Second Chance.
            BlinkAbility his = Marcel().Shift.ModulePrefab.GetComponent<BlinkAbility>();
            Assert.NotNull(his);
            Assert.AreEqual(0f, his.AfterImageSeconds, "no after-image, so no snap-back");
            Assert.IsFalse(Marcel().Shift.SoldInShop);
            Assert.NotNull(Marcel().Shift.Icon);
            Assert.IsNotEmpty(Marcel().Shift.Description);
            Assert.NotNull(Marcel().Shift.ModulePrefab.GetComponent<BlinkMarkView>(), "others still see the blink's shards and ring");

            AbilityDefinition ultimate = Marcel().Ultimate;
            SecondChanceAbility second = ultimate.ModulePrefab.GetComponent<SecondChanceAbility>();
            Assert.NotNull(second);
            Assert.IsFalse(ultimate.SoldInShop);
            Assert.NotNull(ultimate.Icon);
            Assert.IsNotEmpty(ultimate.Description);
            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(look.TryGetLook(ultimate.Id, out AbilityLook row));
            Assert.AreEqual(LookShape.Halo, row.Shape);
            var module = new SerializedObject(second);
            Assert.NotNull(module.FindProperty("castSound").objectReferenceValue);
            Assert.NotNull(module.FindProperty("returnSound").objectReferenceValue);
        }

        [Test]
        public void TheTurnTravelsAsTheFireRpcAndEveryClientTurnsItsOwnCopy()
        {
            MethodInfo rpc = typeof(Photon.Pun.PhotonView).GetMethod(nameof(Photon.Pun.PhotonView.RPC),
                new[] { typeof(string), typeof(Photon.Pun.RpcTarget), typeof(object[]) });
            Assert.IsNotEmpty(IlWiring.CallOffsets(Of(typeof(WeaponFiring), "TryRedirect"), rpc), "no new RPC: the fire RPC carries the turn");
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(WeaponFiring), "RPC_FireWeapon", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.IsRedirect))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "RPC_FireWeapon", Of(typeof(GuidedRocket), nameof(GuidedRocket.Redirect))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "Spawn", Of(typeof(WeaponFiring), "TrackGuided")));
        }

        [Test]
        public void TheBonusSetsDamageSpeedAndBlastRadiusEveryFrame()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "Update", Of(typeof(GuidedRocket), "ApplyBonus")));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.Bonus))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.Scale))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.DamageScale))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "Update", Of(typeof(GuidedRocket), "CapOutsideReach")));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "CapOutsideReach", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.MetresLeftOutsideReach))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "CapOutsideReach", Of(typeof(ProjectileMotor), nameof(ProjectileMotor.RestartRange))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(ProjectileContext), nameof(ProjectileContext.SetDamageMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(ProjectileMotor), nameof(ProjectileMotor.SetSpeed))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(ExplodeOnImpact), nameof(ExplodeOnImpact.SetRadiusMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), "ApplyBonus", Of(typeof(GuidedRocket), "GrowFlame")));
        }

        [Test]
        public void TheTurnHeadsForTheCursorOnANewFlightThatEndsThere()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), nameof(GuidedRocket.Redirect), Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.LegDirection))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), nameof(GuidedRocket.Redirect), Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.LegMetres))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), nameof(GuidedRocket.Redirect), Of(typeof(ProjectileMotor), nameof(ProjectileMotor.Redirect))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), nameof(GuidedRocket.Redirect), Of(typeof(ProjectileMotor), nameof(ProjectileMotor.RestartRange))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedRocket), nameof(GuidedRocket.Redirect), Of(typeof(ExplodeOnImpact), nameof(ExplodeOnImpact.RestartFlightClock))));
        }

        [Test]
        public void TheBlastIsDrawnAndDealtAtItsRealSizeAndHurtsHim()
        {
            MethodInfo current = Getter(typeof(ExplodeOnImpact), nameof(ExplodeOnImpact.CurrentSplashRadius));
            Assert.IsTrue(IlWiring.Uses(typeof(ExplodeOnImpact), "Detonate", current));
            Assert.IsTrue(IlWiring.Uses(typeof(ExplodeOnImpact), "SplashDamageAt", current));
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), "Despawn", current));
            Assert.IsTrue(IlWiring.Uses(typeof(ExplodeOnImpact), "IsFriendly", Of(typeof(GuidedRocketRule), nameof(GuidedRocketRule.BlastSpares))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(HitVerdictRule), nameof(HitVerdictRule.Classify))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(DamageInfo), nameof(DamageInfo.WithoutAttacker))),
                "killed by his own blast: nobody is credited");
        }

        // ---- Link -----------------------------------------------------------------------------------------

        [Test]
        public void TheSecondShotHasItsWindowAndTheCooldownStartsAtItOrAtTheEnd()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LinkAbility), nameof(LinkAbility.TryBuildCast), Of(typeof(LinkRule), nameof(LinkRule.SecondShotOpen))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LinkAbility), nameof(LinkAbility.OwnerTick), Of(typeof(LinkRule), nameof(LinkRule.CooldownStarts))));
            MethodInfo spend = typeof(AbilityModule).GetMethod("SpendCharge", Any);
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), nameof(LinkAbility.TryBuildCast), spend));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), nameof(LinkAbility.OwnerTick), spend));
        }

        [Test]
        public void TheCasterDecidesThePairFromTheTwoMarks()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LinkAbility), "HandleMarkerHit", Of(typeof(LinkRule), nameof(LinkRule.CanMark))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "HandleMarkerHit", Of(typeof(LinkRule), nameof(LinkRule.MarkHolds))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "HandleMarkerHit", Of(typeof(LinkRule), nameof(LinkRule.Resolve))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "HandleMarkerHit", Of(typeof(LinkRule), nameof(LinkRule.InReach))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Throw", Of(typeof(LinkAbility), "HandleMarkerHit")), "only through the marker's hit");
        }

        [Test]
        public void TheMarkedBodiesArePulledWithSilviusPullAndStunnedForThePair()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Link", Of(typeof(LinkRule), nameof(LinkRule.StunSeconds))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Link", Of(typeof(PullRule), nameof(PullRule.TowardEachOther))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Link", Of(typeof(LinkAbility), "Pull")));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Pull", Of(typeof(PlayerDisplacement), nameof(PlayerDisplacement.PullTo))));
            Assert.IsTrue(IlWiring.Uses(typeof(LinkAbility), "Pull", Of(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Apply))),
                "Apply is where Tenacity shortens the stun");
            Assert.IsTrue(IlWiring.Uses(typeof(LinkView), "LateUpdate", Of(typeof(LinkRule), nameof(LinkRule.CountdownShown))));
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void MarcelIsPlayableWithHisGuidedRocketLinkBlinkAndShield()
        {
            KitDefinition marcel = Marcel();
            Assert.NotNull(marcel);
            Assert.IsTrue(marcel.Playable);
            CollectionAssert.IsEmpty(marcel.Validate());

            WeaponDefinition gun = marcel.Weapon;
            Assert.IsTrue(gun.IsGuided);
            Assert.IsFalse(gun.SoldInShop, "kit only");
            Assert.IsFalse(gun.CanCharge, "a charge below 0 is how the turn travels");
            Assert.NotNull(gun.Icon);
            Assert.NotNull(gun.RedirectSfx);
            var weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(gun, weapons.Resolve(gun.Id), "the fire RPC finds it by id");

            GameObject rocket = gun.ProjectilePrefab;
            Assert.NotNull(rocket.GetComponent<GuidedRocket>());
            Assert.NotNull(rocket.GetComponent<ProjectileMotor>(), "a projectile, so it obeys the Dome");
            Assert.IsFalse(rocket.GetComponent<ExplodeOnImpact>().HurtsShooter, "his own blast does not hurt him (Tudor 9 Dec)");
            Assert.Greater(gun.GuidedBeyondReachMetres, 0f, "it cannot fly far past his turning reach");
            Assert.Greater(gun.GuidedMaxDamageBonus, gun.GuidedMaxBonus, "a long flight is rewarded in damage more than in speed and blast");
            Assert.IsNull(rocket.GetComponent<ScaleDamageWithDistance>(), "the guided bonus replaces it");
            Assert.NotNull(new SerializedObject(rocket.GetComponent<GuidedRocket>()).FindProperty("theme").objectReferenceValue);
            foreach (string today in new[] { "02 Rocket", "03 Rocket - Distance", "04 Rocket - Cursor Fire" })
            {
                var rocketToday = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/" + today + ".asset");
                Assert.IsFalse(rocketToday.IsGuided, today);
                Assert.IsFalse(rocketToday.ProjectilePrefab.GetComponent<ExplodeOnImpact>().HurtsShooter, today + " keeps sparing its shooter");
            }

            AbilityDefinition link = marcel.Secondary;
            Assert.AreEqual(AbilitySlot.Attachment, link.Slot);
            LinkAbility module = link.ModulePrefab.GetComponent<LinkAbility>();
            Assert.NotNull(module);
            Assert.IsFalse(link.MovesUser);
            GameObject marker = (GameObject)new SerializedObject(module).FindProperty("projectilePrefab").objectReferenceValue;
            Assert.NotNull(marker.GetComponent<ProjectileMotor>());
            Assert.NotNull(marker.GetComponent<AbilityHitRelay>());
            Assert.IsNull(marker.GetComponent<ApplyStatusOnHit>(), "the marker itself stuns nobody");

            Assert.AreEqual(AbilitySlot.Mobility, marcel.Shift.Slot);
            Assert.NotNull(marcel.Shift.ModulePrefab.GetComponent<BlinkAbility>());
            Assert.AreEqual(AbilitySlot.Ultimate, marcel.Ultimate.Slot);
            Assert.NotNull(marcel.Ultimate.ModulePrefab.GetComponent<SecondChanceAbility>());

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsFalse(link.SoldInShop);
            Assert.NotNull(link.Icon);
            Assert.IsNotEmpty(link.Description);
            Assert.IsTrue(look.TryGetLook(link.Id, out AbilityLook row));
            Assert.AreNotEqual(LookShape.NoLook, row.Shape);
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(marcel.LineFor(slot), slot.ToString());
            Assert.NotNull(look.linkShotSound);
            Assert.NotNull(look.linkMarkSound);
            Assert.NotNull(look.linkSnapSound);
        }
    }
}
