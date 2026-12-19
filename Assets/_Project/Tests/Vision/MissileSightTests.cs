using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Vision;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>A guided missile is one more pair of eyes for its own team only, smaller than a player's, and never a body a blast can reach.</summary>
    public class MissileSightTests
    {
        private static readonly SightShape Player = new SightShape(90f, 20f, 5f);
        private Transform missile;

        [SetUp]
        public void SetUp()
        {
            MissileSight.Clear();
            missile = new GameObject("missile").transform;
        }

        [TearDown]
        public void TearDown()
        {
            MissileSight.Clear();
            if (missile != null)
                Object.DestroyImmediate(missile.gameObject);
        }

        private static List<Eye> EyesOf(int team)
        {
            var eyes = new List<Eye>();
            MissileSight.AppendEyes(team, Player, eyes);
            return eyes;
        }

        [Test]
        public void ItSeesForItsOwnTeamAtAShareOfAPlayersSightTheWayItFlies()
        {
            missile.SetPositionAndRotation(new Vector3(10f, 1.3f, 5f), Quaternion.Euler(0f, 90f, 0f));
            MissileSight.Track(missile, 2, 0.4f);
            Assert.IsEmpty(EyesOf(1));
            Assert.IsEmpty(EyesOf(-1));
            Eye eye = EyesOf(2)[0];
            Assert.AreEqual(new Vector2(10f, 5f), eye.Position);
            Assert.AreEqual(0f, (eye.Facing - Vector2.right).magnitude, 1e-4f);
            Assert.AreEqual(90f, eye.Shape.ConeAngleDegrees);
            Assert.AreEqual(8f, eye.Shape.ConeLength, 1e-4f);
            Assert.AreEqual(2f, eye.Shape.CircleRadius, 1e-4f);
            Assert.AreEqual(1.3f, eye.EyeY, 1e-4f, "its own height, so walls hide what is behind them");
        }

        [Test]
        public void ItMovesAndTurnsWithTheMissileAndGoesWithIt()
        {
            MissileSight.Track(missile, 0, 0.4f);
            missile.SetPositionAndRotation(new Vector3(-4f, 1f, 2f), Quaternion.Euler(0f, 180f, 0f));
            Eye eye = EyesOf(0)[0];
            Assert.AreEqual(new Vector2(-4f, 2f), eye.Position);
            Assert.AreEqual(0f, (eye.Facing - Vector2.down).magnitude, 1e-4f);
            MissileSight.Stop(missile);
            Assert.IsEmpty(EyesOf(0));
            MissileSight.Track(missile, 0, 0.4f);
            Object.DestroyImmediate(missile.gameObject);
            Assert.IsEmpty(EyesOf(0), "a destroyed missile drops out on its own");
        }

        [Test]
        public void OnlyPlayersCountAsBodiesABlastCanReach()
        {
            var eyes = new List<Eye> { new Eye(new Vector2(1f, 2f), Vector2.up, Player, 1.5f), new Eye(new Vector2(50f, 60f), Vector2.up, Player, 1.3f) };
            var feet = new List<Vector3>();
            TeamSight.FillFeet(eyes, 1, 1f, feet);
            Assert.AreEqual(1, feet.Count, "a blast behind a wall near the missile stays hidden");
            Assert.AreEqual(new Vector3(1f, 0.5f, 2f), feet[0]);
        }
    }
}
