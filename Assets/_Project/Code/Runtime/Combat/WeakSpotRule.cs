using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// The weak spot Charlie's missile opens on an enemy: a zone round them on the side it came from, fixed in the world. It moves with the enemy
    /// and never turns with them, so nothing here knows which way they face. A bearing is degrees round the floor: 0 = +Z, 90 = +X, the same
    /// number as a Unity Y rotation. Both bearings point from the enemy toward where the missile or the shot came from.
    /// </summary>
    public static class WeakSpotRule
    {
        // A shot exactly on the zone's edge counts; without this, rounding would decide it.
        private const float EdgeDegrees = 0.01f;

        public static float Bearing(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        /// <summary>The flat unit direction of a bearing.</summary>
        public static Vector3 Along(float bearing)
        {
            float radians = bearing * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        /// <summary>The side something flying this way arrives from.</summary>
        public static float SideFrom(Vector3 flightDirection) => Bearing(-flightDirection);

        public static bool Inside(float shotBearing, float side, float zoneDegrees) =>
            Mathf.Abs(Mathf.DeltaAngle(shotBearing, side)) <= zoneDegrees * 0.5f + EdgeDegrees;

        /// <summary>True when this hit does the extra damage: a gun's hit (never an ability, a burn or a blast that only splashes: those carry no
        /// direction) by whoever opened the spot or his team, flying in through the zone.</summary>
        public static bool Counts(bool open, bool weaponHit, Vector3 shotDirection, float side, float zoneDegrees,
                                  int openerActor, int openerTeam, int sourceActor, int sourceTeam)
        {
            if (!open || !weaponHit || shotDirection.x * shotDirection.x + shotDirection.z * shotDirection.z < 1e-6f)
                return false;
            return FriendlyFire.IsSelfOrTeammate(openerActor, sourceActor, openerTeam, sourceTeam)
                   && Inside(SideFrom(shotDirection), side, zoneDegrees);
        }

        public static float Boosted(float amount, float bonus) => amount * (1f + bonus);
    }
}
