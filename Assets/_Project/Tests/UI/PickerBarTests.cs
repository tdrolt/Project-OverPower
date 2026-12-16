using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The picker bar (Tommy's elements, Bruno's Cover): four cells left to right LMB, Space, Shift, RMB, at a fixed place on screen a
    /// share of the way from the ultimate circle to the screen centre.</summary>
    public class PickerBarTests
    {
        [Test]
        public void TheCellsRunLeftClickSpaceShiftRightClick()
        {
            CollectionAssert.AreEqual(new[] { PickerKey.Shoot, PickerKey.Space, PickerKey.Shift, PickerKey.RightClick }, PickerBarRules.Order);
        }

        [Test]
        public void TheBarSitsBetweenTheUltimateCircleAndTheScreenCentre()
        {
            Assert.AreEqual(new Vector2(0f, -200f), PickerBarRules.Position(new Vector2(0f, -400f), Vector2.zero, 0.5f, Vector2.zero), "halfway");
            Assert.AreEqual(new Vector2(10f, -190f), PickerBarRules.Position(new Vector2(0f, -400f), Vector2.zero, 0.5f, new Vector2(10f, 10f)), "plus the offset");
            Assert.AreEqual(Vector2.zero, PickerBarRules.Position(new Vector2(0f, -400f), Vector2.zero, 1f, Vector2.zero), "all the way");
        }
    }
}
