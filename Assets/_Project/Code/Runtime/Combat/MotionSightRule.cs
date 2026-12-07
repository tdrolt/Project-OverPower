using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Lazer Larry's Motion Sight (card B3): an enemy near him is outlined while it moves, and the outline fades out a moment after
    /// it stops. Every client measures movement from the positions it sees, so nothing is sent beyond the cast.
    /// </summary>
    public static class MotionSightRule
    {
        /// <summary>Moving: covered at least this speed (metres a second) over the last frame.</summary>
        public static bool IsMoving(float metresThisFrame, float deltaTime, float movingSpeed) => deltaTime > 0f && metresThisFrame >= movingSpeed * deltaTime;

        /// <summary>Within the radius of the caster, measured on the floor.</summary>
        public static bool InRange(Vector3 caster, Vector3 body, float radius)
        {
            float dx = body.x - caster.x, dz = body.z - caster.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>1 while moving (0 seconds since it last moved), then fading to 0 over the fade time; 0 for a body never seen moving
        /// (a negative value).</summary>
        public static float OutlineAlpha(float secondsSinceMoved, float fadeSeconds)
        {
            if (secondsSinceMoved < 0f)
                return 0f;
            if (secondsSinceMoved <= 0f)
                return 1f;
            return fadeSeconds <= 0f ? 0f : Mathf.Clamp01(1f - secondsSinceMoved / fadeSeconds);
        }
    }
}
