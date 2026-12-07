using System.Collections.Generic;
using UnityEngine;
using Overpower.Combat;

namespace Overpower.Weapons
{
    /// <summary>
    /// The slowing zones standing on this client right now (Heal Herbert's Domes), asked by ProjectileMotor every step, so
    /// every projectile (bullets, pellets, bouncing rounds, rockets, ability bolts, the hook, any later kit's) obeys the same
    /// ProjectileSlowRule without code of its own. Beams (Hitscan, Raybeam) never move through a motor and pass at full speed.
    /// Every client holds the same zones (each comes from a networked deployable, timed from its placement, see DomeShell) and
    /// simulates every shot itself from RPC_FireWeapon, so a shot crawls through a dome alike everywhere.
    /// </summary>
    public static class ProjectileSlowZones
    {
        private static readonly List<SlowZone> zones = new List<SlowZone>(4);
        private static readonly List<int> handles = new List<int>(4);
        private static int nextHandle;

        /// <summary>Adds a zone; the handle removes it again.</summary>
        public static int Add(SlowZone zone)
        {
            int handle = ++nextHandle;
            zones.Add(zone);
            handles.Add(handle);
            return handle;
        }

        /// <summary>Removes the zone Add returned this handle for; unknown or 0 handles are ignored.</summary>
        public static void Remove(int handle)
        {
            int i = handles.IndexOf(handle);
            if (i < 0)
                return;
            zones.RemoveAt(i);
            handles.RemoveAt(i);
        }

        public static int Count => zones.Count;

        /// <summary>The speed multiplier a projectile has at this point (1 outside every zone).</summary>
        public static float MultiplierAt(Vector3 point) => ProjectileSlowRule.MultiplierAt(point, zones);

        /// <summary>ProjectileSlowRule.Travel against the zones on this client.</summary>
        public static float Travel(Vector3 from, Vector3 direction, float fullDistance, out bool slowed) =>
            ProjectileSlowRule.Travel(from, direction, fullDistance, zones, out slowed);

        // Enter Play Mode without a domain reload keeps statics: a zone from the last session must never slow this one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearOnPlay()
        {
            zones.Clear();
            handles.Clear();
        }
    }
}
