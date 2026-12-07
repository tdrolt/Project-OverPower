using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Firebob's flame wall (card B4): where it lands, which way it runs and when a body crosses it. Flat on the floor.</summary>
    public static class FlameWallRule
    {
        /// <summary>The cursor's point, pulled back toward him to at most <paramref name="maxRange"/> on the floor.</summary>
        public static Vector3 Centre(Vector3 origin, Vector3 target, float maxRange)
        {
            Vector3 flat = target - origin;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance <= maxRange || distance <= 0.0001f)
                return target;
            Vector3 clamped = origin + flat / distance * maxRange;
            clamped.y = target.y;
            return clamped;
        }

        /// <summary>The wall's length runs across his aim: the flat perpendicular of it.</summary>
        public static Vector3 Along(Vector3 aim)
        {
            var across = new Vector3(aim.z, 0f, -aim.x);
            return across.sqrMagnitude > 0.0001f ? across.normalized : Vector3.right;
        }

        public static bool Inside(Vector3 centre, Vector3 along, float length, float thickness, Vector3 point)
        {
            Vector3 offset = point - centre;
            offset.y = 0f;
            Vector3 flatAlong = new Vector3(along.x, 0f, along.z).normalized;
            float lengthwise = Vector3.Dot(offset, flatAlong);
            float sideways = (offset - flatAlong * lengthwise).magnitude;
            return Mathf.Abs(lengthwise) <= length * 0.5f && sideways <= thickness * 0.5f;
        }

        /// <summary>One crossing is one step in: standing in the fire does not count again.</summary>
        public static bool Entered(bool wasInside, bool isInside) => isInside && !wasInside;
    }
}
