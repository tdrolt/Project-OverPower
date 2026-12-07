using System.Collections.Generic;

namespace Overpower.Match
{
    /// <summary>How one kit reads on the kit screen for the player looking at it.</summary>
    public enum KitCardState { Free, Mine, TakenByTeammate, Coming }

    /// <summary>
    /// The kit pick, as pure rules. A claim is a Room Property per team and kit ("kit{team}_{kit}" = the taker's actor number), so
    /// "a team cannot have the same kit twice" is the room's own check-and-set: a claim expects its key empty, a swap also expects
    /// the player's old key to still hold them, so two teammates clicking the same kit at once both send and only the first the
    /// server applies lands. Other teams use other keys and may hold the same kit. KitClaims is the Photon wiring around this.
    /// </summary>
    public static class KitRules
    {
        public const int NoKit = -1;
        public const int NoActor = -1;
        public const string KeyPrefix = "kit";

        public static string ClaimKey(int team, int kitId) => KeyPrefix + team + "_" + kitId;

        public static bool TryParseClaimKey(object key, out int team, out int kitId)
        {
            team = kitId = -1;
            if (!(key is string text) || !text.StartsWith(KeyPrefix, System.StringComparison.Ordinal)) return false;
            int split = text.IndexOf('_', KeyPrefix.Length);
            if (split < 0) return false;
            return int.TryParse(text.Substring(KeyPrefix.Length, split - KeyPrefix.Length), out team)
                   && int.TryParse(text.Substring(split + 1), out kitId);
        }

        /// <summary>The actor holding this kit on this team, or NoActor.</summary>
        public static int TakerOf(IDictionary<object, object> room, int team, int kitId) =>
            room != null && room.TryGetValue(ClaimKey(team, kitId), out object raw) && raw is int actor ? actor : NoActor;

        /// <summary>The kit this actor holds on this team, or NoKit.</summary>
        public static int KitOf(IDictionary<object, object> room, int team, int actor)
        {
            if (room == null) return NoKit;
            foreach (KeyValuePair<object, object> pair in room)
                if (pair.Value is int holder && holder == actor && TryParseClaimKey(pair.Key, out int keyTeam, out int kitId) && keyTeam == team)
                    return kitId;
            return NoKit;
        }

        public static KitCardState CardState(bool playable, int taker, int me)
        {
            if (!playable) return KitCardState.Coming;
            if (taker == NoActor) return KitCardState.Free;
            return taker == me ? KitCardState.Mine : KitCardState.TakenByTeammate;
        }

        /// <summary>Picks are free until the match is live; once live only a player without a kit (a late joiner) may pick.</summary>
        public static bool MayChoose(bool live, bool hasKit) => !live || !hasKit;

        public static bool CanClaim(bool live, int currentKit, int wantedKit, bool playable, int taker, int me) =>
            MayChoose(live, currentKit != NoKit) && wantedKit != currentKit && CardState(playable, taker, me) == KitCardState.Free;

        /// <summary>Fills the write and its expected values for moving from oldKit to newKit. False when there is nothing to send.</summary>
        public static bool ClaimWrite(int team, int actor, int oldKit, int newKit,
            IDictionary<object, object> props, IDictionary<object, object> expected)
        {
            if (newKit == oldKit || newKit == NoKit) return false;
            string newKey = ClaimKey(team, newKit);
            props[newKey] = actor;
            expected[newKey] = null;
            if (oldKit != NoKit)
            {
                string oldKey = ClaimKey(team, oldKit);
                props[oldKey] = null;
                expected[oldKey] = actor;
            }
            return true;
        }

        /// <summary>The first playable kit in build order that nobody on the team holds, or NoKit.</summary>
        public static int FirstFree(IReadOnlyList<int> kitIdsInBuildOrder, IReadOnlyList<bool> playable,
            IDictionary<object, object> room, int team)
        {
            for (int i = 0; i < kitIdsInBuildOrder.Count; i++)
                if (i < playable.Count && playable[i] && TakerOf(room, team, kitIdsInBuildOrder[i]) == NoActor)
                    return kitIdsInBuildOrder[i];
            return NoKit;
        }

        /// <summary>A claim the master clears: its taker left the room for good, sits on another team now, or watches.</summary>
        public static bool IsStale(int keyTeam, bool takerInRoom, bool takerSpectator, bool takerTeamKnown, int takerTeam)
        {
            if (!takerInRoom || takerSpectator) return true;
            return takerTeamKnown && takerTeam != keyTeam;
        }

        /// <summary>When a player still without a kit gets the first free one.</summary>
        public static bool AutoPickDue(bool teamPlayer, bool hasKit, StartState state, bool countdownReached, bool sawCountdown,
            float secondsLiveWithoutKit, float pickSeconds)
        {
            if (!teamPlayer || hasKit) return false;
            switch (state)
            {
                case StartState.CountingDown: return countdownReached;
                case StartState.Live: return sawCountdown || secondsLiveWithoutKit >= pickSeconds;
                default: return false;
            }
        }

        /// <summary>The host-start countdown's length: the pick seconds in the kit version, the old match-start countdown otherwise.</summary>
        public static float CountdownSeconds(bool kitVersion, float pickSeconds, float matchStartSeconds) =>
            kitVersion ? System.Math.Max(0f, pickSeconds) : matchStartSeconds;

        /// <summary>The last seconds of the pick count tick.</summary>
        public static bool Ticks(int secondsShown, int tickSeconds) => secondsShown > 0 && secondsShown <= tickSeconds;

        /// <summary>The kit version sells armour (and later items) only: no weapon tree, no ability cards.</summary>
        public static bool ShopSellsGunsAndAbilities(bool kitVersion) => !kitVersion;
    }
}
