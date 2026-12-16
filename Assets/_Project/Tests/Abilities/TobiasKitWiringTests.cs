using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Net;
using Overpower.UI;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Totem Tobias, part one (card B8): the game asks the totem rules where it matters, his shot is swapped in one place, the air
    /// totem's copy travels as a fire message, the element picker takes his four keys while it is open, the barrier is decided in the one damage funnel, and the
    /// kit's assets hold together (structure, never tuning numbers).</summary>
    public class TobiasKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string TobiasPath = "Assets/_Project/Design/Kits/08 Totem Tommy.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;
        private static KitDefinition Tobias() => AssetDatabase.LoadAssetAtPath<KitDefinition>(TobiasPath);

        // ---- his shot ------------------------------------------------------------------------------------

        [Test]
        public void HisNextShotIsSwappedForTheElementShotInOnePlace()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_WeaponForNextShot", Of(typeof(WeaponDefinition), nameof(WeaponDefinition.ElementShotFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_WeaponForNextShot", Getter(typeof(WeaponFiring), nameof(WeaponFiring.ShotElement))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_ShotElement", Of(typeof(ElementShotRule), nameof(ElementShotRule.ShotElement))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "get_ShotElement", Of(typeof(ElementTotem), nameof(ElementTotem.LiveFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponFiring), nameof(WeaponFiring.WeaponForNextShot))));
        }

        [Test]
        public void TheAirTotemFiresHisShotAsAFireMessageOfItsOwn()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", typeof(SentShot).GetConstructors()[0]), "every pull is told");
            MethodInfo rpc = typeof(Photon.Pun.PhotonView).GetMethod(nameof(Photon.Pun.PhotonView.RPC),
                new[] { typeof(string), typeof(Photon.Pun.RpcTarget), typeof(object[]) });
            Assert.IsNotEmpty(IlWiring.CallOffsets(Of(typeof(WeaponFiring), nameof(WeaponFiring.FireEcho)), rpc), "no new RPC: the fire RPC carries the copy");
            Assert.IsTrue(IlWiring.Uses(typeof(AirTotemAbility), nameof(AirTotemAbility.OnEquip), typeof(WeaponFiring).GetEvent(nameof(WeaponFiring.ShotSent)).AddMethod));
            Assert.IsTrue(IlWiring.Uses(typeof(AirTotemAbility), "HandleShotSent", Of(typeof(WeaponFiring), nameof(WeaponFiring.FireEcho))));
            Assert.IsTrue(IlWiring.Uses(typeof(AirTotemAbility), "HandleShotSent", Of(typeof(ElementShotRule), nameof(ElementShotRule.EchoDirection))));
            Assert.IsTrue(IlWiring.Uses(typeof(AirTotemAbility), "HandleShotSent", Of(typeof(ElementShotRule), nameof(ElementShotRule.EchoDamageMultiplier))),
                          "the copy deals its share");
            Assert.IsFalse(IlWiring.Uses(typeof(WeaponFiring), nameof(WeaponFiring.FireEcho), typeof(SentShot).GetField(nameof(SentShot.DamageMultiplier))),
                           "the copy sends the damage handed in, not his shot's");
            Assert.IsTrue(IlWiring.Uses(typeof(AirTotemAbility), nameof(AirTotemAbility.TryBuildCast), Of(typeof(TotemPlacementRule), nameof(TotemPlacementRule.AirOffset))));
        }

        // ---- the element picker and the element totem ------------------------------------------------------

        private static readonly MethodInfo Press = Of(typeof(ElementPicker), nameof(ElementPicker.Press));
        private static readonly MethodInfo PickerOpenGetter = Getter(typeof(ElementTotemAbility), nameof(ElementTotemAbility.PickerOpen));

        [Test]
        public void RightClickAndSpaceReachThePickerBeforeTheAirTotemAndTheUltimate()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "Update", Of(typeof(AbilityRunner), "AnotherTakesPress")));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "AnotherTakesPress", Of(typeof(AbilityModule), nameof(AbilityModule.TakesPressOf))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TakesPressOf), PickerOpenGetter),
                          "closed, the air totem and the ultimate get their presses as before");
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TakesPressOf), Of(typeof(ElementTotemAbility), "TryBuildPlacement")));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TakesPressOf), Of(typeof(AbilityModule), "SendPhase")),
                          "the pick travels as a later phase of the one cast message");
        }

        [Test]
        public void ShiftOpensTheClosedPickerAndPlacesFireOnceItIsOpen()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TryBuildCast), PickerOpenGetter));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TryBuildCast), Of(typeof(ElementTotemAbility), "TryBuildPlacement")));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.ExecuteCast), Of(typeof(ElementPicker), nameof(ElementPicker.Open))),
                          "the caster's copy of the open message opens it");
        }

        [Test]
        public void PlacingCostsTheCooldownAndPutsTheTotemWhereTheRuleSays()
        {
            MethodInfo spend = typeof(AbilityModule).GetMethod("SpendCharge", Any);
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "TryBuildPlacement", Press));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotemAbility), "TryBuildPlacement", Of(typeof(ElementPicker), nameof(ElementPicker.SpendsCooldown))),
                          "a cancel or a time-out places nothing and spends nothing");
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "TryBuildPlacement", spend));
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.TryBuildCast), spend), "opening costs nothing");
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "TotemSpot", Of(typeof(TotemPlacementRule), nameof(TotemPlacementRule.ElementPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "TryBuildPlacement", Of(typeof(ElementTotemAbility), "TotemSpot")));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.ExecuteCast), Of(typeof(TotemPlacementRule), nameof(TotemPlacementRule.Tossed))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.ExecuteCast), Of(typeof(ElementTotem), nameof(ElementTotem.Place))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.ExecuteCast), Of(typeof(ElementPicker), nameof(ElementPicker.Close))));
        }

        [Test]
        public void LeftClickCancelsThePickerOnTheSameClickThatFiresTheWeapon()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.OnEquip), typeof(PlayerInputRouter).GetEvent(nameof(PlayerInputRouter.PrimaryPressed)).AddMethod));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "OnDestroy", typeof(PlayerInputRouter).GetEvent(nameof(PlayerInputRouter.PrimaryPressed)).RemoveMethod));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), "HandleShootPressed", Press));
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), "HandleShootPressed", typeof(AbilityModule).GetMethod("SpendCharge", Any)), "a cancel spends nothing");
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), "HandleShootPressed", Of(typeof(AbilityModule), "SendPhase")), "nothing is sent");
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "OnEnable", typeof(PlayerInputRouter).GetEvent(nameof(PlayerInputRouter.PrimaryPressed)).AddMethod),
                          "the weapon still listens to the same click");
        }

        [Test]
        public void ThePickerClosesByItselfAfterItsSeconds()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotemAbility), nameof(ElementTotemAbility.OwnerTick), Of(typeof(ElementPicker), nameof(ElementPicker.TimedOut))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.OwnerTick), Of(typeof(ElementPicker), nameof(ElementPicker.Close))));
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.OwnerTick), typeof(AbilityModule).GetMethod("SpendCharge", Any)));
        }

        [Test]
        public void ThePickerAddsNoRpcAndSendsNothingButPlacements()
        {
            foreach (System.Type type in new[] { typeof(ElementTotemAbility), typeof(ElementPicker), typeof(ElementGlyphView) })
                foreach (MethodInfo method in type.GetMethods(Any | BindingFlags.DeclaredOnly))
                    Assert.IsFalse(method.IsDefined(typeof(Photon.Pun.PunRPC), true), type.Name + "." + method.Name);
            MethodInfo rpc = typeof(Photon.Pun.PhotonView).GetMethod(nameof(Photon.Pun.PhotonView.RPC),
                new[] { typeof(string), typeof(Photon.Pun.RpcTarget), typeof(object[]) });
            foreach (string name in new[] { "TakesPressOf", "TryBuildCast", "OwnerTick", "HandleShootPressed", "TryBuildPlacement", "ExecuteCast" })
                Assert.IsFalse(IlWiring.CallsAcrossAssemblies(typeof(ElementTotemAbility), name, rpc), name + " goes through the runner's one cast message");
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), "OwnerTick", Of(typeof(AbilityModule), "SendPhase")), "a time-out is local");
            Assert.IsFalse(IlWiring.Uses(typeof(ElementTotemAbility), "HandleShootPressed", Of(typeof(AbilityModule), "SendPhase")), "a cancel is local");
        }

        [Test]
        public void TheAuraBurnsSlowsAndShieldsThroughTheSharedEffects()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Update", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.PulseDue))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotem), "TouchBodies", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.Inside))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Touch", Of(typeof(PlacedEffects), nameof(PlacedEffects.TotemBurn))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Touch", Of(typeof(PlacedEffects), nameof(PlacedEffects.TotemSlow))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Touch", Of(typeof(PlacedEffects), nameof(PlacedEffects.TotemBarrier))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ElementTotem), "Touch", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.GivesCharge))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Touch", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.ChargeSeconds))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemAuraRule), nameof(TotemAuraRule.ChargeSeconds), Of(typeof(TotemAuraRule), nameof(TotemAuraRule.BarrierSeconds))),
                          "the last pulse keeps the charges past the totem's end");
            Assert.AreEqual(3, PlacedEffects.TotemBarrier(3f, 0.35f, 3, 44, 0).stackCap, "the charge cap travels with the pulse");
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotem), "Touch", Of(typeof(FriendlyFire), nameof(FriendlyFire.IsSelfOrTeammate))) ||
                          IlWiring.Uses(typeof(ElementTotem), "TouchBodies", Of(typeof(FriendlyFire), nameof(FriendlyFire.IsSelfOrTeammate))));
        }

        [Test]
        public void ThePickerOffersItsFourSquaresToTheHud()
        {
            Assert.IsTrue(typeof(ISlotPicker).IsAssignableFrom(typeof(ElementTotemAbility)));
            Assert.IsFalse(typeof(ISlotIcon).IsAssignableFrom(typeof(ElementTotemAbility)), "the shuffle's icon swap is gone");
            Assert.IsTrue(IlWiring.Uses(typeof(ElementGlyphView), "LateUpdate", Getter(typeof(WeaponFiring), nameof(WeaponFiring.ShotElement))));
            Assert.IsTrue(IlWiring.Uses(typeof(ElementTotemAbility), nameof(ElementTotemAbility.SquareFor), Of(typeof(TotemLook), nameof(TotemLook.ColourOf))));
        }

        // ---- the barrier -----------------------------------------------------------------------------------

        [Test]
        public void TheBarrierIsDecidedInTheOneDamageFunnelOnTheVictimsClient()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(BarrierRule), nameof(BarrierRule.Takes))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(BarrierRule), nameof(BarrierRule.Reduced))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.ConsumeBarrier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.ConsumeBarrier), Of(typeof(PlayerStatusEffects), "PublishBarrier")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.ConsumeBarrier), Of(typeof(StatusEffectState), nameof(StatusEffectState.TakeOne))),
                          "a hit uses up one charge, not all");
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "Start", Of(typeof(BarrierShellView), nameof(BarrierShellView.TryCreate))));
            Assert.IsTrue(MatchPropertyReset.Build().ContainsKey(BarrierProperty.Key), "a new match starts with no barriers");
        }

        // ---- part two: the element shots and the ultimate ---------------------------------------------------

        [Test]
        public void AnElementShotPacesAndHeatsByItsOwnNumbers()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Of(typeof(WeaponDefinition), nameof(WeaponDefinition.PacedBy))));
        }

        [Test]
        public void TheBoulderArcsAndBouncesByTheRule()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BoulderLob), "LateUpdate", Of(typeof(BoulderRule), nameof(BoulderRule.ArcHeight))));
            Assert.IsTrue(IlWiring.Uses(typeof(BoulderLob), "Bounce", Of(typeof(BoulderRule), nameof(BoulderRule.BouncePoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(BoulderLob), nameof(BoulderLob.OnExpired), Of(typeof(BoulderLob), "Bounce")));
            Assert.IsTrue(IlWiring.Uses(typeof(BoulderLob), nameof(BoulderLob.OnSpawned), Of(typeof(ProjectileContext), nameof(ProjectileContext.SetDamageMultiplier))),
                          "the bounce deals its share");
        }

        [Test]
        public void TheUltimateIsCastOnlyWithATotemOutAndHoldsItForItsLength()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), "get_IsReady", Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.CanCast))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(TotemBurstAbility), nameof(TotemBurstAbility.TryBuildCast), Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.CanCast))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), nameof(TotemBurstAbility.TryBuildCast), Of(typeof(UltimateCharge), nameof(UltimateCharge.Spend))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), nameof(TotemBurstAbility.TryBuildCast), Of(typeof(ElementTotem), nameof(ElementTotem.LiveFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), nameof(TotemBurstAbility.ExecuteCast), Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.HoldSeconds))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), nameof(TotemBurstAbility.ExecuteCast), Of(typeof(ElementTotem), nameof(ElementTotem.KeepFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurstAbility), nameof(TotemBurstAbility.ExecuteCast), Of(typeof(TotemBurst), nameof(TotemBurst.Begin))));
            Assert.IsTrue(typeof(ISlotIcon).IsAssignableFrom(typeof(TotemBurstAbility)), "the HUD slot shows which one it will cast");
        }

        [Test]
        public void ThePillarsBurnByTheRuleAndAtMostTwiceASecond()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(TotemBurst), "SweepPillars", Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.TouchReady))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "SweepPillars", Of(typeof(PlacedEffects), nameof(PlacedEffects.TotemPillar))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "Swept", Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.PillarDegrees))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(TotemBurst), "Swept", Of(typeof(TotemUltimateRule), nameof(TotemUltimateRule.PillarTouches))));
        }

        [Test]
        public void EarthThrowsUpAsAStunAndIceWardsThroughTheReductionStack()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "ThrowUp", Of(typeof(PlacedEffects), nameof(PlacedEffects.TotemThrow))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(TotemBurst), "ThrowUp", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.Inside))));
            Assert.AreEqual(StatusKind.Stun, PlacedEffects.TotemThrow(1f, 45, 0).kind, "works as a stun");
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(TotemBurst), "HoldWard", Of(typeof(TotemAuraRule), nameof(TotemAuraRule.Inside))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "HoldWard", Of(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.AddDamageReduction))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "LetGo", Of(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.RemoveDamageReduction))));
            Assert.IsTrue(IlWiring.Uses(typeof(TotemBurst), "End", Of(typeof(TotemBurst), "ReleaseWard")));
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void TobiasHasHisElementShotsAndUltimateAndIsPlayable()
        {
            KitDefinition tobias = Tobias();
            WeaponDefinition gun = tobias.Weapon;
            var weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            foreach (TotemElement kind in new[] { TotemElement.Fire, TotemElement.Earth, TotemElement.Ice })
            {
                WeaponDefinition shot = gun.ElementShotFor(kind);
                Assert.AreNotSame(gun, shot, kind + ": its own shot");
                Assert.AreSame(shot, weapons.Resolve(shot.Id), kind + ": the fire RPC finds it by id");
                Assert.IsFalse(shot.SoldInShop, kind + ": kit only");
                Assert.AreEqual(0f, shot.ElementShotRange, kind + ": an element shot does not change again");
                ElementShotLook look = shot.ProjectilePrefab.GetComponent<ElementShotLook>();
                Assert.NotNull(look, kind + ": shows its element");
                Assert.AreEqual(kind, look.Element, kind.ToString());
                Assert.NotNull(shot.FireSfx, kind + ": its own sound");
            }
            GameObject boulder = gun.ElementShotFor(TotemElement.Earth).ProjectilePrefab;
            Assert.NotNull(boulder.GetComponent<BoulderLob>());
            Assert.AreEqual(0f, new SerializedObject(boulder.GetComponent<BoulderLob>()).FindProperty("bounceMetres").floatValue, "it lands once and that is all");
            Assert.NotNull(boulder.GetComponent<ExplodeOnImpact>());
            Assert.NotNull(boulder.GetComponent<DetonateAtCursor>());
            Assert.Greater(gun.ElementShotFor(TotemElement.Fire).ProjectilesPerShot, 1, "a cone of projectiles");

            AbilityDefinition ultimate = tobias.Ultimate;
            Assert.AreEqual(AbilitySlot.Ultimate, ultimate.Slot);
            TotemBurstAbility module = ultimate.ModulePrefab.GetComponent<TotemBurstAbility>();
            Assert.NotNull(module);
            foreach (string icon in new[] { "fireIcon", "earthIcon", "iceIcon", "noTotemIcon" })
                Assert.NotNull(new SerializedObject(module).FindProperty(icon).objectReferenceValue, icon);
            Assert.IsFalse(ultimate.SoldInShop);
            Assert.NotNull(ultimate.Icon);
            Assert.IsNotEmpty(ultimate.Description);
            var arena = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(arena.TryGetLook(ultimate.Id, out AbilityLook row));
            Assert.AreEqual(LookShape.TotemBurst, row.Shape);
            foreach (AudioClip clip in new[] { arena.totemPillarsSound, arena.totemEarthThrowSound, arena.totemIceWardSound })
                Assert.NotNull(clip);
            Assert.IsTrue(tobias.Playable, "his kit is complete");
        }

        [Test]
        public void TobiasHasHisPistolAirTotemAndElementTotem()
        {
            KitDefinition tobias = Tobias();
            Assert.NotNull(tobias);
            CollectionAssert.IsEmpty(tobias.Validate());
            Assert.AreEqual("Totem Tommy", tobias.DisplayName, "his name on every screen");

            WeaponDefinition gun = tobias.Weapon;
            var baseline = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/01 Baseline.asset");
            Assert.IsFalse(gun.SoldInShop, "kit only");
            Assert.AreEqual(baseline.FireInterval, gun.FireInterval, 1e-4f, "the Baseline's pace (Tudor 9 Dec)");
            Assert.Greater(gun.Damage, 0f, "set by the 6 s kill table (Tudor 16 Dec)");
            Assert.Less(gun.MaxRange, baseline.MaxRange, "shorter than the Baseline");
            Assert.Greater(gun.ElementShotRange, 0f, "his shot can change near the totem");
            Assert.AreEqual(0f, baseline.ElementShotRange, "today's Baseline never changes its shot");
            Assert.NotNull(gun.Icon);
            var weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(gun, weapons.Resolve(gun.Id), "the fire RPC finds it by id");
            foreach (TotemElement kind in new[] { TotemElement.None, TotemElement.Fire, TotemElement.Earth, TotemElement.Ice })
                Assert.NotNull(gun.ElementShotFor(kind), kind.ToString());

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            AbilityDefinition air = tobias.Secondary;
            Assert.AreEqual(AbilitySlot.Attachment, air.Slot);
            Assert.NotNull(air.ModulePrefab.GetComponent<AirTotemAbility>());
            AbilityDefinition element = tobias.Shift;
            Assert.AreEqual(AbilitySlot.Mobility, element.Slot);
            ElementTotemAbility module = element.ModulePrefab.GetComponent<ElementTotemAbility>();
            Assert.NotNull(module);
            foreach (string icon in new[] { "fireIcon", "earthIcon", "waterIcon" })
                Assert.NotNull(new SerializedObject(module).FindProperty(icon).objectReferenceValue, icon);
            foreach (AbilityDefinition ability in new[] { air, element })
            {
                Assert.IsFalse(ability.MovesUser, ability.name + ": not a movement kit");
                Assert.IsFalse(ability.SoldInShop, ability.name);
                Assert.NotNull(ability.Icon, ability.name);
                Assert.IsNotEmpty(ability.Description, ability.name);
                Assert.IsTrue(look.TryGetLook(ability.Id, out AbilityLook row), ability.name);
                Assert.AreNotEqual(LookShape.NoLook, row.Shape, ability.name);
            }
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(tobias.LineFor(slot), slot.ToString());
            foreach (AudioClip clip in new[] { look.pickerOpenSound, look.totemPlaceSound, look.barrierPulseSound,
                                               look.barrierBreakSound, look.airTotemSound })
                Assert.NotNull(clip);
        }
    }
}
