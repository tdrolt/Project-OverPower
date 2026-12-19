using System;
using System.Collections.Generic;
using Overpower.Match;

namespace Overpower.Dominion
{
    /// <summary>The stages of a Dominion match. The numbers travel in Room Properties, so they are fixed: never renumber, only append.</summary>
    public enum DominionStage
    {
        None = 0,
        Break = 1,
        Round = 2,
        SuddenDeath = 3,
        Over = 4,
        /// <summary>The extra minute after a close round (A50). Appended: the numbers above are already in rooms.</summary>
        Overtime = 5,
    }

    /// <summary>What happens after a round has been scored. Winner is the match winner when Next is Over, else -1; SuddenDeathTeams is the
    /// teams that play sudden death when Next is SuddenDeath, else null.</summary>
    public struct RoundOutcome
    {
        public DominionStage Next;
        public int Winner;
        public int[] SuddenDeathTeams;
    }

    /// <summary>
    /// The pure rules of Dominion: who wins a round and the match, when sudden death starts and between whom, what a held zone earns, when the
    /// centre pays and when a bounty is due. No Photon types; every number comes in as an argument (DominionConfig holds them), so tests use
    /// made-up ones. Times are the room's server clock in ms, an int that wraps: compare only as unchecked(a - b).
    /// </summary>
    public static class DominionRules
    {
        /// <summary>Whether a respawn uses the "capital under attack" spawn point. Not in Dominion (A21): those points lie outside the capital's
        /// healing circle, and the respawn shield already protects a player who spawns next to enemies.</summary>
        public static bool UsesCapitalUnderAttackSpawn(bool dominion, bool capitalUnderAttack) => !dominion && capitalUnderAttack;

        /// <summary>Does this room have health packs? 2v2 has none; 3v3v3 keeps them, and so does every Conquest room.</summary>
        public static bool HasHealthPacks(bool dominion, int teamCount) => !(dominion && teamCount == 2);

        /// <summary>May the health packs be built right now? Not while the room's mode is still unknown (the first frames of a new scene): a 2v2 room
        /// would get packs that then have to be taken away. Once the mode is known: HasHealthPacks.</summary>
        public static bool MayBuildHealthPacks(bool modeKnown, bool dominion, int teamCount) =>
            modeKnown && HasHealthPacks(dominion, teamCount);

        /// <summary>Do Dominion's own match rules (the fixed respawn wait, the spawn healing) apply right now? Only in a Dominion room once the match
        /// is live: the warm-up stays the free sandbox it is in Conquest (A22).</summary>
        public static bool RulesApply(bool dominionRoom, bool matchLive) => dominionRoom && matchLive;

        /// <summary>May a dead player come back? Not in a live Dominion match's sudden death, and not once the match is Over (nobody gets back up while
        /// the result shows). Everywhere else the ordinary respawn applies.</summary>
        public static bool RespawnAllowed(bool dominionLive, DominionStage stage) =>
            !(dominionLive && (stage == DominionStage.SuddenDeath || stage == DominionStage.Over));

        /// <summary>A player joining while sudden death is on is seated as a spectator when a spectator seat is free (they could only wait dead).</summary>
        public static bool LateJoinerPrefersSpectatorSeat(DominionStage stage) => stage == DominionStage.SuddenDeath;

        /// <summary>Does a player still count as in the game for the last-team rule (A3) and the overtime drop-out (A56)? A connected player always; a
        /// dropped one until the dropped grace has run out from the moment this client first saw the drop (so a quick reconnect never costs a team the
        /// match); a drop not timed yet counts as present (the grace starts now). Seconds are this client's clock.</summary>
        public static bool CountsAsPresent(bool isInactive, bool hasInactiveSince, float inactiveSinceSeconds, float nowSeconds, float graceSeconds) =>
            !(isInactive && hasInactiveSince && nowSeconds - inactiveSinceSeconds >= graceSeconds);

        /// <summary>The team with the single highest points, or -1 on a tie for first (or no points at all). A tied round counts for nobody, and
        /// 0-0 is a tie like any other.</summary>
        public static int RoundWinner(int[] points)
        {
            if (points == null || points.Length == 0) return -1;
            int best = 0;
            bool tied = false;
            for (int i = 1; i < points.Length; i++)
            {
                if (points[i] > points[best]) { best = i; tied = false; }
                else if (points[i] == points[best]) tied = true;
            }
            return tied ? -1 : best;
        }


        // ---------------------------------------------------------------- overtime (A50)

        /// <summary>What the round's clock running out decides: either the winners (one team, or none when overtime is off and the top is tied) or the
        /// teams that play overtime. Exactly one of the two is set.</summary>
        public struct BuzzerResult
        {
            public int[] Winners;
            public int[] OvertimeTeams;
        }

        /// <summary>Overtime exists only with both some time and a lead to reach: 0 seconds (or no lead) turns it off.</summary>
        public static bool OvertimeOn(float seconds, int leadPoints) => seconds > 0f && leadPoints > 0;

        /// <summary>Does the room's stage play for points: a round, or the overtime after it (zones, bounties and the centre keep paying there).</summary>
        public static bool IsRoundPlay(DominionStage stage) => stage == DominionStage.Round || stage == DominionStage.Overtime;

        /// <summary>The fight going on in <paramref name="from"/> is still the same one in <paramref name="to"/>: overtime carries a round on where
        /// everyone stands, while any other stage change heals, moves or ends it.</summary>
        public static bool SameFight(DominionStage from, DominionStage to) => from == to || (IsRoundPlay(from) && IsRoundPlay(to));

        /// <summary>The teams less than <paramref name="leadPoints"/> behind the best of <paramref name="teams"/> (a team exactly a lead behind is out).
        /// Alone in the list means that team is a lead ahead of everyone. Only the given teams count (a 2v2 room keeps team 2's slot at 0).</summary>
        public static int[] TeamsWithinLead(int[] points, int[] teams, int leadPoints)
        {
            var result = new List<int>();
            if (teams == null || teams.Length == 0) return result.ToArray();
            int lead = Math.Max(1, leadPoints);
            int top = int.MinValue;
            foreach (int t in teams) top = Math.Max(top, PointsOf(points, t));
            foreach (int t in teams)
                if (top - PointsOf(points, t) < lead) result.Add(t);
            result.Sort();
            return result.ToArray();
        }

        /// <summary>The overtime teams that still have anyone in the game (A56): a team with nobody left drops out of the overtime (it can neither win
        /// nor share the round) and the others carry on; a single team left has won. The count is the master's player count for the A3 last-team rule
        /// (a dropped player still counts for the dropped grace). Null counts (the master could not count) leave the teams as they were.</summary>
        public static int[] OvertimeTeamsPresent(int[] overtimeTeams, int[] playersPerTeam)
        {
            if (overtimeTeams == null || playersPerTeam == null) return overtimeTeams;
            var present = new List<int>();
            foreach (int team in overtimeTeams)
                if (team >= 0 && team < playersPerTeam.Length && playersPerTeam[team] > 0) present.Add(team);
            return present.ToArray();
        }

        /// <summary>The teams the round bar and the score bars show: every team of the match, and in overtime less a team with nobody left in the game.
        /// A team whose presence is not known (no count, or past the end of it) is shown, and so is every team when nobody was counted at all. The match's own array is handed back when nothing is hidden, so a per-frame call allocates nothing.</summary>
        public static int[] TeamsShownIn(DominionStage stage, int[] matchTeams, int[] playersPerTeam)
        {
            if (stage != DominionStage.Overtime || matchTeams == null || playersPerTeam == null) return matchTeams;
            var shown = new List<int>(matchTeams.Length);
            foreach (int team in matchTeams)
                if (team < 0 || team >= playersPerTeam.Length || playersPerTeam[team] > 0) shown.Add(team);
            return shown.Count == 0 || shown.Count == matchTeams.Length ? matchTeams : shown.ToArray();
        }

        /// <summary>Has a team dropped out of the running overtime: two or more teams are still present and fewer than the stored list. The master then
        /// writes the narrowed list, so a rejoin of the dropped team cannot bring it back. One team left has won and none left waits for the clock, so
        /// neither is a list worth writing.</summary>
        public static bool OvertimeNeedsNarrowing(int[] stored, int[] present) =>
            stored != null && present != null && present.Length >= 2 && present.Length < stored.Length;

        /// <summary>The overtime team that is <paramref name="leadPoints"/> or more ahead of every OTHER overtime team, or -1. A team that dropped out
        /// of the list (nobody left in the game) neither wins here nor stops anyone from winning.</summary>
        public static int OvertimeLeader(int[] points, int[] overtimeTeams, int leadPoints)
        {
            if (overtimeTeams == null || overtimeTeams.Length < 2) return -1;
            int lead = Math.Max(1, leadPoints);
            foreach (int candidate in overtimeTeams)
            {
                bool ahead = true;
                foreach (int other in overtimeTeams)
                    if (other != candidate && PointsOf(points, candidate) - PointsOf(points, other) < lead) { ahead = false; break; }
                if (ahead) return candidate;
            }
            return -1;
        }

        /// <summary>True when every team of the match is on 0 points (a team outside the match, such as the unused third slot of a 2v2 room, is not looked at).</summary>
        public static bool NobodyScored(int[] points, int[] teamsInMatch)
        {
            if (teamsInMatch == null) return false;
            foreach (int team in teamsInMatch)
                if (PointsOf(points, team) != 0) return false;
            return true;
        }

        /// <summary>The clock ran out on a round: a team a lead ahead of every other team wins it; otherwise, when the top teams are within the lead,
        /// every team of the match plays overtime (the far-behind ones too: they can still score).
        /// With overtime off the old rule applies: the single top team wins, a tie for first counts for nobody (empty winners). A round in which every
        /// team of the match has 0 points counts for nobody either, overtime or not.</summary>
        public static BuzzerResult AtBuzzer(int[] points, int[] teamsInMatch, int leadPoints, bool overtimeOn)
        {
            if (teamsInMatch == null) return new BuzzerResult { Winners = new int[0] };
            if (NobodyScored(points, teamsInMatch)) return new BuzzerResult { Winners = new int[0] };
            if (!overtimeOn)
            {
                int winner = RoundWinner(points);
                return new BuzzerResult { Winners = winner >= 0 ? new[] { winner } : new int[0] };
            }
            int[] close = TeamsWithinLead(points, teamsInMatch, leadPoints);
            if (close.Length == 1) return new BuzzerResult { Winners = close };
            int[] all = (int[])teamsInMatch.Clone();
            Array.Sort(all);
            return new BuzzerResult { OvertimeTeams = all };
        }

        /// <summary>The overtime's minute ran out: a team a lead ahead of every other team in the overtime wins; else every team within the lead of the
        /// top shares the round (a team still a lead or more behind gets nothing).</summary>
        public static int[] AtOvertimeEnd(int[] points, int[] overtimeTeams, int leadPoints)
        {
            int leader = OvertimeLeader(points, overtimeTeams, leadPoints);
            return leader >= 0 ? new[] { leader } : TeamsWithinLead(points, overtimeTeams, leadPoints);
        }

        /// <summary>The round wins after a round: a copy of <paramref name="wins"/> with one more for each round winner (a shared round has several).</summary>
        public static int[] WinsAfterRound(int[] wins, int[] roundWinners)
        {
            var result = new int[Math.Max(DominionKeys.TeamSlots, wins != null ? wins.Length : 0)];
            if (wins != null) Array.Copy(wins, result, wins.Length);
            if (roundWinners != null)
                foreach (int team in roundWinners)
                    if (team >= 0 && team < result.Length) result[team]++;
            return result;
        }

        /// <summary>A shared round never hands out the match (A65): when it would give any sharing team its match-winning round win, the sharing teams
        /// (lowest first) play sudden death for that round instead and nobody's wins go up yet. Null when the round is won by one team, or shared
        /// with nobody reaching the target (a win each). <paramref name="wins"/> are the wins before the round.</summary>
        public static int[] SharedRoundGoesToSuddenDeath(int[] wins, int[] roundWinners, int roundsToWin)
        {
            if (roundWinners == null || roundWinners.Length < 2) return null;
            foreach (int team in roundWinners)
            {
                if (WinsOf(wins, team) + 1 < roundsToWin) continue;
                int[] sharing = (int[])roundWinners.Clone();
                Array.Sort(sharing);
                return sharing;
            }
            return null;
        }

        private static int PointsOf(int[] points, int team) => points != null && team >= 0 && team < points.Length ? points[team] : 0;

        /// <summary>The team with at least roundsToWin round wins, else -1 (also for two or more there together, which a shared round can no longer make:
        /// SharedRoundGoesToSuddenDeath sends that round to sudden death first).</summary>
        public static int MatchWinner(int[] wins, int roundsToWin)
        {
            if (wins == null) return -1;
            int found = -1;
            for (int i = 0; i < wins.Length; i++)
            {
                if (wins[i] < roundsToWin) continue;
                if (found >= 0) return -1;
                found = i;
            }
            return found;
        }

        /// <summary>The teams in the match tied for the most round wins, lowest first (2v2 1-1: both; 3v3v3 1-1-1: all three; 1-1-0: the two).
        /// A single leader comes back alone; AfterRound turns that into a match win rather than sudden death.</summary>
        public static int[] SuddenDeathTeams(int[] wins, int[] teamsInMatch)
        {
            var result = new List<int>();
            if (wins == null || teamsInMatch == null || teamsInMatch.Length == 0) return result.ToArray();
            int most = int.MinValue;
            foreach (int t in teamsInMatch)
                most = Math.Max(most, WinsOf(wins, t));
            foreach (int t in teamsInMatch)
                if (WinsOf(wins, t) == most) result.Add(t);
            result.Sort();
            return result.ToArray();
        }

        /// <summary>Who plays the current sudden death: the teams the room names (dSdT, narrowed by every replay, A33), else, for a room that has
        /// none, the teams level on round wins. An empty stored list reads as none written.</summary>
        public static int[] TeamsPlayingSuddenDeath(int[] stored, int[] wins, int[] teamsInMatch) =>
            stored != null && stored.Length > 0 ? stored : SuddenDeathTeams(wins, teamsInMatch);

        private static int WinsOf(int[] wins, int team) => wins != null && team >= 0 && team < wins.Length ? wins[team] : 0;

        /// <summary>What comes after round <paramref name="round"/> (1-based), with <paramref name="wins"/> already counting that round. Someone on
        /// roundsToWin: Over, they win (round 3 is not played after 2-0). Rounds left: a Break. After the last round with nobody there: the teams tied for the most round wins go to sudden death, but a single leader on round
        /// wins (1-0-0 after two tied rounds) simply wins the match (A7): sudden death is only for teams that are level.</summary>
        public static RoundOutcome AfterRound(int round, int[] wins, int roundsToWin, int maxRounds, int[] teamsInMatch)
        {
            int winner = MatchWinner(wins, roundsToWin);
            if (winner >= 0)
                return new RoundOutcome { Next = DominionStage.Over, Winner = winner };
            if (round < maxRounds)
                return new RoundOutcome { Next = DominionStage.Break, Winner = -1 };
            int[] level = SuddenDeathTeams(wins, teamsInMatch);
            if (level.Length == 1)
                return new RoundOutcome { Next = DominionStage.Over, Winner = level[0] };
            return new RoundOutcome { Next = DominionStage.SuddenDeath, Winner = -1, SuddenDeathTeams = level };
        }

        /// <summary>Points <paramref name="team"/> earns this one second: for each zone it owns, the table entry of the zone's tier
        /// (pointsPerTier[tier - 1]). Spawn zones, Tier 1 (the capitals) and Tier 4 (the centre) never pay here whatever the table says: camping your
        /// own spawn earns nothing, and the centre pays in lumps instead (NextCentrePayoutMs).</summary>
        public static int PointsThisTick(int[] zoneOwner, int[] zoneTier, bool[] isSpawnZone, int team, int[] pointsPerTier)
        {
            if (zoneOwner == null || zoneTier == null || pointsPerTier == null) return 0;
            int total = 0;
            for (int z = 0; z < zoneOwner.Length && z < zoneTier.Length; z++)
            {
                if (zoneOwner[z] != team) continue;
                if (isSpawnZone != null && z < isSpawnZone.Length && isSpawnZone[z]) continue;
                int tier = zoneTier[z];
                if (tier == CentreTier || tier == CapitalTier || tier < 1 || tier > pointsPerTier.Length) continue;
                total += Math.Max(0, pointsPerTier[tier - 1]);
            }
            return total;
        }

        /// <summary>The Tier 4 zone: the centre.</summary>
        public const int CentreTier = 4;

        /// <summary>Tier 1: the capitals. They never pay per tick whatever the table says.</summary>
        public const int CapitalTier = 1;

        /// <summary>PointsThisTick for every team 0..teamCount-1.</summary>
        public static int[] PointsThisTickAll(int[] zoneOwner, int[] zoneTier, bool[] isSpawnZone, int teamCount, int[] pointsPerTier)
        {
            var all = new int[Math.Max(0, teamCount)];
            for (int t = 0; t < all.Length; t++)
                all[t] = PointsThisTick(zoneOwner, zoneTier, isSpawnZone, t, pointsPerTier);
            return all;
        }

        /// <summary>The first payout time strictly after <paramref name="nowMs"/>: the first at roundStart + firstDelay, then every interval.
        /// (An interval under 1 ms is treated as 1 so the answer always moves forward.)</summary>
        public static int NextCentrePayoutMs(int roundStartMs, int nowMs, int firstDelayMs, int intervalMs)
        {
            int first = unchecked(roundStartMs + firstDelayMs);
            int sinceFirst = unchecked(nowMs - first);
            if (sinceFirst < 0) return first;
            int interval = Math.Max(1, intervalMs);
            long steps = (long)sinceFirst / interval + 1;
            return unchecked(first + (int)(steps * interval));
        }

        /// <summary>True from the payout time on (wrap-safe).</summary>
        public static bool CentrePayoutDue(int payoutMs, int nowMs) => unchecked(nowMs - payoutMs) >= 0;

        /// <summary>The team a centre payout goes to: whoever holds the centre at that moment, or -1 (nobody holding = nobody paid).</summary>
        public static int CentrePayoutTeam(int centreOwner) => centreOwner >= 0 ? centreOwner : -1;

        /// <summary>A zone's bounty is due when it is captured by a different team than the one that held it, after that hold lasted at least holdMs.
        /// It reads what the room stores: a zone always goes neutral before it is captured, and TerritorySnapshot.WithNeutral keeps the finished hold
        /// (LastOwnerOf / LastHeldMs), so the arguments are those two, not a "held since" time. Wraps BountyRule (Conquest's) rather than repeating it.</summary>
        public static bool BountyDue(int lastHeldMs, int holdMs, int lastOwner, int newOwner) =>
            BountyRule.PayoutOnCapture(newOwner, lastOwner, lastHeldMs, 1, holdMs) > 0;

        /// <summary>The server time a stage that started at startMs and lasts <paramref name="seconds"/> ends (wrap-safe).</summary>
        public static int StageEndMs(int startMs, float seconds) => unchecked(startMs + (int)Math.Round(seconds * 1000f));

        /// <summary>Seconds from nowMs until targetMs on the server clock (wrap-safe). 0 when there is no target (0), when the clock has not synced
        /// (nowMs 0), or when the target has passed.</summary>
        public static float SecondsUntil(int targetMs, int nowMs)
        {
            if (targetMs == 0 || nowMs == 0) return 0f;
            int remaining = unchecked(targetMs - nowMs);
            return remaining <= 0 ? 0f : remaining / 1000f;
        }
    }
}
