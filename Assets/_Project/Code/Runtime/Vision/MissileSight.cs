using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Vision
{
    /// <summary>
    /// The guided missiles flying right now, on this client: each is one more pair of eyes for its team, looking the way it flies from its own
    /// height, with a player's sight at a share of its size. Walls hide what is behind them, unlike for the drones, which look down from above.
    /// TeamSight and TeamSightQuery (the bots) both add them; a destroyed missile drops out on its own.
    /// </summary>
    public static class MissileSight
    {
        private struct Missile
        {
            public Transform At;
            public int Team;
            public float Share;
        }

        private static readonly List<Missile> Missiles = new List<Missile>();

        /// <summary>This missile sees for its team at `share` of a player's sight until Stop or until it is destroyed.</summary>
        public static void Track(Transform missile, int team, float share)
        {
            Stop(missile);
            Missiles.Add(new Missile { At = missile, Team = team, Share = share });
        }

        public static void Stop(Transform missile) => Missiles.RemoveAll(m => m.At == null || m.At == missile);

        public static void AppendEyes(int friendlyTeam, SightShape playerShape, List<Eye> eyes)
        {
            for (int i = Missiles.Count - 1; i >= 0; i--)
            {
                Missile m = Missiles[i];
                if (m.At == null)
                {
                    Missiles.RemoveAt(i);
                    continue;
                }
                if (!ControlledDroneRule.SharesSight(friendlyTeam, m.Team))
                    continue;
                Vector3 at = m.At.position, ahead = m.At.forward;
                eyes.Add(new Eye(new Vector2(at.x, at.z), new Vector2(ahead.x, ahead.z),
                                 new SightShape(playerShape.ConeAngleDegrees, playerShape.ConeLength * m.Share, playerShape.CircleRadius * m.Share), at.y));
            }
        }

        public static void Clear() => Missiles.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Missiles.Clear();
    }
}
