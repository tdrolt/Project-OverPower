using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Where a Scout drone is in its life: waiting to look, showing its circle to his team, or gone.</summary>
    public enum DronePhase { Waiting, Seeing, Over }

    /// <summary>Charge Charlie's Scout drone (card B6): its clock and who shares what it sees.</summary>
    public static class ScoutDroneRule
    {
        public static DronePhase Phase(float elapsed, float waitSeconds, float visionSeconds)
        {
            if (elapsed < waitSeconds)
                return DronePhase.Waiting;
            return elapsed < waitSeconds + visionSeconds ? DronePhase.Seeing : DronePhase.Over;
        }

        public static bool SharesSight(int viewerFriendlyTeam, int droneTeam) => viewerFriendlyTeam >= 0 && viewerFriendlyTeam == droneTeam;
    }

    /// <summary>What a Sonic Pulse push ends in for the pushed enemy.</summary>
    public enum PulseEnding { Nothing, Stun, Slow }

    /// <summary>Sonic Pulse's end of a push: something solid stops it = a stun; a push that runs its whole way = a slow (Charlie's
    /// pulse only; today's has no slow); a push replaced by another one = nothing (the newer push decides).</summary>
    public static class SonicPulseRule
    {
        public static PulseEnding Ending(bool stoppedBySomething, bool ranFullDistance, float openSlowFraction, float openSlowSeconds)
        {
            if (stoppedBySomething)
                return PulseEnding.Stun;
            return ranFullDistance && openSlowFraction > 0f && openSlowSeconds > 0f ? PulseEnding.Slow : PulseEnding.Nothing;
        }
    }

    /// <summary>Charge Charlie's Sky beam (card B6): when its ticks land and where its circle is after a steer.</summary>
    public static class SkyBeamRule
    {
        /// <summary>How many ticks have landed by now: the first after the warning, then one every Tick Seconds.</summary>
        public static int TicksDue(float elapsed, float warnSeconds, float tickSeconds, int tickCount)
        {
            if (elapsed < warnSeconds || tickCount <= 0)
                return 0;
            if (tickSeconds <= 0f)
                return tickCount;
            return Mathf.Min(tickCount, 1 + Mathf.FloorToInt((elapsed - warnSeconds) / tickSeconds + 1e-4f));
        }

        public static bool Over(float elapsed, float warnSeconds, float tickSeconds, int tickCount, float lingerSeconds) =>
            elapsed >= warnSeconds + Mathf.Max(0, tickCount - 1) * tickSeconds + lingerSeconds;

        /// <summary>The circle's centre a while after a steer: from where it was, toward the cursor at Speed, stopping there; on its own height.</summary>
        public static Vector3 CentreAt(Vector3 from, Vector3 toward, float speed, float secondsSinceSteer)
        {
            Vector3 flatTarget = new Vector3(toward.x, from.y, toward.z);
            return Vector3.MoveTowards(from, flatTarget, Mathf.Max(0f, speed) * Mathf.Max(0f, secondsSinceSteer));
        }
    }
}
