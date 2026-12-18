using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// A laser whose shot follows the shooter's aim through its wind-up (Aim Follows Windup), as pure decisions: what freezes the aim and
    /// the gun's place before the beam leaves, how another screen turns the line, and when a line whose beam never came goes away.
    /// </summary>
    public static class FollowBeamRule
    {
        /// <summary>A stun or a death freezes the aim where it was, for the rest of this shot even if the stun ends first: the body goes on
        /// turning under both, and the beam must leave at the last aim he chose.</summary>
        public static bool AimHeld(bool alreadyHeld, bool alive, bool stunned) => alreadyHeld || !alive || stunned;

        /// <summary>Only a death freezes where the beam leaves from; a stunned body can still be pushed.</summary>
        public static bool BodyHeld(bool alreadyHeld, bool alive) => alreadyHeld || !alive;

        /// <summary>The flat direction shown after dt seconds of turning toward the one last received, the same at any frame rate. Keeps the
        /// one shown when the target has no flat direction.</summary>
        public static Vector3 Turned(Vector3 shown, Vector3 target, float perSecond, float dt)
        {
            shown.y = 0f;
            target.y = 0f;
            if (target.sqrMagnitude < 1e-6f)
                return shown;
            if (shown.sqrMagnitude < 1e-6f)
                return target.normalized;
            return Vector3.Slerp(shown.normalized, target.normalized, 1f - Mathf.Exp(-Mathf.Max(0f, perSecond) * dt)).normalized;
        }

        /// <summary>The beam is overdue by more than the grace: its shooter left, or the round ended under him.</summary>
        public static bool LineLost(float seconds, float windup, float grace) => seconds > windup + grace;
    }
}
