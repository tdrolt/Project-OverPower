using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using Overpower.Data;
using Overpower.Match;
using Overpower.Net;

namespace Overpower.Dominion
{
    /// <summary>
    /// The master's side of the round's numbers (zones captured, kills, deaths per team): counted while points run, published with the round's
    /// end as dHstat so every client puts the teams in the same places (DominionItemPoints). Kills and deaths come from the "sb" each player
    /// already publishes. A new master starts counting the round it finds from then on.
    /// </summary>
    public sealed partial class DominionDirector
    {
        private const float TallyLookSeconds = 0.25f;

        private readonly DominionRoundTally roundTally = new DominionRoundTally();
        private float nextTallyAt;

        /// <summary>Master, every frame: begins the tally when a round's points start to run, and while the round or its overtime is on reads each
        /// player's board numbers a few times a second. Sudden death is not counted (the round's numbers are fixed when it begins).</summary>
        private void RunRoundTally()
        {
            DominionRoomState room = DominionRoomState.Read(PhotonNetwork.CurrentRoom.CustomProperties);
            if (!DominionPointsRules.PointsRun(room)) return;
            if (roundTally.Round != room.Round) roundTally.Begin(room.Round);
            if (UnityEngine.Time.unscaledTime < nextTallyAt) return;
            nextTallyAt = UnityEngine.Time.unscaledTime + TallyLookSeconds;
            foreach (KeyValuePair<int, Player> pair in PhotonNetwork.CurrentRoom.Players)
            {
                if (!Teams.TryGetPlayingTeam(pair.Value, out int team)) continue;
                if (!pair.Value.CustomProperties.TryGetValue(ScoreboardRules.Key, out object raw) || !(raw is int[] board) || board.Length < ScoreboardRules.ValueLength) continue;
                roundTally.Observe(pair.Key, team, board[ScoreboardRules.KillsIndex], board[ScoreboardRules.DeathsIndex]);
            }
        }

        /// <summary>The round's numbers for the write that ends it; null when no tally was started for this round (the write then carries zeros).</summary>
        private DominionRoundStats RoundStatsFor(DominionRoomState room) => roundTally.Round == room.Round && room.Round > 0 ? roundTally.Snapshot() : null;

        private void NoteCaptureForRound(DominionRoomState room, int newOwner)
        {
            if (!DominionPointsRules.PointsRun(room)) return;
            if (roundTally.Round != room.Round) roundTally.Begin(room.Round);
            roundTally.NoteCapture(newOwner);
        }

        // ---------------------------------------------------------------- every client: the item points

        /// <summary>The item points the local player has had by this round (the shop's round: the one coming up in a break): the catalogue's tables
        /// and the places the room recorded for the player's team. 0 for a spectator.</summary>
        public int ItemPointsEarned(ItemCatalogue catalogue, int round)
        {
            if (catalogue == null || !PhotonNetwork.InRoom || !Teams.TryGetPlayingTeam(PhotonNetwork.LocalPlayer, out int team)) return 0;
            DominionRoomState room = RoomState;
            // The shop asks every frame: the answer is kept while nothing it was worked out from has changed (the room's arrays are replaced when they change).
            if (earnedCatalogue != catalogue || earnedRound != round || earnedTeam != team || !ReferenceEquals(earnedHistory, room.History)
                || !ReferenceEquals(earnedStats, room.HistoryStats) || !ReferenceEquals(earnedWinners, room.HistoryWinners))
            {
                earned = DominionItemPoints.EarnedFor(room, round, team, TeamsForPlaces(), catalogue.PointsBeforeRound, catalogue.ComebackByPlace, catalogue.ItemPointCap);
                earnedCatalogue = catalogue; earnedRound = round; earnedTeam = team;
                earnedHistory = room.History; earnedStats = room.HistoryStats; earnedWinners = room.HistoryWinners;
            }
            return earned;
        }

        private ItemCatalogue earnedCatalogue;
        private int earnedRound, earnedTeam, earned;
        private int[] earnedHistory, earnedStats, earnedWinners;

        /// <summary>What the break before this round gave the local player's team (place, base, comeback); all zeros for a spectator.</summary>
        public ItemPointsGain ItemPointsGained(ItemCatalogue catalogue, DominionRoomState room, int round)
        {
            if (catalogue == null || !PhotonNetwork.InRoom || !Teams.TryGetPlayingTeam(PhotonNetwork.LocalPlayer, out int team)) return default;
            return DominionItemPoints.GainBefore(room, round, team, TeamsForPlaces(), catalogue.PointsBeforeRound, catalogue.ComebackByPlace, catalogue.ItemPointCap);
        }

        private static int[] TeamsForPlaces()
        {
            MatchDirector match = MatchDirector.Instance;
            return match != null && match.TeamsInMatch != null && match.TeamsInMatch.Length > 0 ? match.TeamsInMatch : DominionMode.TeamsOfCurrentRoom();
        }
    }
}
