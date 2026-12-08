using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Vision
{
    /// <summary>
    /// The controlled drones flying right now, on this client: each is one more eye for its team, looking down from high above the drone (so
    /// walls inside its circle hide nothing, as for a camera in the sky). TeamSight adds the eyes its team shares (ControlledDroneRule.SharesSight)
    /// to the ones its players see with, so the fog lifts round the drone, enemies there are drawn and the minimap shows them. The drone's
    /// view (every client) registers its floor point while it flies; a destroyed one drops out on its own.
    /// </summary>
    public static class ControlledDroneSight
    {
        private sealed class Drone
        {
            public Transform Floor;
            public int Team;
            public float Radius, EyeAbove;
        }

        private static readonly List<Drone> Drones = new List<Drone>();

        /// <summary>A drone of this team flies over `floor` (a point on the floor under it) and sees Radius metres round it from EyeAbove
        /// metres up, until Stop or until `floor` is destroyed.</summary>
        public static void Track(Transform floor, int team, float radius, float eyeAbove)
        {
            Stop(floor);
            Drones.Add(new Drone { Floor = floor, Team = team, Radius = radius, EyeAbove = eyeAbove });
        }

        public static void Stop(Transform floor) => Drones.RemoveAll(d => d.Floor == null || d.Floor == floor);

        /// <summary>Appends one eye per drone my team shares.</summary>
        public static void AppendEyes(int friendlyTeam, List<Eye> eyes)
        {
            for (int i = Drones.Count - 1; i >= 0; i--)
            {
                Drone d = Drones[i];
                if (d.Floor == null)
                {
                    Drones.RemoveAt(i);
                    continue;
                }
                if (!ControlledDroneRule.SharesSight(friendlyTeam, d.Team))
                    continue;
                Vector3 at = d.Floor.position;
                eyes.Add(new Eye(new Vector2(at.x, at.z), Vector2.zero, new SightShape(0f, 0f, d.Radius), at.y + d.EyeAbove));
            }
        }

        /// <summary>True while a drone of this team flies on this client (the play check reads it).</summary>
        public static bool AnyFlying(int team)
        {
            foreach (Drone d in Drones)
                if (d.Floor != null && d.Team == team)
                    return true;
            return false;
        }

        /// <summary>Leaving a room or the Editor's Play Mode: no drone outlives the match it flew in.</summary>
        public static void Clear() => Drones.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Drones.Clear();
    }
}
