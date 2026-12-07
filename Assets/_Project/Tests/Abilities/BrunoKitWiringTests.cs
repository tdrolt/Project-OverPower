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
    /// <summary>Bouncey Bruno (card B5): the game asks the pad and Full Auto rules where it matters, every player and every bullet uses the
    /// pads, and the kit's assets hold together (structure only, never the tuning numbers).</summary>
    public class BrunoKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string BrunoPath = "Assets/_Project/Design/Kits/05 Bouncey Bruno.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;
        private static KitDefinition Bruno() => AssetDatabase.LoadAssetAtPath<KitDefinition>(BrunoPath);

        // ---- Full Auto -----------------------------------------------------------------------------------

        [Test]
        public void TheNextShotIsTheFullAutoFormExactlyWhileFullAutoRuns()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(WeaponFiring), "get_WeaponForNextShot", Of(typeof(FullAutoRule), nameof(FullAutoRule.FiresForm))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_WeaponForNextShot", Getter(typeof(WeaponFiring), nameof(WeaponFiring.FullAutoRunning))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_FullAutoRunning", Of(typeof(FullAutoRule), nameof(FullAutoRule.Running))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.FullAutoForm))), "paced and heated by the form");
        }

        [Test]
        public void FullAutoStartsOnTheCastAndEndsOnDeath()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(FullAutoAbility), nameof(FullAutoAbility.ExecuteCast), Of(typeof(WeaponFiring), nameof(WeaponFiring.StartFullAuto))));
            Assert.IsTrue(IlWiring.Uses(typeof(FullAutoAbility), nameof(FullAutoAbility.ExecuteCast), Of(typeof(FullAutoView), nameof(FullAutoView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(FullAutoAbility), nameof(FullAutoAbility.Interrupt), Of(typeof(FullAutoAbility), "Stop")));
            Assert.IsTrue(IlWiring.Uses(typeof(FullAutoAbility), "Stop", Of(typeof(WeaponFiring), nameof(WeaponFiring.EndFullAuto))));
            Assert.IsTrue(IlWiring.Uses(typeof(FullAutoView), "LateUpdate", Of(typeof(FullAutoRule), nameof(FullAutoRule.Running))), "the ring empties with the time");
        }

        // ---- rounds through the pads ---------------------------------------------------------------------

        [Test]
        public void EveryBulletAsksThePadsEachStepAndOnlyBulletsPass()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), nameof(ProjectileMotor.Initialize), Of(typeof(PortalPadRules), nameof(PortalPadRules.RoundPasses))));
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), nameof(ProjectileMotor.Step), Of(typeof(PortalPadField), nameof(PortalPadField.TryFindCrossing))));
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), "PassPair", Of(typeof(ProjectileMotor), nameof(ProjectileMotor.GrantExtraBounce))));
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), nameof(ProjectileMotor.GrantExtraBounce), Of(typeof(BounceOffWalls), nameof(BounceOffWalls.GrantExtraBounce))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadField), "Consider", Of(typeof(PortalPadRules), nameof(PortalPadRules.CrossingDistance))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadField), "Consider", Of(typeof(PortalPadRules), nameof(PortalPadRules.ExitPoint))));
        }

        [Test]
        public void ARoundThroughAPairFlashesBothEndsWhereMyTeamSeesIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), "PassPair", Of(typeof(PortalPadField), "RaisePassed")));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadView), "ShowRoundPassed", Of(typeof(PadFlash), nameof(PadFlash.Play))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadView), "ShowRoundPassed", Of(typeof(Overpower.Vision.TeamSight), nameof(Overpower.Vision.TeamSight.ShotShownAt))));
        }

        // ---- the pads ------------------------------------------------------------------------------------

        [Test]
        public void PadsArePlacedByTheRuleAndPairUpOnEveryClient()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PortalPadsAbility), nameof(PortalPadsAbility.TryBuildCast), Of(typeof(PortalPadRules), nameof(PortalPadRules.TryPlace))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadsAbility), nameof(PortalPadsAbility.ExecuteCast), Of(typeof(PortalPadsAbility), "SpendCharge")), "the cooldown starts with the second pad");
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPad), "OnPlaced", Of(typeof(PortalPadField), nameof(PortalPadField.Add))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPad), "OnDestroy", Of(typeof(PortalPadField), nameof(PortalPadField.Remove))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PortalPad), "Update", Of(typeof(PortalPadRules), nameof(PortalPadRules.Expired))));
        }

        [Test]
        public void PadsGoWhenBrunoDies()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadsAbility), nameof(PortalPadsAbility.Interrupt), Of(typeof(PortalPadsAbility), "DestroyOwnPads")));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadsAbility), "DestroyOwnPads", Of(typeof(NetworkedDeployable), nameof(NetworkedDeployable.RequestDestroy))));
        }

        [Test]
        public void EveryPlayerTravelsByPadUnlessGroundedHeldOrStunned()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Of(typeof(CastGate), nameof(CastGate.ForMovement))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsGrounded))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsHeld))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Of(typeof(PortalChannelState), nameof(PortalChannelState.Tick))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Of(typeof(PlayerDisplacement), nameof(PlayerDisplacement.TeleportTo))));
            Assert.IsTrue(IlWiring.Uses(typeof(PortalPadTraveller), "Update", Of(typeof(TeleportAbility), nameof(TeleportAbility.IsRootClear))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PortalPadTraveller), "SpotTrip", Of(typeof(PortalPadRules), nameof(PortalPadRules.IsTrip))));

            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Design/Resources/Multiplayer Player.prefab");
            Assert.NotNull(player.GetComponent<PortalPadTraveller>(), "every body, bots included, can travel");
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void BrunoIsPlayableWithHisBurstCoverPortalsAndFullAuto()
        {
            KitDefinition bruno = Bruno();
            Assert.NotNull(bruno);
            Assert.IsTrue(bruno.Playable);
            CollectionAssert.IsEmpty(bruno.Validate());

            Assert.NotNull(bruno.Secondary.ModulePrefab.GetComponent<DeployableCoverAbility>(), "today's Cover");

            Assert.AreEqual(AbilitySlot.Mobility, bruno.Shift.Slot);
            Assert.IsTrue(bruno.Shift.MovesUser, "travelling is movement");
            Assert.IsFalse(bruno.Shift.SoldInShop);
            Assert.NotNull(bruno.Shift.ModulePrefab.GetComponent<PortalPadsAbility>());

            Assert.AreEqual(AbilitySlot.Ultimate, bruno.Ultimate.Slot);
            Assert.IsFalse(bruno.Ultimate.SoldInShop);
            Assert.NotNull(bruno.Ultimate.ModulePrefab.GetComponent<FullAutoAbility>());

            foreach (AbilityDefinition own in new[] { bruno.Shift, bruno.Ultimate })
            {
                Assert.NotNull(own.Icon, own.name);
                Assert.IsNotEmpty(own.Description, own.name);
            }
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(bruno.LineFor(slot), slot.ToString());
        }

        [Test]
        public void HisBurstBouncesAndItsFullAutoFormIsTheSameRoundWithOneMoreBounce()
        {
            WeaponDefinition burst = Bruno().Weapon;
            WeaponDefinition form = burst.FullAutoForm;
            var today = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/07 Burst - Bounce.asset");

            Assert.AreNotSame(today, burst, "today's Bounce stays as it is for the old version");
            Assert.IsNull(today.FullAutoForm);
            Assert.NotNull(form);
            Assert.IsFalse(burst.SoldInShop);
            Assert.IsFalse(form.SoldInShop);
            Assert.IsNull(form.FullAutoForm);

            BounceOffWalls own = burst.ProjectilePrefab.GetComponent<BounceOffWalls>();
            BounceOffWalls auto = form.ProjectilePrefab.GetComponent<BounceOffWalls>();
            Assert.NotNull(own, "his rounds bounce (and off his own Cover)");
            Assert.NotNull(auto);
            Assert.AreEqual(own.MaxBounces + 1, auto.MaxBounces, "every round bounces one more time");
            Assert.AreEqual(own.DamagePerBounce, auto.DamagePerBounce);

            Assert.AreEqual(burst.Damage, form.Damage, "no other buff");
            Assert.AreEqual(burst.MaxRange, form.MaxRange);
            Assert.AreEqual(burst.ProjectileSpeed, form.ProjectileSpeed);
            Assert.AreEqual(1, form.ProjectilesPerShot, "a round at a time");
            Assert.AreEqual(burst.SequentialDelay, form.FireInterval, 1e-4f, "at the pace of the rounds inside one burst");
            Assert.AreEqual(burst.OverheatPerShot, form.OverheatPerShot * burst.ProjectilesPerShot, 0.05f, "heat as normal: a burst's heat per three rounds");

            var catalogue = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(burst, catalogue.Resolve(burst.Id), "the fire RPC finds it by id");
            Assert.AreSame(form, catalogue.Resolve(form.Id));
        }

        [Test]
        public void ThePadIsANetworkedObjectPhotonCanFindWithItsOwnLook()
        {
            var module = Bruno().Shift.ModulePrefab.GetComponent<PortalPadsAbility>();
            var prefab = (GameObject)new SerializedObject(module).FindProperty("padPrefab").objectReferenceValue;
            Assert.NotNull(prefab);
            Assert.AreSame(prefab, Resources.Load<GameObject>(prefab.name), "PhotonNetwork.Instantiate finds it by name in a Resources folder");
            Assert.NotNull(prefab.GetComponent<PortalPad>());
            Assert.NotNull(prefab.GetComponent<Photon.Pun.PhotonView>());
            Assert.IsNull(prefab.GetComponent<Portal>(), "today's portal registry would pair it with the Teleport's");
            Assert.IsNull(prefab.GetComponent<PortalView>());
            Assert.NotNull(prefab.GetComponent<PortalPadView>());
            Assert.NotNull(new SerializedObject(prefab.GetComponent<PortalPadView>()).FindProperty("theme").objectReferenceValue);
            Assert.AreEqual(0f, prefab.GetComponent<PortalPad>().LifetimeSeconds, "the pads time themselves as a pair");

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            KitDefinition bruno = Bruno();
            Assert.IsTrue(look.TryGetLook(bruno.Shift.Id, out AbilityLook padRow));
            Assert.IsTrue(look.TryGetLook(bruno.Ultimate.Id, out AbilityLook autoRow));
            Assert.AreNotEqual(LookShape.NoLook, padRow.Shape);
            Assert.AreNotEqual(LookShape.NoLook, autoRow.Shape);
            Assert.AreEqual(bruno.Shift.Id, new SerializedObject(prefab.GetComponent<PortalPadView>()).FindProperty("abilityId").intValue);
            Assert.NotNull(look.padPlaceSound);
            Assert.NotNull(look.padWarpSound);
            Assert.NotNull(look.fullAutoSound);
        }
    }
}
