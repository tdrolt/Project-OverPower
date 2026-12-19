using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Dominion;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The game asks the guided missile's and the weak spot's rules where it matters, every gun says which way its shot flew, and the assets
    /// hold together (structure, never tuning numbers).</summary>
    public class GuidedMissileWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        [Test]
        public void TheOwnerDecidesAndEveryoneFliesTheSameRule()
        {
            System.Type missile = typeof(GuidedMissileAbility);
            foreach (string flies in new[] { "Drive", "Follow", "CaughtUp" })
                Assert.IsTrue(IlWiring.Uses(missile, flies, Of(typeof(GuidedMissileRule), nameof(GuidedMissileRule.Advance))), flies);
            Assert.IsTrue(IlWiring.ResultDecidesABranch(missile, "Drive", Of(typeof(GuidedMissileRule), nameof(GuidedMissileRule.SteerDue))));
            Assert.IsTrue(IlWiring.Uses(missile, "Drive", Of(typeof(GuidedMissileRule), nameof(GuidedMissileRule.TurnBackSide))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(missile, "Drive", Of(missile, "Sweep")));
            Assert.IsTrue(IlWiring.Uses(missile, "Sweep", Of(typeof(GuidedMissileRule), nameof(GuidedMissileRule.Contact))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(missile, nameof(GuidedMissileAbility.ExecuteCast), Of(typeof(GuidedMissileRule), nameof(GuidedMissileRule.IgnoresSteer))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(missile, "Update", Getter(missile, nameof(GuidedMissileAbility.Driving))), "not IsMine: a new host drives no old missile");
            Assert.IsTrue(IlWiring.Uses(missile, "IsShielded", Of(typeof(RespawnShield), nameof(RespawnShield.IsUpFor))));
            Assert.IsTrue(IlWiring.Uses(missile, "IsShielded", Getter(typeof(PlayerHealth), nameof(PlayerHealth.ShowsImmuneLook))));
            Assert.IsTrue(IlWiring.Uses(missile, "StickTo", Of(typeof(RespawnShield), nameof(RespawnShield.NoteMyEffectOnCopy))));
            Assert.IsTrue(IlWiring.Uses(missile, nameof(GuidedMissileAbility.Interrupt), Of(missile, "EndFlight")), "a round start tells the others");
            Assert.IsTrue(IlWiring.Uses(missile, "EndFlight", Of(typeof(AbilityModule), "SendPhase")));
            Assert.IsTrue(IlWiring.Uses(missile, "OpenWeakSpot", Of(typeof(WeakSpot), nameof(WeakSpot.Open))));
            Assert.IsTrue(IlWiring.Uses(typeof(GuidedMissileBody), nameof(GuidedMissileBody.ApplyDamage), Of(missile, "TakeHullHit")));
        }

        [Test]
        public void EveryHitAsksTheWeakSpotAndTheVictimsClientRaisesTheDamage()
        {
            foreach (System.Type victim in new[] { typeof(PlayerHealth), typeof(Overpower.TestRange.DummyTarget) })
            {
                Assert.IsTrue(IlWiring.ResultDecidesABranch(victim, "ApplyDamage", Of(typeof(WeakSpot), nameof(WeakSpot.Takes))), victim.Name);
                Assert.IsTrue(IlWiring.Uses(victim, "ApplyDamage", Of(typeof(WeakSpot), nameof(WeakSpot.Boosted))), victim.Name);
                Assert.IsTrue(IlWiring.Uses(victim, "ApplyDamage", Of(typeof(WeakSpot), nameof(WeakSpot.ShowBonusHit))), victim.Name);
            }
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ResetForRespawn), Of(typeof(WeakSpot), nameof(WeakSpot.Close))));
            Assert.IsTrue(IlWiring.HandsOver(typeof(WeakSpot), "Awake", Of(typeof(WeakSpot), "HandleAliveChanged")), "his death closes it on every client");
            Assert.IsTrue(IlWiring.Uses(typeof(WeakSpot), "OnDestroy", Of(typeof(WeakSpot), nameof(WeakSpot.Close))), "he left: the zone goes too");
            Assert.IsTrue(IlWiring.HandsOver(typeof(DamageNumberView), "OnEnable", Of(typeof(DamageNumberView), "HandleWeakSpotSeen")));
        }

        [Test]
        public void GunsReachTheMissileAndABlastKnowsWhoItStruck()
        {
            MethodInfo guns = Of(typeof(HitMasks), nameof(HitMasks.WithGunTargets));
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), "BuildMask", guns));
            Assert.IsTrue(IlWiring.Uses(typeof(Hitscan), "BuildMask", guns));
            Assert.IsTrue(IlWiring.Uses(typeof(ExplodeOnImpact), "Detonate", Getter(typeof(ArenaLayers), nameof(ArenaLayers.Missile))));
            Assert.IsTrue(IlWiring.Uses(typeof(ExplodeOnImpact), nameof(ExplodeOnImpact.OnHit), Getter(typeof(ProjectileMotor), nameof(ProjectileMotor.Direction))));
            Assert.IsTrue(IlWiring.Uses(typeof(Hitscan), "CollectContacts", Of(typeof(Hitscan), "StopsBeam")));
        }

        [Test]
        public void ItsTeamAndItsBotsSeeThroughIt()
        {
            MethodInfo eyes = Of(typeof(MissileSight), nameof(MissileSight.AppendEyes));
            Assert.IsTrue(IlWiring.Uses(typeof(TeamSight), "Refresh", eyes));
            Assert.IsTrue(IlWiring.Uses(typeof(TeamSightQuery), "EyesOf", eyes));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(MissileSight), nameof(MissileSight.AppendEyes), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.SharesSight))));
        }

        [Test]
        public void ItsAssetsHoldTogether()
        {
            var own = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/_Project/Design/Abilities/51 Guided Missile A.asset");
            Assert.AreEqual(51, own.Id);
            Assert.AreEqual(AbilitySlot.Attachment, own.Slot);
            Assert.IsFalse(own.SoldInShop);
            Assert.IsFalse(own.MovesUser);
            Assert.NotNull(own.Icon);
            var missile = own.ModulePrefab.GetComponent<GuidedMissileAbility>();
            Assert.Greater(missile.ConfiguredCooldownSeconds, missile.FlightSeconds);
            Assert.AreEqual(1, missile.ConfiguredCharges);
            Assert.IsNotEmpty(missile.ShopStatsText());
            var catalogue = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            Assert.AreSame(own, catalogue.Resolve(51));

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(look.TryGetLook(51, out AbilityLook row));
            Assert.AreEqual(LookShape.GuidedMissile, row.Shape);
            Assert.AreEqual(LookFamily.Team, row.Family);
            foreach (Object needed in new Object[] { look.missileHull, look.missileTeamParts, look.missileLaunchSound, look.missileFlightSound,
                         look.missileStickSound, look.missileShotDownSound, look.missileEndSound, look.weakSpotHitSound })
                Assert.IsTrue(needed != null);
        }
    }
}
