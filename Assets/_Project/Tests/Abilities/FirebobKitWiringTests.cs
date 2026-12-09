using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Net;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Firebob (card B4): the game asks the burn, spray, wall, trail and Fuse rules where it matters, and the kit's assets hold
    /// together (structure only, never the tuning numbers).</summary>
    public class FirebobKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string FirebobPath = "Assets/_Project/Design/Kits/04 Firebob.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        // ---- the burn ------------------------------------------------------------------------------------

        [Test]
        public void TheVictimLandsHisStacksWithItsOwnNumbersAndBurnsThemThroughTheFunnel()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Apply), Of(typeof(BurnStackRule), nameof(BurnStackRule.Landed))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "Update", Of(typeof(StatusEffectState), nameof(StatusEffectState.ConsumeStackedBurnDamage))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "Update", Of(typeof(PlayerStatusEffects), "ApplyStackedBurnDamage")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "ApplyStackedBurnDamage", Of(typeof(PlacedEffects), nameof(PlacedEffects.StatusBurn))),
                          "his burn counts as his damage");
        }

        [Test]
        public void EveryCopyShowsTheStacks()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Apply), Of(typeof(PlayerStatusEffects), "PublishBurnStacks")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.ClearAll), Of(typeof(PlayerStatusEffects), "PublishBurnStacks")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "PublishBurnStacks", Of(typeof(BurnStackProperty), nameof(BurnStackProperty.Encode))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "get_ShownBurnStacks", Of(typeof(BurnStackProperty), nameof(BurnStackProperty.ShownStacks))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "Start", Of(typeof(BurnStacksView), nameof(BurnStacksView.TryCreate))));
            Assert.IsTrue(IlWiring.Uses(typeof(BurnStacksView), "LateUpdate", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.ShownBurnStacks))));
            Assert.IsTrue(MatchPropertyReset.Build().ContainsKey(BurnStackProperty.Key), "a new match starts with nobody burning");
        }

        // ---- the flamethrower ----------------------------------------------------------------------------

        [Test]
        public void ASprayWeaponPulsesFireInsteadOfSpawningAShot()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "Spawn", Of(typeof(FlameSpray), nameof(FlameSpray.Pulse))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameSpray), "Fire", Of(typeof(ConeFilter), nameof(ConeFilter.SelectCandidates))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FlameSpray), "Fire", Of(typeof(BurnStackRule), nameof(BurnStackRule.StackDue))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameSpray), "Fire", Of(typeof(BurnStackRule), nameof(BurnStackRule.OneStack))));
        }

        // ---- the wall ------------------------------------------------------------------------------------

        [Test]
        public void TheWallCatchesACrossingOnceWithTheSlowAndAStack()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FlameWall), "CatchCrossings", Of(typeof(FlameWallRule), nameof(FlameWallRule.Entered))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameWall), "CatchCrossings", Of(typeof(FlameWallRule), nameof(FlameWallRule.Inside))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameWall), "Catch", Of(typeof(PlacedEffects), nameof(PlacedEffects.PlacedSlow))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameWall), "Catch", Of(typeof(BurnStackRule), nameof(BurnStackRule.OneStack))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameWallAbility), "WallCentre", Of(typeof(FlameWallRule), nameof(FlameWallRule.Centre))));
            Assert.IsTrue(IlWiring.Uses(typeof(FlameWallAbility), nameof(FlameWallAbility.TryBuildCast), Of(typeof(FlameWallRule), nameof(FlameWallRule.Along))));
        }

        // ---- the trail -----------------------------------------------------------------------------------

        [Test]
        public void TheTrailDropsBurnsAndStacksByItsRules()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FireTrail), "DropIfDue", Of(typeof(FireTrailRule), nameof(FireTrailRule.DropsPiece))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FireTrail), "Update", Of(typeof(FireTrailRule), nameof(FireTrailRule.PieceBurns))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FireTrail), "StandsInAnyPiece", Of(typeof(FireTrailRule), nameof(FireTrailRule.StandsIn))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FireTrail), "BurnStanding", Of(typeof(BurnStackRule), nameof(BurnStackRule.StackDue))));
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrail), "BurnStanding", Of(typeof(PlacedEffects), nameof(PlacedEffects.TrailBurn))));
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrailAbility), nameof(FireTrailAbility.ExecuteCast), Of(typeof(FireTrail), nameof(FireTrail.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrailAbility), "StopRunning", Of(typeof(PlayerMotor), nameof(PlayerMotor.RemoveSpeedMultiplier))));
        }

        [Test]
        public void TheTrailsPiecesSpreadByTheRuleInTheFireAndOnTheFloor()
        {
            MethodInfo spread = Of(typeof(FireTrailRule), nameof(FireTrailRule.PieceRadius));
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrail), "StandsInAnyPiece", spread), "the burn reaches as far as the piece has spread");
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrail), "SpreadPieces", spread));
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrail), "SpreadPieces", Of(typeof(FirePatch), nameof(FirePatch.Spread))), "and its fire spreads with it");
            Assert.IsTrue(IlWiring.Uses(typeof(FireTrail), "Update", Of(typeof(FireTrail), "SpreadPieces")));
        }

        [Test]
        public void TheWallStandsAsPillarsOfFireOverExactlyItsLength()
        {
            Assert.AreEqual(2, FlameLook.PillarCount(0.5f, 1f), "never fewer than one at each end");
            Assert.AreEqual(7, FlameLook.PillarCount(6f, 1f));
            Assert.AreEqual(9, FlameLook.PillarCount(6f, 0.75f));

            var root = new GameObject("Wall flames", typeof(ParticleSystem));
            new GameObject(FlameLook.CoreChildName, typeof(ParticleSystem)).transform.SetParent(root.transform, false);
            new GameObject("Embers", typeof(ParticleSystem)).transform.SetParent(root.transform, false);
            ArenaLook look = ScriptableObject.CreateInstance<ArenaLook>();
            try
            {
                look.flameWallPillarSpacing = 1f;
                var ramp = new Gradient();
                ParticleSystem flames = root.GetComponent<ParticleSystem>();
                FlameLook.ApplyPillars(flames, 6f, new FlameLook.FireColours(ramp, ramp, Color.white, Color.white), look, 1f);
                flames.Simulate(1.5f, false, true);
                var particles = new ParticleSystem.Particle[flames.main.maxParticles];
                int count = flames.GetParticles(particles);
                Assert.Greater(count, 0, "it burns");
                var columns = new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = particles[i].position;
                    Assert.LessOrEqual(Mathf.Abs(at.x), 3f + 1e-3f, "no fire past the wall's ends");
                    Assert.LessOrEqual(Mathf.Abs(at.z), 1e-3f, "each pillar stands on the wall's line");
                    Assert.GreaterOrEqual(at.y, 0f, "rising from the floor");
                    columns.Add(Mathf.RoundToInt(at.x * 100f));
                }
                Assert.LessOrEqual(columns.Count, 7, "standing in pillars, not strewn along it");
                Assert.Greater(columns.Count, 4, "along the whole length");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(look);
            }
            Assert.IsTrue(IlWiring.Uses(typeof(FirePatch), nameof(FirePatch.Take), Of(typeof(FlameLook), nameof(FlameLook.ApplyPillars))), "the wall is lit as pillars");
        }

        // ---- the Fuse ------------------------------------------------------------------------------------

        [Test]
        public void TheFuseBlowsOnTheOwnersClockAndADeathCancelsIt()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FuseAbility), nameof(FuseAbility.OwnerTick), Of(typeof(FuseRule), nameof(FuseRule.Explodes))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FuseAbility), nameof(FuseAbility.OwnerTick), Of(typeof(FuseRule), nameof(FuseRule.OverheatBursts))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(FuseAbility), "Blow", Of(typeof(FuseRule), nameof(FuseRule.Catches))));
            Assert.IsTrue(IlWiring.Uses(typeof(FuseAbility), "Blow", Of(typeof(PlacedEffects), nameof(PlacedEffects.FuseBlast))));
            Assert.IsTrue(IlWiring.Uses(typeof(FuseAbility), "Blow", Of(typeof(BurnStackRule), nameof(BurnStackRule.OneStack))));
            Assert.IsTrue(IlWiring.Uses(typeof(FuseAbility), nameof(FuseAbility.Interrupt), Of(typeof(FuseAbility), "Cancel")));
            Assert.IsTrue(IlWiring.Uses(typeof(FuseAbility), nameof(FuseAbility.TryBuildCast), Of(typeof(UltimateCharge), nameof(UltimateCharge.Spend))),
                          "the meter is spent at the cast");
            Assert.IsTrue(IlWiring.Uses(typeof(FuseRingView), "LateUpdate", Of(typeof(FuseRule), nameof(FuseRule.RingRadius))));
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void FirebobIsPlayableWithHisFlamethrowerWallTrailAndFuse()
        {
            var bob = AssetDatabase.LoadAssetAtPath<KitDefinition>(FirebobPath);
            Assert.NotNull(bob);
            Assert.IsTrue(bob.Playable);
            CollectionAssert.IsEmpty(bob.Validate());

            Assert.Greater(bob.Weapon.SprayConeDegrees, 0f, "a flamethrower");
            Assert.IsFalse(bob.Weapon.SoldInShop);
            Assert.NotNull(bob.Weapon.ProjectilePrefab.GetComponent<FlameConeVisual>(), "the spray is drawn as the Flame's cone");
            Assert.NotNull(bob.Weapon.Icon);
            Assert.NotNull(bob.Weapon.FireSfx);
            var catalogue = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(bob.Weapon, catalogue.Resolve(bob.Weapon.Id), "the fire RPC finds it by id");

            Assert.NotNull(bob.Secondary.ModulePrefab.GetComponent<FlameWallAbility>());
            Assert.NotNull(bob.Shift.ModulePrefab.GetComponent<FireTrailAbility>());
            Assert.IsTrue(bob.Shift.MovesUser, "grounded ends the trail");
            Assert.NotNull(bob.Ultimate.ModulePrefab.GetComponent<FuseAbility>());

            var abilities = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            foreach (AbilityDefinition own in new[] { bob.Secondary, bob.Shift, bob.Ultimate })
            {
                Assert.AreSame(own, abilities.Resolve(own.Id), own.name);
                Assert.IsFalse(own.SoldInShop, own.name);
                Assert.NotNull(own.Icon, own.name);
                Assert.IsNotEmpty(own.Description, own.name);
                Assert.IsTrue(look.TryGetLook(own.Id, out AbilityLook row), own.name);
                Assert.AreEqual(LookFamily.Fire, row.Family, own.name);
                Assert.AreNotEqual(LookShape.NoLook, row.Shape, own.name);
            }
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(bob.LineFor(slot), slot.ToString());
        }

        [Test]
        public void HisFireHasItsFlamesAndSounds()
        {
            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.NotNull(look.firebobFlames);
            Assert.NotNull(FlameLook.CoreOf(look.firebobFlames), "the flames have their hearts");
            Assert.NotNull(look.flameWallSound);
            Assert.NotNull(look.fireTrailSound);
            Assert.NotNull(look.fuseToneSound);
            Assert.NotNull(look.fuseBlastSound);
        }
    }
}
