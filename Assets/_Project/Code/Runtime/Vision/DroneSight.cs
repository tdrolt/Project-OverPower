using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Vision
{
    /// <summary>
    /// The circles Charge Charlie's Scout drones are showing right now, on this client: each is one more eye for his team, looking down
    /// from high above its centre (so walls inside the circle hide nothing, as for a camera in the sky). TeamSight adds the eyes of the
    /// circles its team shares (ScoutDroneRule.SharesSight) to the ones its players see with, so the fog lifts there, enemies inside are
    /// drawn and the minimap shows them. Every client is told of every drone by the cast; nothing more is sent.
    /// </summary>
    public static class DroneSight
    {
        private readonly struct Area
        {
            public readonly int Team;
            public readonly Vector3 Centre;
            public readonly float Radius, EyeAbove, From, Until;

            public Area(int team, Vector3 centre, float radius, float eyeAbove, float from, float until)
            {
                Team = team;
                Centre = centre;
                Radius = radius;
                EyeAbove = eyeAbove;
                From = from;
                Until = until;
            }
        }

        private static readonly List<Area> Areas = new List<Area>();

        /// <summary>A drone of this team shows this circle from time `from` until `until` (Time.time on this client).</summary>
        public static void Add(int team, Vector3 centre, float radius, float eyeAbove, float from, float until)
        {
            Prune(Time.time);
            Areas.Add(new Area(team, centre, radius, eyeAbove, from, until));
        }

        /// <summary>Appends one eye per circle my team shares and that is showing now.</summary>
        public static void AppendEyes(int friendlyTeam, float now, List<Eye> eyes)
        {
            for (int i = 0; i < Areas.Count; i++)
            {
                Area a = Areas[i];
                if (!ScoutDroneRule.SharesSight(friendlyTeam, a.Team))
                    continue;
                if (now < a.From || now >= a.Until)
                    continue;
                eyes.Add(new Eye(new Vector2(a.Centre.x, a.Centre.z), Vector2.zero, new SightShape(0f, 0f, a.Radius), a.Centre.y + a.EyeAbove));
            }
        }

        /// <summary>True while any drone of this team shows its circle on this client (the recorder and the tests read it).</summary>
        public static bool AnyShowing(int team, float now)
        {
            for (int i = 0; i < Areas.Count; i++)
                if (Areas[i].Team == team && now >= Areas[i].From && now < Areas[i].Until)
                    return true;
            return false;
        }

        private static void Prune(float now) => Areas.RemoveAll(a => now >= a.Until);

        /// <summary>Leaving a room or the Editor's Play Mode: no circle outlives the match it was cast in.</summary>
        public static void Clear() => Areas.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Areas.Clear();
    }
}
