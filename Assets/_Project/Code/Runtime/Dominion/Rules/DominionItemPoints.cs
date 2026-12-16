using System;
using System.Collections.Generic;

namespace Overpower.Dominion
{
    /// <summary>One team's numbers for one finished round, the four the place order compares.</summary>
    public struct TeamRoundResult
    {
        public int Points, Captures, Kills, Deaths;
    }

    /// <summary>What a break card says about the points a team just received: its place in the round before, the base points of the round
    /// coming up, and the comeback bonus on top (each already cut to what the cap let in).</summary>
    public struct ItemPointsGain
    {
        public int Place, Base, Comeback;
        public int Total => Base + Comeback;
    }

    /// <summary>
    /// Dominion's item points as pure rules. Every player gets points before each round and the worse their team placed in the round before,
    /// the more they get; a point buys a new item at level 1 or one more level of an item carried. The tables (base points per round, bonus per
    /// place) and the cap come from the Item Catalogue; the places come from the round's four numbers (points, zones captured, kills, deaths) the
    /// room keeps per finished round, so every client reaches the same answer from the room alone (a late joiner or rejoiner too).
    /// </summary>
    public static class DominionItemPoints
    {
        public const int FirstPlace = 1;
        public const int SecondPlace = 2;

        /// <summary>The place of every team in one finished round (1 = best), indexed by team id; 0 for a team not in the match. The teams the
        /// room recorded as the round's winners are 1st together (a shared round); the others follow in this order, stopping at the first
        /// difference: more points, more zones captured, more kills, fewer deaths. Teams still equal after all four share the 2nd place.
        /// With no winner on record: a round nobody scored in puts every team 2nd, any other tie is ranked by the same order.</summary>
        public static int[] Places(int[] teams, TeamRoundResult[] bySlot, int[] winners)
        {
            var places = new int[DominionKeys.TeamSlots];
            if (teams == null || bySlot == null) return places;

            var inMatch = new List<int>();
            foreach (int team in teams)
                if (team >= 0 && team < places.Length && team < bySlot.Length && !inMatch.Contains(team)) inMatch.Add(team);
            if (inMatch.Count == 0) return places;

            var winning = new List<int>();
            if (winners != null)
                foreach (int team in winners)
                    if (inMatch.Contains(team) && !winning.Contains(team)) winning.Add(team);

            bool anyPoints = false;
            foreach (int team in inMatch) anyPoints |= bySlot[team].Points != 0;
            if (winning.Count == 0 && !anyPoints)
            {
                foreach (int team in inMatch) places[team] = SecondPlace; // a 0-0 round has no winner: nobody is ahead, nobody is last
                return places;
            }

            var rest = new List<int>();
            foreach (int team in inMatch)
            {
                if (winning.Contains(team)) places[team] = FirstPlace;
                else rest.Add(team);
            }
            rest.Sort((a, b) => Compare(bySlot[a], bySlot[b]));

            int rank = winning.Count + 1;
            int i = 0;
            while (i < rest.Count)
            {
                int j = i + 1;
                while (j < rest.Count && Compare(bySlot[rest[i]], bySlot[rest[j]]) == 0) j++;
                int size = j - i;
                int place = size > 1 && rank > FirstPlace ? SecondPlace : rank; // level on all four: the 2nd place bonus for each
                for (int k = i; k < j; k++) places[rest[k]] = place;
                rank += size;
                i = j;
            }
            return places;
        }

        /// <summary>Negative when a is ahead of b (sorts first): more points, then more zones captured, then more kills, then fewer deaths.</summary>
        public static int Compare(TeamRoundResult a, TeamRoundResult b)
        {
            if (a.Points != b.Points) return a.Points > b.Points ? -1 : 1;
            if (a.Captures != b.Captures) return a.Captures > b.Captures ? -1 : 1;
            if (a.Kills != b.Kills) return a.Kills > b.Kills ? -1 : 1;
            if (a.Deaths != b.Deaths) return a.Deaths < b.Deaths ? -1 : 1;
            return 0;
        }

        /// <summary>The comeback bonus for a place (1-based) from the table (1st, 2nd, 3rd...); a place past the table gets its last number, no place 0.</summary>
        public static int Bonus(int place, IReadOnlyList<int> bonusByPlace)
        {
            if (place < 1 || bonusByPlace == null || bonusByPlace.Count == 0) return 0;
            return Math.Max(0, bonusByPlace[Math.Min(place, bonusByPlace.Count) - 1]);
        }

        /// <summary>The base points given before one round (1-based) from the table; a round past the table gets its last number.</summary>
        public static int BaseFor(int round, IReadOnlyList<int> baseByRound)
        {
            if (round < 1 || baseByRound == null || baseByRound.Count == 0) return 0;
            return Math.Max(0, baseByRound[Math.Min(round, baseByRound.Count) - 1]);
        }

        /// <summary>The most points a player has had by the round (the one in play, or the one a break leads to): every round's base so far plus the
        /// bonus for the place the team took in each finished round (placesOfFinishedRounds[0] is round 1's), never above the cap. 0 before round 1.</summary>
        public static int Earned(int round, IReadOnlyList<int> baseByRound, IReadOnlyList<int> bonusByPlace, int cap, IReadOnlyList<int> placesOfFinishedRounds)
        {
            if (round < 1) return 0;
            int total = 0;
            for (int r = 1; r <= round; r++) total += BaseFor(r, baseByRound);
            for (int r = 1; r < round; r++)
            {
                int index = r - 1;
                if (placesOfFinishedRounds != null && index < placesOfFinishedRounds.Count) total += Bonus(placesOfFinishedRounds[index], bonusByPlace);
            }
            return Math.Max(0, Math.Min(cap, total));
        }

        /// <summary>Points still to spend: what the round has given, less the levels already bought.</summary>
        public static int Left(int earned, int levelsOwned) => Math.Max(0, earned - levelsOwned);

        // ---------------------------------------------------------------- from the room

        /// <summary>A team's place in one finished round (0-based) as the room recorded it; 0 when the room has no such round or the team is not in the match.</summary>
        public static int PlaceInRound(DominionRoomState room, int roundIndex, int team, int[] teamsInMatch)
        {
            if (roundIndex < 0 || roundIndex >= DominionHistory.RoundCount(room.History)) return 0;
            var results = new TeamRoundResult[DominionKeys.TeamSlots];
            for (int t = 0; t < results.Length; t++)
            {
                results[t].Points = DominionHistory.PointsOf(room.History, roundIndex, t);
                results[t].Captures = DominionHistory.StatOf(room.HistoryStats, roundIndex, t, DominionHistory.CapturesStat);
                results[t].Kills = DominionHistory.StatOf(room.HistoryStats, roundIndex, t, DominionHistory.KillsStat);
                results[t].Deaths = DominionHistory.StatOf(room.HistoryStats, roundIndex, t, DominionHistory.DeathsStat);
            }
            int[] winners = DominionHistory.WinnersOfRound(room.History, room.HistoryWinners, roundIndex);
            int[] places = Places(teamsInMatch, results, winners);
            return team >= 0 && team < places.Length ? places[team] : 0;
        }

        /// <summary>The places a team took in every round the room has finished before this round (round 1's first).</summary>
        public static int[] PlacesBefore(DominionRoomState room, int round, int team, int[] teamsInMatch)
        {
            int count = Math.Max(0, round - 1);
            var places = new int[count];
            for (int i = 0; i < count; i++) places[i] = PlaceInRound(room, i, team, teamsInMatch);
            return places;
        }

        /// <summary>The points a player on this team has had by the round: Earned, with the places read from the room.</summary>
        public static int EarnedFor(DominionRoomState room, int round, int team, int[] teamsInMatch,
                                    IReadOnlyList<int> baseByRound, IReadOnlyList<int> bonusByPlace, int cap) =>
            Earned(round, baseByRound, bonusByPlace, cap, PlacesBefore(room, round, team, teamsInMatch));

        /// <summary>What the break before this round handed the team: the place it took in the round just ended (0 before round 1), the round's
        /// base points and the comeback bonus; when the cap cut the sum, the comeback is what shrinks.</summary>
        public static ItemPointsGain GainBefore(DominionRoomState room, int round, int team, int[] teamsInMatch,
                                                IReadOnlyList<int> baseByRound, IReadOnlyList<int> bonusByPlace, int cap)
        {
            if (round < 1) return default;
            int gain = EarnedFor(room, round, team, teamsInMatch, baseByRound, bonusByPlace, cap)
                       - EarnedFor(room, round - 1, team, teamsInMatch, baseByRound, bonusByPlace, cap);
            int place = round >= 2 ? PlaceInRound(room, round - 2, team, teamsInMatch) : 0;
            int basePart = Math.Min(BaseFor(round, baseByRound), Math.Max(0, gain));
            return new ItemPointsGain { Place = place, Base = basePart, Comeback = Math.Max(0, gain - basePart) };
        }
    }
}
