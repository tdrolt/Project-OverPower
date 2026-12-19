using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// A beam whose shooter names the players it struck on his screen: whether a named player is still near enough to it on this client.
    /// The shooter's picture is about a quarter second old at a normal ping, so a walking or sprinting player is a metre or two off the beam by now;
    /// one who blinked well aside, went through a portal or respawned is further and is not hit.
    /// </summary>
    public static class NamedHitRule
    {
        /// <summary>Metres from the beam to the middle of the body. Herbert sprints at 7.5 m/s: 0.45 s of that.</summary>
        public const float MaxMetres = 3.5f;

        private const float MaxTurnDegrees = 30f;

        public static bool Near(Vector3 origin, Vector3 direction, float range, Vector3 body)
        {
            direction.y = 0f;
            Vector3 to = body - origin;
            to.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
                return false;
            direction.Normalize();
            Vector3 closest = direction * Mathf.Clamp(Vector3.Dot(to, direction), 0f, Mathf.Max(0f, range));
            return (to - closest).sqrMagnitude <= MaxMetres * MaxMetres;
        }

        /// <summary>The flat direction from the muzzle through the body; the beam's own when that would turn it far (he stands at the
        /// gun or behind it).</summary>
        public static Vector3 Through(Vector3 origin, Vector3 direction, Vector3 body)
        {
            Vector3 to = body - origin;
            to.y = 0f;
            return to.sqrMagnitude < 0.25f || Vector3.Angle(to, direction) > MaxTurnDegrees ? direction : to.normalized;
        }
    }
}
