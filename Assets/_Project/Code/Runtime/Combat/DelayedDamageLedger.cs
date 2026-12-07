using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>One piece of stored damage coming due: how much, and whose it is (credit goes to the attacker who dealt it).</summary>
    public readonly struct DelayedDue
    {
        public readonly float Amount;
        public readonly int Actor;
        public readonly int Team;

        public DelayedDue(float amount, int actor, int team)
        {
            Amount = amount;
            Actor = actor;
            Team = team;
        }
    }

    /// <summary>
    /// Delay (item 11): the share of each hit that is stored instead of landing, paid out evenly over its own seconds from the hit. Keeps
    /// paying after the window closes; only death clears it. Plain C#, victim side.
    /// </summary>
    public sealed class DelayedDamageLedger
    {
        private struct Entry
        {
            public float left;      // damage still owed
            public float perSecond;
            public int actor;
            public int team;
        }

        private readonly List<Entry> entries = new List<Entry>();

        public int Count => entries.Count;

        /// <summary>Damage still to come.</summary>
        public float Pending
        {
            get
            {
                float sum = 0f;
                foreach (Entry entry in entries)
                    sum += entry.left;
                return sum;
            }
        }

        public void Add(float amount, float seconds, int actor, int team)
        {
            if (amount <= 0f)
                return;
            float perSecond = seconds > 0f ? amount / seconds : float.PositiveInfinity;
            entries.Add(new Entry { left = amount, perSecond = perSecond, actor = actor, team = team });
        }

        /// <summary>Fills due with what this step owes, one entry per stored hit still paying.</summary>
        public void Tick(float deltaTime, List<DelayedDue> due)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                float pay = Mathf.Min(entry.left, entry.perSecond * Mathf.Max(0f, deltaTime));
                if (pay <= 0f)
                    continue;
                entry.left -= pay;
                entries[i] = entry;
                due.Add(new DelayedDue(pay, entry.actor, entry.team));
            }
            entries.RemoveAll(e => e.left <= 0.0001f);
        }

        public void Clear() => entries.Clear();
    }

    /// <summary>Third Strike (item 2): counts each attacker's hits on this player; every n-th one strikes. Victim side; death clears it.</summary>
    public sealed class HitStreakCounter
    {
        private readonly Dictionary<int, int> hitsByAttacker = new Dictionary<int, int>();

        public bool Count(int attacker, int every)
        {
            hitsByAttacker.TryGetValue(attacker, out int hits);
            hits++;
            bool strikes = every > 0 && hits >= every;
            hitsByAttacker[attacker] = strikes ? 0 : hits;
            return strikes;
        }

        public void Clear() => hitsByAttacker.Clear();
    }
}
