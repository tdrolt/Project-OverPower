using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The guided missile's flight, when its owner sends a steer, and what it does with what it touches (literal numbers, not the
    /// shipped ones).</summary>
    public class GuidedMissileRuleTests
    {
        private const float Speed = 8.5f, Turn = 150f;
        private static readonly MissileState Start = new MissileState(new Vector3(0f, 1.3f, 0f), 0f);

        private static MissileState Fly(MissileState s, Vector3 to, float seconds, int fps = 60, System.Func<Vector3, float> slow = null)
        {
            int frames = Mathf.RoundToInt(seconds * fps);
            for (int i = 0; i < frames; i++)
                s = GuidedMissileRule.Advance(s, to, Speed, Turn, 1f / fps, slow);
            return s;
        }

        [Test]
        public void ItFliesStraightAtItsSpeedAndKeepsItsHeight()
        {
            MissileState end = Fly(Start, new Vector3(0f, 0f, 1000f), 5f);
            Assert.AreEqual(42.5f, end.Position.z, 0.01f);
            Assert.AreEqual(1.3f, end.Position.y, 1e-4f);
            Assert.AreEqual(0f, end.Heading, 1e-3f);
        }

        [Test]
        public void ItTurnsNoFasterThanItsTurnSpeed()
        {
            MissileState end = Fly(Start, new Vector3(0f, 0f, -1000f), 0.5f);
            Assert.AreEqual(75f, Mathf.Abs(end.Heading), 0.5f);
        }

        [Test]
        public void ItTurnsTheShortWayAcrossTheBackOfTheCompass()
        {
            var s = new MissileState(Vector3.zero, 170f);
            MissileState end = Fly(s, WeakSpotRule.Along(-170f) * 1000f, 0.1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(end.Heading, -175f), 0.5f, "15 degrees on, through 180");
        }

        [Test]
        public void SlowAndFastFramesFlyTheSameCurve()
        {
            var to = new Vector3(20f, 0f, -5f);
            Vector3 fast = Fly(Start, to, 2f, 60).Position, slow = Fly(Start, to, 2f, 20).Position, web = Fly(Start, to, 2f, 144).Position;
            Assert.Less((fast - slow).magnitude, 0.1f);
            Assert.Less((fast - web).magnitude, 0.1f);
        }

        [Test]
        public void RightAtTheCursorItFliesOnInsteadOfTurningOnTheSpot()
        {
            MissileState end = GuidedMissileRule.Advance(Start, new Vector3(0.5f, 0f, 0f), Speed, Turn, 1f / 60f, null);
            Assert.AreEqual(0f, end.Heading, 1e-4f);
            Assert.Greater(end.Position.z, 0.1f);
        }

        [Test]
        public void ItCrawlsInsideADomeOnTheSameCurve()
        {
            var to = new Vector3(20f, 0f, -5f);
            MissileState full = Fly(Start, to, 1f), quarter = Fly(Start, to, 4f, 240, _ => 0.25f);
            Assert.Less((full.Position - quarter.Position).magnitude, 0.15f);
            Assert.AreEqual(8.5f * 0.25f, Fly(Start, Vector3.forward * 1000f, 1f, 60, _ => 0.25f).Position.z, 0.01f);
        }

        [Test]
        public void ASteerGoesOutWhenTheOthersPictureDriftsOrTheHullIsHitAndAtLeastEveryHeartbeat()
        {
            var near = new MissileState(Start.Position + Vector3.right * 0.1f, 4f);
            var off = new MissileState(Start.Position + Vector3.right * 0.2f, 0f);
            var turned = new MissileState(Start.Position, -8f);
            Assert.IsFalse(GuidedMissileRule.SteerDue(0.2f, Start, near, false, false), "close enough");
            Assert.IsTrue(GuidedMissileRule.SteerDue(0.06f, Start, off, false, false));
            Assert.IsTrue(GuidedMissileRule.SteerDue(0.06f, Start, turned, false, false));
            Assert.IsTrue(GuidedMissileRule.SteerDue(0.06f, Start, Start, true, false), "hit");
            Assert.IsFalse(GuidedMissileRule.SteerDue(0.04f, Start, off, true, false), "never more than twenty a second");
            Assert.IsTrue(GuidedMissileRule.SteerDue(0.5f, Start, Start, false, false), "heartbeat");
            Assert.IsTrue(GuidedMissileRule.SteerDue(0.01f, Start, Start, false, true), "it turns back");
        }

        /// <summary>Flies two seconds with the owner sending by SteerDue and a receiver who hears it `delay` later and catches up by that time.
        /// His copy is always offMetres to the side of where the owner said (clocks and rounding). Returns the furthest the two were apart.</summary>
        private static float WorstGap(System.Func<float, Vector3> cursor, float delay, float offMetres, out int sends)
        {
            const float dt = 1f / 60f;
            MissileState truth = Start, ghost = Start, shown = new MissileState(Start.Position + Vector3.right * offMetres, 0f);
            Vector3 ghostTo = cursor(0f), shownTo = ghostTo;
            float sentAt = 0f, worst = 0f;
            int sentSide = 0;
            sends = 0;
            var wire = new System.Collections.Generic.Queue<(float at, MissileState s, Vector3 to)>();
            for (float t = 0f; t < 2f; t += dt)
            {
                Vector3 to = cursor(t);
                truth = GuidedMissileRule.Advance(truth, to, Speed, Turn, dt, null);
                ghost = GuidedMissileRule.Advance(ghost, ghostTo, Speed, Turn, dt, null);
                shown = GuidedMissileRule.Advance(shown, shownTo, Speed, Turn, dt, null);
                int side = GuidedMissileRule.TurnBackSide(truth, to);
                if (GuidedMissileRule.SteerDue(t - sentAt, truth, ghost, false, side != 0 && side != sentSide))
                {
                    ghost = truth; ghostTo = to; sentAt = t; sentSide = side; sends++;
                    wire.Enqueue((t, truth, to));
                }
                while (wire.Count > 0 && wire.Peek().at + delay <= t)
                {
                    var m = wire.Dequeue();
                    shownTo = m.to;
                    m.s.Position += Vector3.right * offMetres;
                    shown = GuidedMissileRule.Advance(m.s, m.to, Speed, Turn, t - m.at, null);
                    shown.Position += Vector3.right * offMetres;
                }
                worst = Mathf.Max(worst, (truth.Position - shown.Position).magnitude);
            }
            return worst;
        }

        [Test]
        public void AReceiverAnEighthOfASecondBehindStaysWithinHalfAMetre()
        {
            float worst = WorstGap(t => t < 0.5f ? Vector3.forward * 1000f : new Vector3(1000f, 0f, 0f), 0.16f, 0f, out int sends);
            Assert.Greater(sends, 0);
            Assert.Less(sends, 12, "not a stream");
            Assert.Less(worst, 0.5f);
        }

        [Test]
        public void AReceiverTurnsBackTheSameWayAfterFlyingStraightOverTheCursor([Values(5f, 5.4f, 6.1f, 6.7f, 7.3f, 8f)] float cursorMetres,
                                                                                  [Values(0.01f, 0.001f)] float offMetres,
                                                                                  [Values(0.06f, 0.1f)] float delay)
        {
            // The owner passes a hair left of the cursor, the receiver's copy a hair right of it.
            float worst = WorstGap(_ => new Vector3(offMetres * 0.5f, 0f, cursorMetres), delay, offMetres, out int sends);
            Assert.Less(worst, 0.5f);
            Assert.Less(sends, 20, "not a stream");
        }

        [Test]
        public void OnlyACursorBehindItHasATurnBackSide()
        {
            Assert.AreEqual(0, GuidedMissileRule.TurnBackSide(Start, new Vector3(5f, 0f, 5f)));
            Assert.AreEqual(0, GuidedMissileRule.TurnBackSide(Start, new Vector3(5f, 0f, -1f)), "circling a cursor beside it");
            Assert.AreEqual(0, GuidedMissileRule.TurnBackSide(Start, new Vector3(0.1f, 0f, -0.5f)), "just passed: it flies straight on");
            Assert.AreEqual(0, GuidedMissileRule.TurnBackSide(Start, new Vector3(0.001f, 0f, -5f)), "dead behind: it has not begun to turn");
            Assert.AreEqual(1, GuidedMissileRule.TurnBackSide(Start, new Vector3(0.1f, 0f, -5f)));
            Assert.AreEqual(-1, GuidedMissileRule.TurnBackSide(Start, new Vector3(-0.1f, 0f, -5f)));
        }

        [Test]
        public void WhatItTouchesDecidesHowItEnds()
        {
            Assert.AreEqual(MissileContact.Wall, GuidedMissileRule.Contact(false, true, 1, 0, -1, -1, false));
            Assert.AreEqual(MissileContact.Sticks, GuidedMissileRule.Contact(true, true, 1, 0, 5, 1, false));
            Assert.AreEqual(MissileContact.Blocked, GuidedMissileRule.Contact(true, true, 1, 0, 5, 1, true));
            Assert.AreEqual(MissileContact.PassesThrough, GuidedMissileRule.Contact(true, true, 1, 0, 1, 0, false), "himself");
            Assert.AreEqual(MissileContact.PassesThrough, GuidedMissileRule.Contact(true, true, 1, 0, 2, 0, true), "an ally");
            Assert.AreEqual(MissileContact.PassesThrough, GuidedMissileRule.Contact(true, false, 1, 0, 5, 1, false), "a corpse");
            Assert.AreEqual(MissileContact.Sticks, GuidedMissileRule.Contact(true, true, 1, 0, -1, 99, false), "a practice dummy");
        }

        [Test]
        public void ALateSteerNeverBringsBackAnEndedFlightButANewHostsFirstFlightIsSeen()
        {
            Assert.IsTrue(GuidedMissileRule.IgnoresSteer(7, 7));
            Assert.IsFalse(GuidedMissileRule.IgnoresSteer(8, 7));
            Assert.IsFalse(GuidedMissileRule.IgnoresSteer(1, 7));
        }
    }
}
