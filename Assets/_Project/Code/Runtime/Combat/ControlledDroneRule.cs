using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Why the pilot's control of the controlled drone ends (None: it goes on).</summary>
    public enum DroneEnd { None, PressedAgain, TimeUp, Stunned, Died }

    /// <summary>
    /// The controlled drone (an ability in no kit today): its pilot flies it with his movement keys for Control Seconds, never more than
    /// Max Range from where he stands; one tag dart a flight; who shares what it sees; who sees the tag mark. Every client moves the drone with the same
    /// PositionAt from the last steer it was told of, so every screen draws it in the same place.
    /// </summary>
    public static class ControlledDroneRule
    {
        /// <summary>The point pulled back (on the floor plan) to at most Max Range from the leash centre; its height kept.</summary>
        public static Vector3 Leashed(Vector3 leashCentre, Vector3 point, float maxRange)
        {
            Vector2 out2 = Vector2.ClampMagnitude(new Vector2(point.x - leashCentre.x, point.z - leashCentre.z), Mathf.Max(0f, maxRange));
            return new Vector3(leashCentre.x + out2.x, point.y, leashCentre.z + out2.y);
        }

        /// <summary>Where the drone is a while after a steer: from there along the steer (world, length at most 1) at Speed, stopping at
        /// the leash.</summary>
        public static Vector3 PositionAt(Vector3 from, Vector3 steer, float speed, float seconds, Vector3 leashCentre, float maxRange)
        {
            Vector3 flat = Vector3.ClampMagnitude(new Vector3(steer.x, 0f, steer.z), 1f);
            return Leashed(leashCentre, from + flat * (Mathf.Max(0f, speed) * Mathf.Max(0f, seconds)), maxRange);
        }

        /// <summary>The owner's frame while he flies it: a second press, the time running out, a stun or his death ends it.</summary>
        public static DroneEnd Step(bool pressedAgain, float controlledSeconds, float controlSeconds, bool stunned, bool alive)
        {
            if (!alive)
                return DroneEnd.Died;
            if (stunned)
                return DroneEnd.Stunned;
            if (pressedAgain)
                return DroneEnd.PressedAgain;
            return controlledSeconds >= controlSeconds ? DroneEnd.TimeUp : DroneEnd.None;
        }

        /// <summary>The keys' steer, or none when it would take the drone out of the arena: it stops at the edge until steered back in.</summary>
        public static Vector3 SteerKept(Vector3 wanted, bool stepAheadInsideArena) => stepAheadInsideArena ? wanted : Vector3.zero;

        /// <summary>One dart a flight, only while he flies it.</summary>
        public static bool MayFireDart(bool controlling, bool dartUsed) => controlling && !dartUsed;

        /// <summary>The owner sends a new steer only when the keys changed and not more often than every Min Interval seconds.</summary>
        public static bool SendsSteer(Vector3 lastSent, Vector3 now, float secondsSinceSend, float minInterval) =>
            secondsSinceSend >= minInterval && (now - lastSent).sqrMagnitude > 1e-4f;

        /// <summary>The dart tags a living enemy player; it flies past the pilot and his team; anything else stops it.</summary>
        public static DartContact Contact(bool isPlayer, int casterActor, int casterTeam, int targetActor, int targetTeam, bool alive)
        {
            if (!isPlayer)
                return DartContact.Stops;
            if (!alive || FriendlyFire.IsSelfOrTeammate(casterActor, targetActor, casterTeam, targetTeam))
                return DartContact.PassesThrough;
            return DartContact.Tags;
        }

        /// <summary>The tag mark shows on the tagged player's own screen and on the screens of the pilot's team.</summary>
        public static bool ShowsTagMark(bool localIsTagged, bool localFriendlyToCaster) => localIsTagged || localFriendlyToCaster;

        public static bool SharesSight(int viewerFriendlyTeam, int droneTeam) => viewerFriendlyTeam >= 0 && viewerFriendlyTeam == droneTeam;
    }

    /// <summary>What the tag dart does with one thing it touches.</summary>
    public enum DartContact { Tags, PassesThrough, Stops }
}
