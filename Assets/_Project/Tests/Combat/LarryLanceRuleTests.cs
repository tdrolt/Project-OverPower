using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Lazer Larry's Lazer Lance: a cast time a stun or death cancels, then one straight beam from where he cast along the direction
    /// he cast in, through walls, hitting every enemy it touches. Literal values.</summary>
    public class LarryLanceRuleTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void TheCastWaitsItsTimeThenFires()
        {
            Assert.AreEqual(LanceStep.Casting, LazerLanceRule.Step(0f, 1.5f, CastBlock.None));
            Assert.AreEqual(LanceStep.Casting, LazerLanceRule.Step(1.49f, 1.5f, CastBlock.None));
            Assert.AreEqual(LanceStep.Fire, LazerLanceRule.Step(1.5f, 1.5f, CastBlock.None));
            Assert.AreEqual(LanceStep.Fire, LazerLanceRule.Step(0f, 0f, CastBlock.None), "no cast time fires at once");
        }

        [Test]
        public void AStunOrDeathCancelsTheCastAndASilenceOrAHoldDoesNot()
        {
            Assert.AreEqual(LanceStep.Cancel, LazerLanceRule.Step(0.7f, 1.5f, CastBlock.Stunned));
            Assert.AreEqual(LanceStep.Cancel, LazerLanceRule.Step(1.5f, 1.5f, CastBlock.Dead), "a death on the last frame still cancels");
            Assert.AreEqual(LanceStep.Casting, LazerLanceRule.Step(0.7f, 1.5f, CastBlock.Silenced));
            Assert.AreEqual(LanceStep.Casting, LazerLanceRule.Step(0.7f, 1.5f, CastBlock.Held), "he stands still anyway");

            Assert.IsTrue(LazerLanceRule.InterruptCancels(InterruptReason.Stunned));
            Assert.IsTrue(LazerLanceRule.InterruptCancels(InterruptReason.Died));
            Assert.IsTrue(LazerLanceRule.InterruptCancels(InterruptReason.Unequipped));
            Assert.IsFalse(LazerLanceRule.InterruptCancels(InterruptReason.Silenced));
            Assert.IsFalse(LazerLanceRule.InterruptCancels(InterruptReason.Grounded));
        }

        [Test]
        public void HeIsLockedOnlyWhileCasting()
        {
            Assert.IsTrue(LazerLanceRule.LocksCaster(true));
            Assert.IsFalse(LazerLanceRule.LocksCaster(false));
            Assert.IsTrue(LazerLanceRule.IsReady(true, false));
            Assert.IsFalse(LazerLanceRule.IsReady(true, true), "not a second cast during the first");
            Assert.IsFalse(LazerLanceRule.IsReady(false, false), "a full meter only");
        }

        [Test]
        public void TheDirectionIsFlatAndNeverZero()
        {
            Vector3 d = LazerLanceRule.FlatDirection(new Vector3(3f, 2f, 4f));
            Assert.AreEqual(0f, d.y, Eps);
            Assert.AreEqual(0.6f, d.x, Eps);
            Assert.AreEqual(0.8f, d.z, Eps);
            Assert.AreEqual(Vector3.forward, LazerLanceRule.FlatDirection(Vector3.up), "straight up falls back to forward");
        }

        [Test]
        public void TheHitBoxRunsTheWholeLengthFromTheCastPointAndIsTheBeamsWidth()
        {
            LazerLanceRule.HitBox(new Vector3(1f, 1.2f, 2f), new Vector3(1f, 0f, 0f), 40f, 2f, out Vector3 centre, out Vector3 half, out Quaternion rotation);
            Assert.AreEqual(21f, centre.x, Eps, "halfway along 40 m");
            Assert.AreEqual(2f, centre.z, Eps);
            Assert.AreEqual(1f, half.x, Eps, "2 m wide");
            Assert.AreEqual(20f, half.z, Eps, "40 m long");
            Assert.Greater(half.y, 1.2f, "tall enough to reach a body's feet and head from the gun's height");
            Vector3 along = rotation * Vector3.forward;
            Assert.AreEqual(1f, along.x, Eps, "the long side points along the beam");

            Vector3 end = centre + rotation * new Vector3(0f, 0f, half.z);
            Assert.AreEqual(41f, end.x, Eps, "ends 40 m from where he cast");
        }

        [Test]
        public void EveryEnemyOnTheLineIsHitAndNoTeammateHimselfStructureOrCorpse()
        {
            Assert.IsTrue(LazerLanceRule.IsTarget(5, 1, 7, 2, true, false), "an enemy");
            Assert.IsFalse(LazerLanceRule.IsTarget(5, 1, 6, 1, true, false), "a teammate");
            Assert.IsFalse(LazerLanceRule.IsTarget(5, 1, 5, 1, true, false), "himself");
            Assert.IsFalse(LazerLanceRule.IsTarget(5, 1, 7, 2, false, false), "a corpse");
            Assert.IsFalse(LazerLanceRule.IsTarget(5, 1, 7, 2, true, true), "cover or a tower: the beam passes");
        }

        [Test]
        public void TheWarningFillsOverTheCastAndHidesIfTheFireNeverComes()
        {
            Assert.AreEqual(0f, LazerLanceRule.FillFraction(0f, 1.5f), Eps);
            Assert.AreEqual(0.5f, LazerLanceRule.FillFraction(0.75f, 1.5f), Eps);
            Assert.AreEqual(1f, LazerLanceRule.FillFraction(3f, 1.5f), Eps);
            Assert.AreEqual(1f, LazerLanceRule.FillFraction(0f, 0f), Eps);
            Assert.IsTrue(LazerLanceRule.WarningShown(2.4f, 1.5f), "a late fire message still finds the line");
            Assert.IsFalse(LazerLanceRule.WarningShown(2.6f, 1.5f), "a caster who left the room leaves no line behind");
        }

        [Test]
        public void TheBeamFlashesFullWidthThenNarrowsToNothing()
        {
            Assert.AreEqual(2f, LazerLanceRule.BeamWidth(0f, 0.5f, 2f), Eps);
            Assert.Less(LazerLanceRule.BeamWidth(0.4f, 0.5f, 2f), 1f);
            Assert.Greater(LazerLanceRule.BeamWidth(0.4f, 0.5f, 2f), 0f);
            Assert.AreEqual(0f, LazerLanceRule.BeamWidth(0.5f, 0.5f, 2f), Eps);
            Assert.AreEqual(0f, LazerLanceRule.BeamWidth(0.1f, 0f, 2f), Eps);
        }
    }
}
