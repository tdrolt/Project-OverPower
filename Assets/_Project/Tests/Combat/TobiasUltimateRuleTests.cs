using NUnit.Framework;
using Overpower.Combat;
using Overpower.Data;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Totem Tobias, part two (card B8): the ultimate needs a totem out and the full meter, the flame pillars' sweep and their
    /// touch limit, how long each ultimate holds the totem, the boulder's arc and bounce, and which shot paces itself.</summary>
    public class TobiasUltimateRuleTests
    {
        // ---- the ultimate's gate ------------------------------------------------------------------------

        [Test]
        public void TheUltimateNeedsAnElementTotemOutAndTheFullMeter()
        {
            Assert.IsTrue(TotemUltimateRule.CanCast(true, TotemElement.Fire));
            Assert.IsTrue(TotemUltimateRule.CanCast(true, TotemElement.Ice));
            Assert.IsFalse(TotemUltimateRule.CanCast(true, TotemElement.None), "no totem out: it cannot be cast");
            Assert.IsFalse(TotemUltimateRule.CanCast(false, TotemElement.Earth), "the meter is not full");
        }

        [Test]
        public void EachUltimateHoldsTheTotemForItsOwnLength()
        {
            Assert.AreEqual(5f, TotemUltimateRule.HoldSeconds(TotemElement.Fire, 5f, 1.25f, 3f));
            Assert.AreEqual(1.25f, TotemUltimateRule.HoldSeconds(TotemElement.Earth, 5f, 1.25f, 3f));
            Assert.AreEqual(3f, TotemUltimateRule.HoldSeconds(TotemElement.Ice, 5f, 1.25f, 3f));
            Assert.AreEqual(0f, TotemUltimateRule.HoldSeconds(TotemElement.None, 5f, 1.25f, 3f));
        }

        // ---- the flame pillars --------------------------------------------------------------------------

        [Test]
        public void ThePillarsStandEvenlyRoundTheTotemAndTurnWithTime()
        {
            Assert.AreEqual(0f, TotemUltimateRule.PillarDegrees(0, 4, 0f, 180f), 1e-4f);
            Assert.AreEqual(90f, TotemUltimateRule.PillarDegrees(1, 4, 0f, 180f), 1e-4f);
            Assert.AreEqual(270f, TotemUltimateRule.PillarDegrees(3, 4, 0f, 180f), 1e-4f);
            Assert.AreEqual(90f, TotemUltimateRule.PillarDegrees(0, 4, 0.5f, 180f), 1e-4f, "half a second at 180 a second");
            Assert.AreEqual(0f, TotemUltimateRule.PillarDegrees(3, 4, 0.5f, 180f), 1e-4f, "wraps past a full turn");
        }

        [Test]
        public void APillarTouchesABodyAlongItsLengthAndWithinItsWidthOnly()
        {
            Vector3 centre = new Vector3(10f, 0f, 10f);
            // Pillar at 0 degrees points along +Z.
            Assert.IsTrue(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(0f, 1f, 3f), 0f, 6f, 0.6f), "on it, height ignored");
            Assert.IsTrue(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(0.5f, 0f, 5.9f), 0f, 6f, 0.6f), "near its tip, inside its width");
            Assert.IsFalse(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(0.7f, 0f, 3f), 0f, 6f, 0.6f), "beside it");
            Assert.IsFalse(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(0f, 0f, 6.5f), 0f, 6f, 0.6f), "past its end");
            Assert.IsFalse(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(0f, 0f, -3f), 0f, 6f, 0.6f), "behind the totem");
            Assert.IsTrue(TotemUltimateRule.PillarTouches(centre, centre + new Vector3(3f, 0f, 0f), 90f, 6f, 0.6f), "the one at 90 points along +X");
        }

        [Test]
        public void AnEnemyIsTouchedAtMostTwiceASecond()
        {
            Assert.IsTrue(TotemUltimateRule.TouchReady(float.NegativeInfinity, 0f, 2f), "the first touch");
            Assert.IsFalse(TotemUltimateRule.TouchReady(10f, 10.3f, 2f));
            Assert.IsTrue(TotemUltimateRule.TouchReady(10f, 10.5f, 2f));
            Assert.IsTrue(TotemUltimateRule.TouchReady(10f, 10.01f, 0f), "0 = no limit");
        }

        // ---- the boulder --------------------------------------------------------------------------------

        [Test]
        public void TheBoulderArcsFromHisHandToTheGroundAndBouncesOnInTheSameDirection()
        {
            Assert.AreEqual(0f, BoulderRule.ArcHeight(0f, 10f, 3f), 1e-4f);
            Assert.AreEqual(3f, BoulderRule.ArcHeight(5f, 10f, 3f), 1e-4f, "the top is halfway");
            Assert.AreEqual(0f, BoulderRule.ArcHeight(10f, 10f, 3f), 1e-4f);
            Assert.AreEqual(0f, BoulderRule.ArcHeight(12f, 10f, 3f), 1e-4f, "never below its landing");
            Assert.AreEqual(0f, BoulderRule.ArcHeight(1f, 0f, 3f), 1e-4f, "a throw at his feet");

            Vector3 bounce = BoulderRule.BouncePoint(new Vector3(1f, 2f, 1f), new Vector3(0f, 0.5f, 2f), 3f);
            Assert.AreEqual(new Vector3(1f, 2f, 4f).ToString("F3"), bounce.ToString("F3"), "3 m on, along the flat heading, same height");
        }

        // ---- the pace -----------------------------------------------------------------------------------

        [Test]
        public void AnElementShotPacesAndHeatsByItsOwnNumbersTheHeldGunOtherwise()
        {
            var gun = ScriptableObject.CreateInstance<WeaponDefinition>();
            var fire = ScriptableObject.CreateInstance<WeaponDefinition>();
            var ice = ScriptableObject.CreateInstance<WeaponDefinition>();
            var stranger = ScriptableObject.CreateInstance<WeaponDefinition>();
            try
            {
                var so = new SerializedObject(gun);
                so.FindProperty("fireElementShot").objectReferenceValue = fire;
                so.FindProperty("iceElementShot").objectReferenceValue = ice;
                so.FindProperty("fullAutoForm").objectReferenceValue = stranger;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreSame(stranger, gun.PacedBy(stranger), "Bruno's Full Auto form paces by its own numbers");
                so.FindProperty("fullAutoForm").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreSame(fire, gun.PacedBy(fire));
                Assert.AreSame(ice, gun.PacedBy(ice));
                Assert.AreSame(gun, gun.PacedBy(gun));
                Assert.AreSame(gun, gun.PacedBy(stranger), "a form it does not own (Larry's through-walls Mark) paces as the held gun");
                Assert.AreSame(gun, gun.PacedBy(null));
            }
            finally
            {
                Object.DestroyImmediate(gun);
                Object.DestroyImmediate(fire);
                Object.DestroyImmediate(ice);
                Object.DestroyImmediate(stranger);
            }
        }
    }
}
