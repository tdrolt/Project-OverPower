using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Charge Charlie's charged shot (card B6): which level a hold has reached, what that level deals, how far he hops on the
    /// release and whether the shot pierces. The hold arrives as the fire RPC's charge fraction, so every client reads the same level.</summary>
    public static class ChargeLevelRule
    {
        // The charge fraction crosses the wire as a float and is turned back into seconds; a hold that just reached a level must not
        // read as a hair short of it.
        private const float ReachTolerance = 1e-4f;

        // Below this much stick the player counts as standing still (a pad's drift, the end of a key release).
        private const float MovingInput = 0.1f;

        /// <summary>0 = a tap, 1 once Level 1 Seconds are held, 2 once Level 2 Seconds are. No levels when level 1 is at 0.</summary>
        public static int Level(float heldSeconds, float level1Seconds, float level2Seconds)
        {
            if (level1Seconds <= 0f || !(heldSeconds > 0f))
                return 0;
            if (level2Seconds > 0f && heldSeconds + ReachTolerance >= level2Seconds)
                return 2;
            return heldSeconds + ReachTolerance >= level1Seconds ? 1 : 0;
        }

        public static float HeldSeconds(float chargeFraction, float maxChargeSeconds) =>
            chargeFraction > 0f ? Mathf.Clamp01(chargeFraction) * Mathf.Max(0f, maxChargeSeconds) : 0f;

        public static float Damage(int level, float tapDamage, float level1Damage, float level2Damage) =>
            level >= 2 ? level2Damage : level == 1 ? level1Damage : tapDamage;

        /// <summary>The hop on the release: none for a tap, none standing still, none while a trap holds him (he cannot move).</summary>
        public static float HopMetres(int level, float level1Hop, float level2Hop, Vector3 moveInput, bool held)
        {
            if (held || level <= 0 || HopDirection(moveInput) == Vector3.zero)
                return 0f;
            return Mathf.Max(0f, level >= 2 ? level2Hop : level1Hop);
        }

        /// <summary>The way he is moving, flat and of length 1; zero when he is standing still.</summary>
        public static Vector3 HopDirection(Vector3 moveInput)
        {
            Vector3 flat = new Vector3(moveInput.x, 0f, moveInput.z);
            return flat.magnitude < MovingInput ? Vector3.zero : flat.normalized;
        }

        public static bool Pierces(int level, int piercesFromLevel) => piercesFromLevel > 0 && level >= piercesFromLevel;

        /// <summary>Where on the charge ring (0..1 of the full charge) a level is reached.</summary>
        public static float StepFraction(float levelSeconds, float maxChargeSeconds) =>
            maxChargeSeconds > 0f ? Mathf.Clamp01(levelSeconds / maxChargeSeconds) : 0f;
    }
}
