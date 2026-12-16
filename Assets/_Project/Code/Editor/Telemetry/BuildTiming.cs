using System.Collections.Generic;
using System.Linq;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>
    /// When players finish their build: each player's last purchase after going live is their "full build" time; in Conquest also how
    /// long after only two teams were left each player's last, second-last and third-last purchases came (negative = before). Tudor
    /// wants the last 1-3 upgrades to land in the two-team half.
    /// </summary>
    public static class BuildTiming
    {
        public sealed class Result
        {
            public int Players;
            public double? AverageFullBuild;
            public double? MedianFullBuild;
            public double? TwoTeamsAt;
            /// <summary>Index 0 = each player's last purchase, 1 = second-last, 2 = third-last: the average of (purchase - TwoTeamsAt).</summary>
            public readonly double?[] LastAfterTwoTeams = new double?[3];
        }

        /// <summary>purchases: (actor, t) for every purchase line. Purchases before live are the warm-up's and do not count.</summary>
        public static Result From(IEnumerable<(int Actor, double T)> purchases, double live, double? twoTeamsAt)
        {
            var result = new Result { TwoTeamsAt = twoTeamsAt.HasValue ? twoTeamsAt - live : null };
            var byActor = new Dictionary<int, List<double>>();
            foreach (var (actor, t) in purchases)
            {
                if (t < live) continue;
                if (!byActor.TryGetValue(actor, out List<double> times)) byActor[actor] = times = new List<double>();
                times.Add(t);
            }
            var full = new List<double>();
            var after = new[] { new List<double>(), new List<double>(), new List<double>() };
            foreach (List<double> times in byActor.Values)
            {
                times.Sort();
                full.Add(times[times.Count - 1] - live);
                if (!twoTeamsAt.HasValue) continue;
                for (int k = 0; k < 3 && k < times.Count; k++)
                    after[k].Add(times[times.Count - 1 - k] - twoTeamsAt.Value);
            }
            result.Players = full.Count;
            if (full.Count > 0)
            {
                result.AverageFullBuild = full.Average();
                result.MedianFullBuild = Median(full);
            }
            for (int k = 0; k < 3; k++)
                if (after[k].Count > 0) result.LastAfterTwoTeams[k] = after[k].Average();
            return result;
        }

        private static double Median(List<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            int n = sorted.Count;
            return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2.0;
        }
    }
}
