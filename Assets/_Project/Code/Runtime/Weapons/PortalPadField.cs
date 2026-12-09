using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Weapons
{
    /// <summary>
    /// Every complete pair of Bouncey Bruno's portal pads THIS client knows, as plain positions: what a round in flight asks each step
    /// (ProjectileMotor). The pads are networked objects at the same place on every client, so every client sends the same round through
    /// the same pair at the same point. PortalPad adds a pair once both its pads stand and removes it when either goes. Every team's
    /// rounds use every pair (enemies too).
    /// </summary>
    public static class PortalPadField
    {
        /// <summary>One pair: a key unique in the room, its two centres on the floor and the pads' radius.</summary>
        public readonly struct Pair
        {
            public readonly int Key;
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly float Radius;
            /// <summary>The player who placed the pads: only their own rounds come out with an extra bounce.</summary>
            public readonly int OwnerActor;

            public Pair(int key, Vector3 a, Vector3 b, float radius, int ownerActor = -1)
            {
                Key = key;
                OwnerActor = ownerActor;
                A = a;
                B = b;
                Radius = radius;
            }
        }

        private static readonly List<Pair> pairs = new List<Pair>();

        /// <summary>Raised on every client when a round goes through a pair: where it went in and where it came out (the flashes).</summary>
        public static event System.Action<Vector3, Vector3, int> RoundPassed;

        public static IReadOnlyList<Pair> Pairs => pairs;

        public static void Add(Pair pair)
        {
            Remove(pair.Key);
            pairs.Add(pair);
        }

        public static void Remove(int key)
        {
            for (int i = pairs.Count - 1; i >= 0; i--)
                if (pairs[i].Key == key)
                    pairs.RemoveAt(i);
        }

        /// <summary>
        /// The nearest pad this step crosses on a pair the round has not passed yet: the distance along the step, the pair, and where the round
        /// comes out. False when it crosses none.
        /// </summary>
        public static bool TryFindCrossing(Vector3 from, Vector3 direction, float step, bool startsThisStep, ICollection<int> passed,
                                           out float distance, out Pair pair, out Vector3 exit)
        {
            distance = float.MaxValue;
            pair = default;
            exit = default;
            bool found = false;
            for (int i = 0; i < pairs.Count; i++)
            {
                Pair candidate = pairs[i];
                if (passed != null && passed.Contains(candidate.Key))
                    continue;
                Consider(from, direction, step, startsThisStep, candidate, candidate.A, candidate.B, ref found, ref distance, ref pair, ref exit);
                Consider(from, direction, step, startsThisStep, candidate, candidate.B, candidate.A, ref found, ref distance, ref pair, ref exit);
            }
            return found;
        }

        internal static void RaisePassed(Vector3 entry, Vector3 exit, int shooterTeam) => RoundPassed?.Invoke(entry, exit, shooterTeam);

        private static void Consider(Vector3 from, Vector3 direction, float step, bool startsThisStep, Pair candidate, Vector3 entry, Vector3 exitPad,
                                     ref bool found, ref float distance, ref Pair pair, ref Vector3 exit)
        {
            float d = PortalPadRules.CrossingDistance(from, direction, step, entry, candidate.Radius, startsThisStep);
            if (d < 0f || d >= distance)
                return;
            found = true;
            distance = d;
            pair = candidate;
            exit = PortalPadRules.ExitPoint(from + direction.normalized * d, entry, exitPad);
        }
    }
}
