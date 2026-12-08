using UnityEngine;
using Overpower.Combat;

namespace Overpower.Abilities
{
    public enum LanceStep { Casting, Fire, Cancel }

    /// <summary>
    /// Lazer Larry's Lazer Lance: from the press he stands for Cast Seconds while a warning line shows the beam's path to everyone; then one
    /// straight beam from where he cast, along the direction he cast in, passes through walls and hits every enemy it touches once. A stun or
    /// death during the cast cancels it, and the meter, spent at the press, stays spent. Every client builds the same hit box from the cast's
    /// origin and direction.
    /// </summary>
    public static class LazerLanceRule
    {
        // Not a design number: half the box's height, so a body is caught from its feet to its head wherever the gun's height puts the box.
        public const float HalfHeight = 3f;

        /// <summary>The owner's frame while casting: cancelled the moment a stun or death lands, else fired once the cast time has run.</summary>
        public static LanceStep Step(float elapsed, float castSeconds, CastBlock actorBlock)
        {
            if (actorBlock == CastBlock.Dead || actorBlock == CastBlock.Stunned)
                return LanceStep.Cancel;
            return elapsed >= castSeconds ? LanceStep.Fire : LanceStep.Casting;
        }

        public static bool InterruptCancels(InterruptReason reason) =>
            reason == InterruptReason.Died || reason == InterruptReason.Stunned || reason == InterruptReason.Unequipped;

        /// <summary>While casting he cannot shoot or use another ability.</summary>
        public static bool LocksCaster(bool casting) => casting;

        public static bool IsReady(bool meterFull, bool casting) => meterFull && !casting;

        public static Vector3 FlatDirection(Vector3 aim)
        {
            var flat = new Vector3(aim.x, 0f, aim.z);
            return flat.sqrMagnitude > 1e-8f ? flat.normalized : Vector3.forward;
        }

        /// <summary>The box the beam fills: from <paramref name="origin"/> <paramref name="length"/> metres along <paramref name="direction"/>,
        /// <paramref name="width"/> wide on the floor.</summary>
        public static void HitBox(Vector3 origin, Vector3 direction, float length, float width, out Vector3 centre, out Vector3 halfExtents, out Quaternion rotation)
        {
            Vector3 along = FlatDirection(direction);
            float half = Mathf.Max(0f, length) * 0.5f;
            centre = origin + along * half;
            halfExtents = new Vector3(Mathf.Max(0f, width) * 0.5f, HalfHeight, half);
            rotation = Quaternion.LookRotation(along, Vector3.up);
        }

        public static bool IsTarget(int casterActor, int casterTeam, int targetActor, int targetTeam, bool alive, bool isStructure) =>
            alive && !isStructure && !FriendlyFire.IsSelfOrTeammate(casterActor, targetActor, casterTeam, targetTeam);

        /// <summary>0..1: how far along its length the warning line has filled.</summary>
        public static float FillFraction(float elapsed, float castSeconds) => castSeconds > 0f ? Mathf.Clamp01(elapsed / castSeconds) : 1f;

        /// <summary>A client keeps the warning a moment past the cast for a fire message that is late; never longer (the caster left).</summary>
        public static bool WarningShown(float elapsed, float castSeconds) => elapsed < Mathf.Max(0f, castSeconds) + RaybeamWindup.MissingEndSeconds;

        /// <summary>The drawn beam: full width as it fires, narrowing to nothing over the show time (ease-in, so it holds before it goes).</summary>
        public static float BeamWidth(float sinceFired, float showSeconds, float width)
        {
            if (showSeconds <= 0f || sinceFired >= showSeconds)
                return 0f;
            float t = Mathf.Clamp01(sinceFired / showSeconds);
            return width * (1f - t * t);
        }
    }
}
