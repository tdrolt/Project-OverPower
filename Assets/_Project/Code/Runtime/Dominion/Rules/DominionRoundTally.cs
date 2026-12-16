using System;
using System.Collections.Generic;

namespace Overpower.Dominion
{
    /// <summary>One round's per-team numbers the master publishes with the round's end: zones captured, kills and deaths, indexed by team id.</summary>
    public sealed class DominionRoundStats
    {
        public readonly int[] Captures = new int[DominionKeys.TeamSlots];
        public readonly int[] Kills = new int[DominionKeys.TeamSlots];
        public readonly int[] Deaths = new int[DominionKeys.TeamSlots];
    }

    /// <summary>
    /// The master's count of one round: zones captured (each capture the master writes while the round or its overtime is on) and, from the
    /// kills and deaths each player publishes on the scoreboard (they run for the whole match), what each player added since the round began.
    /// A player seen for the first time starts from the numbers then on the board, so a late joiner or a new master loses only what happened
    /// before it first looked. Pure: the director feeds it what it reads from the room.
    /// </summary>
    public sealed class DominionRoundTally
    {
        private sealed class Entry
        {
            public int Team, BaseKills, BaseDeaths, Kills, Deaths;
        }

        private readonly Dictionary<int, Entry> players = new Dictionary<int, Entry>();
        private readonly int[] captures = new int[DominionKeys.TeamSlots];

        /// <summary>The round being counted, 0 = none yet.</summary>
        public int Round { get; private set; }

        /// <summary>Starts counting a round from nothing (the board's numbers as they stand become the starting line).</summary>
        public void Begin(int round)
        {
            Round = round;
            players.Clear();
            Array.Clear(captures, 0, captures.Length);
        }

        public void NoteCapture(int team)
        {
            if (team >= 0 && team < captures.Length) captures[team]++;
        }

        /// <summary>One player's scoreboard numbers right now (their kills and deaths so far in the match).</summary>
        public void Observe(int actor, int team, int kills, int deaths)
        {
            if (!players.TryGetValue(actor, out Entry entry))
            {
                players[actor] = new Entry { Team = team, BaseKills = kills, BaseDeaths = deaths };
                return;
            }
            entry.Team = team;
            entry.Kills = Math.Max(entry.Kills, kills - entry.BaseKills);
            entry.Deaths = Math.Max(entry.Deaths, deaths - entry.BaseDeaths);
        }

        /// <summary>The round's numbers per team so far. A player who left keeps what they added.</summary>
        public DominionRoundStats Snapshot()
        {
            var stats = new DominionRoundStats();
            Array.Copy(captures, stats.Captures, captures.Length);
            foreach (Entry entry in players.Values)
            {
                if (entry.Team < 0 || entry.Team >= DominionKeys.TeamSlots) continue;
                stats.Kills[entry.Team] += entry.Kills;
                stats.Deaths[entry.Team] += entry.Deaths;
            }
            return stats;
        }
    }
}
