using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Lazer Larry's "stand still and the laser goes through walls" (card B3). Only where the body is counts: turning and shooting
    /// leave it alone, any step (or a push or pull) moves the body further than the step tolerance from where it stood and starts
    /// the count again. Every client runs its own timer from the position it sees, so the ring at his feet needs no message; the
    /// shooter's own timer decides the shot.
    /// </summary>
    public static class StandStillRule
    {
        /// <summary>True once the body is further than the tolerance (metres, on the floor) from where it started standing.</summary>
        public static bool Moved(Vector2 standingAt, Vector2 now, float tolerance) => (now - standingAt).sqrMagnitude > tolerance * tolerance;

        /// <summary>0..1: how full the ring is after standing this long. A stand time of 0 is always full.</summary>
        public static float Fraction(float stoodSeconds, float standSeconds) => standSeconds <= 0f ? 1f : Mathf.Clamp01(stoodSeconds / standSeconds);

        /// <summary>The shot goes through walls only when the weapon has a through-walls form and the ring is full.</summary>
        public static bool FiresThroughWalls(bool hasThroughWallsForm, float fraction) => hasThroughWallsForm && fraction >= 1f;

        /// <summary>A shot's warning line or beam is drawn when the weapon says it shows through the fog, or else when my team sees it.</summary>
        public static bool LineShown(bool shownThroughFog, bool seenByMyTeam) => shownThroughFog || seenByMyTeam;
    }

    /// <summary>One body's stand-still count, fed the body's position every frame.</summary>
    public sealed class StandStillTimer
    {
        private Vector2 standingAt;
        private float since;
        private bool started;

        /// <summary>Feeds this frame's position; a move past the tolerance restarts the count from here.</summary>
        public void Observe(Vector3 position, float now, float tolerance)
        {
            if (!started || StandStillRule.Moved(standingAt, Flat(position), tolerance))
                Restart(position, now);
        }

        /// <summary>Starts the count again from this position (a respawn, a death).</summary>
        public void Restart(Vector3 position, float now)
        {
            standingAt = Flat(position);
            since = now;
            started = true;
        }

        public float StoodSeconds(float now) => started ? Mathf.Max(0f, now - since) : 0f;

        private static Vector2 Flat(Vector3 position) => new Vector2(position.x, position.z);
    }
}
