using UnityEngine;

namespace Overpower.UI
{
    /// <summary>What can be aimed by a click on the minimap (Charge Charlie's Scout drone): where it is aimed from, how far it reaches,
    /// and what happens with the picked spot.</summary>
    public interface IMinimapAim
    {
        Vector3 AimOrigin { get; }
        float AimRange { get; }
        void Pick(Vector3 worldPoint);
    }

    /// <summary>
    /// The one aim the local player's minimap takes a click for. An ability starts it (Begin) and ends it; while it runs the minimap
    /// catches clicks (and only then: the rest of the time the map never blocks a shot), turns the click into the world point under it
    /// and hands it to the aim. Local and owner-only, like the minimap itself.
    /// </summary>
    public static class MinimapTargeting
    {
        public static IMinimapAim Current { get; private set; }

        public static bool IsAiming => Current != null;

        public static void Begin(IMinimapAim aim) => Current = aim;

        public static void End(IMinimapAim aim)
        {
            if (Current == aim)
                Current = null;
        }

        /// <summary>Hands the picked world point to the running aim. False when nothing is being aimed.</summary>
        public static bool Pick(Vector3 worldPoint)
        {
            IMinimapAim aim = Current;
            if (aim == null)
                return false;
            aim.Pick(worldPoint);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Current = null;
    }
}
