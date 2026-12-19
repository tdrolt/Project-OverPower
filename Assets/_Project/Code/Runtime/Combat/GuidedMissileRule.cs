using System;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Where a guided missile is and the bearing it flies (WeakSpotRule.Bearing: degrees round the floor, 0 = +Z, 90 = +X).</summary>
    public struct MissileState
    {
        public Vector3 Position;
        public float Heading;

        public MissileState(Vector3 position, float heading)
        {
            Position = position;
            Heading = heading;
        }
    }

    /// <summary>Why a missile's flight ended without sticking. The numbers cross the wire: never renumber.</summary>
    public enum MissileEnd { TimeUp = 0, Wall = 1, ShotDown = 2, Blocked = 3, Cancelled = 4 }

    /// <summary>What the missile does with one thing it touches.</summary>
    public enum MissileContact { PassesThrough, Wall, Blocked, Sticks }

    /// <summary>
    /// Charge Charlie's guided missile in flight. Every client moves it with the same Advance toward the last steer point it was told of, and
    /// the owner keeps a ghost of exactly that, so he sends a new steer only when what the others draw has drifted from the truth.
    /// </summary>
    public static class GuidedMissileRule
    {
        // Flown in steps this long at most, so a slow frame rate bends the same curve as a fast one.
        private const float StepSeconds = 1f / 60f;

        // This close to the cursor it flies straight on until it has passed, instead of circling on the spot.
        private const float StraightOnMetres = 0.75f;

        // Not design numbers: how far the others' picture may drift before a new steer goes out, how often at most and at least.
        public const float SteerMinSeconds = 0.05f;
        public const float SteerHeartbeatSeconds = 0.5f;
        public const float SteerDriftMetres = 0.15f;
        public const float SteerDriftDegrees = 6f;

        /// <summary>The missile `seconds` later: turning toward target at most turnDegreesPerSecond, flying at speed, its height kept. slowAt gives
        /// the speed multiplier at a point (Herbert's dome); it slows the turn as much, so the path keeps its shape.</summary>
        public static MissileState Advance(MissileState state, Vector3 target, float speed, float turnDegreesPerSecond, float seconds,
                                           Func<Vector3, float> slowAt)
        {
            while (seconds > 1e-6f)
            {
                float dt = Mathf.Min(seconds, StepSeconds);
                seconds -= dt;
                float slow = slowAt != null ? slowAt(state.Position) : 1f;
                Vector3 to = target - state.Position;
                to.y = 0f;
                if (to.sqrMagnitude > StraightOnMetres * StraightOnMetres)
                    state.Heading = Mathf.MoveTowardsAngle(state.Heading, WeakSpotRule.Bearing(to), turnDegreesPerSecond * slow * dt);
                state.Position += WeakSpotRule.Along(state.Heading) * (speed * slow * dt);
            }
            return state;
        }

        /// <summary>The owner sends a steer when his missile has drifted from what the others draw, or was hit, and at least every heartbeat.</summary>
        public static bool SteerDue(float secondsSinceSend, MissileState truth, MissileState shown, bool hullChanged)
        {
            if (secondsSinceSend < SteerMinSeconds)
                return false;
            return hullChanged
                   || secondsSinceSend >= SteerHeartbeatSeconds
                   || (truth.Position - shown.Position).sqrMagnitude > SteerDriftMetres * SteerDriftMetres
                   || Mathf.Abs(Mathf.DeltaAngle(truth.Heading, shown.Heading)) > SteerDriftDegrees;
        }

        /// <summary>It sticks to a living enemy, flies past its owner, his team and the dead, ends without a weak spot on an enemy with the respawn
        /// shield or Invulnerability up, and anything that is not a body (a wall, either side's Cover) stops it.</summary>
        public static MissileContact Contact(bool isBody, bool alive, int ownerActor, int ownerTeam, int targetActor, int targetTeam, bool shielded)
        {
            if (!isBody)
                return MissileContact.Wall;
            if (!alive || FriendlyFire.IsSelfOrTeammate(ownerActor, targetActor, ownerTeam, targetTeam))
                return MissileContact.PassesThrough;
            return shielded ? MissileContact.Blocked : MissileContact.Sticks;
        }

        /// <summary>A steer for the flight this client last saw end is late and must not bring the missile back; any other number is a missile
        /// in the air (a new host or a rejoiner counts his flights from one again, so a lower number is no reason).</summary>
        public static bool IgnoresSteer(int flight, int lastEnded) => flight == lastEnded;
    }
}
