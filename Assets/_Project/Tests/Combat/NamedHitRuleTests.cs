using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Larry's beam hits who it struck on his screen, as long as that player is still near the beam on his own.</summary>
    public class NamedHitRuleTests
    {
        private static readonly Vector3 Gun = new Vector3(2f, 1f, 3f);

        [TestCase(0f, true)]
        [TestCase(1.4f, true)]  // a walker a quarter second on
        [TestCase(2.6f, true)]  // Herbert sprinting, 0.35 s on
        [TestCase(3.4f, true)]
        [TestCase(3.6f, false)] // a blink aside, a portal, a respawn
        public void ANamedPlayerIsHitWhileHeIsNearTheBeam(float aside, bool hit)
        {
            Vector3 body = Gun + Vector3.forward * 12f;
            Assert.AreEqual(hit, NamedHitRule.Near(Gun, Vector3.forward, 40f, body + Vector3.right * aside));
            Assert.AreEqual(hit, NamedHitRule.Near(Gun, Vector3.forward, 40f, body + Vector3.left * aside));
        }

        [Test]
        public void TheBeamsEndsCountTooAndHeightDoesNot()
        {
            Assert.IsTrue(NamedHitRule.Near(Gun, Vector3.forward, 10f, Gun + Vector3.forward * 13f), "walked just out of range since");
            Assert.IsFalse(NamedHitRule.Near(Gun, Vector3.forward, 10f, Gun + Vector3.forward * 14f));
            Assert.IsFalse(NamedHitRule.Near(Gun, Vector3.forward, 40f, Gun + Vector3.back * 4f));
            Assert.IsTrue(NamedHitRule.Near(Gun, Vector3.forward, 40f, Gun + new Vector3(0f, 9f, 5f)));
            Assert.IsFalse(NamedHitRule.Near(Gun, Vector3.zero, 40f, Gun));
        }

        [Test]
        public void TheVictimSeesTheBeamPassThroughHim()
        {
            Vector3 body = Gun + new Vector3(1.4f, 0f, 12f);
            Vector3 shown = NamedHitRule.Through(Gun, Vector3.forward, body);
            Assert.AreEqual(0f, Vector3.Cross(shown, (body - Gun).normalized).magnitude, 1e-4f);
            Assert.AreEqual(Vector3.forward, NamedHitRule.Through(Gun, Vector3.forward, Gun + Vector3.back), "behind the gun: the real beam");
            Assert.AreEqual(Vector3.forward, NamedHitRule.Through(Gun, Vector3.forward, Gun + new Vector3(3f, 0f, 1f)), "would swing it across the screen");
            Assert.AreEqual(Vector3.forward, NamedHitRule.Through(Gun, Vector3.forward, Gun + Vector3.right * 0.2f), "on top of the gun: the real beam");
        }
    }
}
