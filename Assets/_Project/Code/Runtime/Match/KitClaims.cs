using System.Collections.Generic;
using Overpower.Data;
using Overpower.Net;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Overpower.Match
{
    /// <summary>
    /// The Photon wiring around KitRules: reads the kit claims from the room and sends the local player's own claims as check-and-set
    /// Room Property writes (no RPC). Every client acts on the echo, never on the send: PlayerLoadout applies a kit when the room says the
    /// player holds it. The host claims for its bots the same way (TryClaimForBot), after the humans have picked.
    /// </summary>
    public static class KitClaims
    {
        private static readonly List<KeyValuePair<string, int>> staleScratch = new List<KeyValuePair<string, int>>();

        /// <summary>The kit this player holds on their team right now, or KitRules.NoKit.</summary>
        public static int KitOf(Player player)
        {
            if (!PhotonNetwork.InRoom || player == null || !Teams.TryGetPlayingTeam(player, out int team))
                return KitRules.NoKit;
            return KitRules.KitOf(PhotonNetwork.CurrentRoom.CustomProperties, team, player.ActorNumber);
        }

        public static KitDefinition KitDefinitionOf(Player player, KitCatalogue catalogue) =>
            catalogue != null ? catalogue.Resolve(KitOf(player)) : null;

        /// <summary>The actor holding a kit on a team, or KitRules.NoActor.</summary>
        public static int TakerOf(int team, int kitId) =>
            PhotonNetwork.InRoom ? KitRules.TakerOf(PhotonNetwork.CurrentRoom.CustomProperties, team, kitId) : KitRules.NoActor;

        private static bool Live => MatchDirector.Instance != null && MatchDirector.Instance.IsLive;

        /// <summary>The local player asks for a kit. False when the rules refuse it here; true only means the claim was sent, and the
        /// room's echo decides (a teammate's claim that lands first wins).</summary>
        public static bool TryPick(KitCatalogue catalogue, int kitId)
        {
            Player me = PhotonNetwork.LocalPlayer;
            KitDefinition kit = catalogue != null ? catalogue.Resolve(kitId) : null;
            if (!PhotonNetwork.InRoom || kit == null || !Teams.TryGetPlayingTeam(me, out int team))
                return false;
            Hashtable room = PhotonNetwork.CurrentRoom.CustomProperties;
            int current = KitRules.KitOf(room, team, me.ActorNumber);
            if (!KitRules.CanClaim(Live, current, kitId, kit.Playable, KitRules.TakerOf(room, team, kitId), me.ActorNumber))
                return false;
            return Send(team, me.ActorNumber, current, kitId);
        }

        /// <summary>The local player, still without a kit, takes the first free playable kit in build order. False when there is none
        /// (every kit taken, or none playable yet: the player keeps the old starting loadout).</summary>
        public static bool TryAutoPick(KitCatalogue catalogue)
        {
            Player me = PhotonNetwork.LocalPlayer;
            if (!PhotonNetwork.InRoom || catalogue == null || !Teams.TryGetPlayingTeam(me, out int team))
                return false;
            Hashtable room = PhotonNetwork.CurrentRoom.CustomProperties;
            if (KitRules.KitOf(room, team, me.ActorNumber) != KitRules.NoKit)
                return false;
            catalogue.BuildOrder(out IReadOnlyList<int> ids, out IReadOnlyList<bool> playable);
            int kitId = KitRules.FirstFree(ids, playable, room, team);
            return kitId != KitRules.NoKit && Send(team, me.ActorNumber, KitRules.NoKit, kitId);
        }

        /// <summary>The host claims a kit for one of its bots, under the same rules and check-and-set as a player's own pick (a human's claim
        /// that lands first wins). True only means the claim was sent.</summary>
        public static bool TryClaimForBot(KitCatalogue catalogue, BotPlayer bot, int kitId)
        {
            KitDefinition kit = catalogue != null ? catalogue.Resolve(kitId) : null;
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient || bot == null || kit == null || !Teams.TryGetPlayingTeam(bot, out int team))
                return false;
            Hashtable room = PhotonNetwork.CurrentRoom.CustomProperties;
            int current = KitRules.KitOf(room, team, bot.ActorNumber);
            if (!KitRules.CanClaim(Live, current, kitId, kit.Playable, KitRules.TakerOf(room, team, kitId), bot.ActorNumber))
                return false;
            return Send(team, bot.ActorNumber, current, kitId);
        }

        private static bool Send(int team, int actor, int oldKit, int newKit)
        {
            var props = new Hashtable();
            var expected = new Hashtable();
            if (!KitRules.ClaimWrite(team, actor, oldKit, newKit, props, expected))
                return false;
            UnityEngine.Debug.Log($"[KIT] actor {actor} team {team} asks for kit {newKit} (held {oldKit})");
            return PhotonNetwork.CurrentRoom.SetCustomProperties(props, expected);
        }

        /// <summary>Master: clears claims whose taker left for good, moved to another team or became a spectator, so the kit is free
        /// again. A dropped player waiting to rejoin is still in the room and keeps theirs. Check-and-set on the taker, so a claim
        /// that changed meanwhile is left alone.</summary>
        public static void MasterSweep()
        {
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient)
                return;
            Room room = PhotonNetwork.CurrentRoom;
            staleScratch.Clear();
            foreach (System.Collections.DictionaryEntry pair in room.CustomProperties)
            {
                if (!(pair.Value is int actor) || !KitRules.TryParseClaimKey(pair.Key, out int keyTeam, out _))
                    continue;
                Player taker = room.GetPlayer(actor);
                bool inRoom = taker != null;
                bool spectator = inRoom && Teams.IsSpectator(taker);
                int takerTeam = -1;
                bool teamKnown = inRoom && Teams.TryGetTeam(taker, out takerTeam);
                if (KitRules.IsStale(keyTeam, inRoom, spectator, teamKnown, takerTeam))
                    staleScratch.Add(new KeyValuePair<string, int>((string)pair.Key, actor));
            }
            foreach (KeyValuePair<string, int> stale in staleScratch)
            {
                PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { stale.Key, null } }, new Hashtable { { stale.Key, stale.Value } });
                UnityEngine.Debug.Log($"[KIT] master freed {stale.Key} (actor {stale.Value} left, moved team or watches)");
            }
        }
    }
}
