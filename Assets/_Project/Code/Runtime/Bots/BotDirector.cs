using System.Collections.Generic;
using Overpower.Abilities;
using Overpower.Data;
using Overpower.Dominion;
using Overpower.Match;
using Overpower.Net;
using Overpower.Vision;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace Overpower.Bots
{
    /// <summary>
    /// The host's side of the bots: once the room's scene is up and the room has bots, it builds the walkable maps (BotNavMesh) and gives
    /// every bot body this client controls a BotBrain and a scoreboard publisher. It rebuilds the maps when the arena changes shape (the
    /// shrink). It also keeps what every brain shares: the list of brains, the Heal Zones standing now and, in the kit version, each bot's
    /// role and lanes (BotKitRules), and it claims each bot's kit once the humans have picked. On any other client, and on a host with no
    /// bots, it does nothing. Added by RoomManager.
    /// </summary>
    public sealed class BotDirector : MonoBehaviour
    {
        // The body's half width when the player prefab cannot be read: what the capsule measures.
        private const float FallbackBodyRadius = 0.7f;
        // The Heal Zones are looked up at most this often, for every bot at once.
        private const float HealZoneLookupSeconds = 0.5f;

        private RoomManager roomManager;
        private BotConfig config;
        private GameplayConfig gameplay;
        private VisionConfig vision;

        private readonly BotNavMesh navMesh = new BotNavMesh();
        private readonly List<PhotonView> bodies = new List<PhotonView>();
        private readonly List<BotBrain> brains = new List<BotBrain>();
        private readonly List<AoeZone> healZones = new List<AoeZone>();
        private float healZonesReadAt = -99f;
        private int builtForCut = int.MinValue;
        private float rebuildAt = -1f;
        private float nextCheckAt;
        // When the match went live, for the bots' kit claims; -1 while it is not live.
        private float liveSince = -1f;
        // A sent claim waits for the room's echo this long before the bot asks again.
        private const float ClaimEchoSeconds = 2f;
        private readonly Dictionary<int, float> claimSentAt = new Dictionary<int, float>();
        private readonly List<int> teamBots = new List<int>();
        private readonly List<int> laneScratch = new List<int>();
        private readonly List<int> kitOrder = new List<int>();
        private readonly List<bool> kitPlayable = new List<bool>();
        private readonly List<int> preference = new List<int>();
        private readonly HashSet<int> takenScratch = new HashSet<int>();
        private readonly List<(int Actor, int Team)> claimers = new List<(int, int)>();

        public BotNavMesh NavMesh => navMesh;
        public BotConfig Config => config;
        public GameplayConfig Gameplay => gameplay;
        public RoomManager Room => roomManager;
        /// <summary>Every bot brain on this host (a destroyed body's brain leaves the list).</summary>
        public IReadOnlyList<BotBrain> Brains => brains;

        public static BotDirector Instance { get; private set; }

        public void Init(RoomManager manager, BotConfig botConfig, GameplayConfig gameplayConfig, VisionConfig visionConfig)
        {
            roomManager = manager;
            config = botConfig;
            gameplay = gameplayConfig;
            vision = visionConfig;
        }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private void OnDestroy() => navMesh.Dispose();

        /// <summary>The Heal Zones standing now (a destroyed one reads as null until the next look).</summary>
        public IReadOnlyList<AoeZone> HealZones()
        {
            if (Time.time - healZonesReadAt >= HealZoneLookupSeconds)
            {
                healZonesReadAt = Time.time;
                healZones.Clear();
                healZones.AddRange(FindObjectsByType<AoeZone>(FindObjectsSortMode.None));
            }
            return healZones;
        }

        public void Forget(BotBrain brain) => brains.Remove(brain);

        private void Update()
        {
            navMesh.Tick();
            if (Time.unscaledTime < nextCheckAt) return;
            nextCheckAt = Time.unscaledTime + 0.25f;
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient || roomManager == null || !roomManager.RoomSceneIsLoaded || config == null) return;
            if (!RoomHasBots()) return;

            int cut = MatchDirector.Instance != null ? MatchDirector.Instance.CutTeam : -1;
            if (cut != builtForCut)
            {
                // The shrink's wall goes up when the cut happens: the map is read again a moment later, once it stands.
                rebuildAt = builtForCut == int.MinValue ? Time.unscaledTime : Time.unscaledTime + 1f;
                builtForCut = cut;
            }
            if (rebuildAt >= 0f && Time.unscaledTime >= rebuildAt)
            {
                rebuildAt = -1f;
                ConfigureSight();
                navMesh.Build(config, BodyRadius());
            }

            foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
            {
                if (!(player is BotPlayer bot)) continue;
                PhotonView body = PlayerLookup.GetPhotonViewFor(bot.ActorNumber);
                if (body == null || !body.IsMine || body.GetComponent<BotBrain>() != null) continue;
                body.GetComponent<PlayerInputRouter>()?.BeginBotDrive();
                if (gameplay != null) ScoreboardPublisher.Create(body.gameObject, gameplay);
                BotBrain brain = body.gameObject.AddComponent<BotBrain>();
                brain.Init(this, bot);
                brains.Add(brain);
                Debug.Log($"[BOTS] {bot.NickName} ({bot.ActorNumber}) is playing build {bot.Build}");
            }
            ClaimKits();
        }

        // ---- the kit version: roles, lanes, kits ----

        /// <summary>The bot's role in its team (BotKitRules.RoleFor, by its place among the team's bots) and which of laneCount lanes it holds (-1 for none).</summary>
        public BotRole RoleOf(int actor, int team, int laneCount, out int lane)
        {
            teamBots.Clear();
            foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
                if (player is BotPlayer && Teams.TryGetPlayingTeam(player, out int t) && t == team) teamBots.Add(player.ActorNumber);
            teamBots.Sort();
            int index = teamBots.IndexOf(actor);
            bool centre = ModeHasCentre();
            lane = BotKitRules.LaneFor(index, laneCount, centre);
            return BotKitRules.RoleFor(index, laneCount, centre);
        }

        /// <summary>A team's lanes, lowest zone first: in Conquest the two Tier III zones next to its own Tier II (its capital's
        /// neighbour), in Dominion every zone a team may take but the centre. ownTierTwo is that Tier II in Conquest, else -1.</summary>
        public void LanesOf(int team, List<int> into, out int ownTierTwo)
        {
            into.Clear();
            ownTierTwo = -1;
            BuildingManager zones = BuildingManager.Instance;
            if (zones == null || zones.Map == null) return;
            if (DominionMode.IsActive())
            {
                int centre = DominionDirector.Instance != null ? DominionDirector.Instance.CentreZone : -1;
                for (int z = 0; z < zones.ZoneCount; z++)
                    if (z != centre && zones.IsCapturableZone(z) && !zones.IsSpawnZone(z)) into.Add(z);
                return;
            }
            for (int z = 0; z < zones.ZoneCount && ownTierTwo < 0; z++)
            {
                if (zones.Map.CapitalTeamOf(z) != team) continue;
                IReadOnlyList<int> next = zones.Map.AdjacentTo(z);
                for (int i = 0; i < next.Count; i++)
                    if (zones.BaseTierOf(next[i]) == 2) { ownTierTwo = next[i]; break; }
            }
            if (ownTierTwo < 0) return;
            IReadOnlyList<int> lanes = zones.Map.AdjacentTo(ownTierTwo);
            for (int i = 0; i < lanes.Count; i++)
                if (zones.BaseTierOf(lanes[i]) == 3) into.Add(lanes[i]);
            into.Sort();
        }

        public static bool ModeHasCentre()
        {
            if (DominionMode.IsActive()) return DominionDirector.Instance != null && DominionDirector.Instance.CentreZone >= 0;
            BuildingManager zones = BuildingManager.Instance;
            if (zones == null) return false;
            for (int z = 0; z < zones.ZoneCount; z++)
                if (zones.BaseTierOf(z) == DominionRules.CentreTier) return true;
            return false;
        }

        /// <summary>The kit version: each bot without a kit claims one by its role's liking (BotKitRules.PickKit), once BotKitRules.MayClaim
        /// says the humans have had their pick.</summary>
        private void ClaimKits()
        {
            KitCatalogue catalogue = gameplay != null ? gameplay.Kits : null;
            MatchDirector match = MatchDirector.Instance;
            bool live = match != null && match.IsLive;
            if (!live)
            {
                liveSince = -1f;
                claimSentAt.Clear();
                return;
            }
            if (liveSince < 0f) liveSince = Time.unscaledTime;
            if (catalogue == null) return;

            catalogue.BuildOrder(out IReadOnlyList<int> ids, out IReadOnlyList<bool> playable);
            kitOrder.Clear();
            kitOrder.AddRange(ids);
            kitPlayable.Clear();
            kitPlayable.AddRange(playable);
            claimers.Clear();
            foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
                if (player is BotPlayer && Teams.TryGetPlayingTeam(player, out int t)) claimers.Add((player.ActorNumber, t));
            foreach (int actor in BotKitRules.ClaimOrder(claimers))
            {
                if (!(PhotonNetwork.CurrentRoom.GetPlayer(actor) is BotPlayer bot) || !Teams.TryGetPlayingTeam(bot, out int team)) continue;
                bool hasKit = KitClaims.KitOf(bot) != KitRules.NoKit;
                if (!BotKitRules.MayClaim(true, live, hasKit, Time.unscaledTime - liveSince, config.KitClaimDelaySeconds, EveryHumanHasKit(team))) continue;
                if (claimSentAt.TryGetValue(bot.ActorNumber, out float sent) && Time.unscaledTime - sent < ClaimEchoSeconds) continue;

                LanesOf(team, laneScratch, out _);
                BotRole role = RoleOf(bot.ActorNumber, team, laneScratch.Count, out _);
                preference.Clear();
                KitDefinition[] liked = role == BotRole.Roamer ? config.RoamerKits : config.LanerKits;
                if (liked != null)
                    foreach (KitDefinition kit in liked)
                        if (kit != null) preference.Add(kit.Id);
                takenScratch.Clear();
                foreach (int id in kitOrder)
                    if (KitClaims.TakerOf(team, id) != KitRules.NoActor) takenScratch.Add(id);
                // A claim sent for a teammate this look has not echoed yet: its kit counts as taken.
                foreach (var pair in pendingKits)
                    if (pair.Value.team == team) takenScratch.Add(pair.Value.kit);

                int pick = BotKitRules.PickKit(preference, kitOrder, kitPlayable, takenScratch, config.KitPickAmongFirst, Random.value);
                if (pick == BotKitRules.NoKit || !KitClaims.TryClaimForBot(catalogue, bot, pick)) continue;
                claimSentAt[bot.ActorNumber] = Time.unscaledTime;
                pendingKits[bot.ActorNumber] = (team, pick);
                Debug.Log($"[BOTS] {bot.NickName} ({bot.ActorNumber}) plays {role} and asks for kit {pick}");
            }
            // A pending claim is forgotten once its bot holds a kit or its wait is over.
            pendingDone.Clear();
            foreach (var pair in pendingKits)
            {
                Player p = PhotonNetwork.CurrentRoom.GetPlayer(pair.Key);
                if (p == null || KitClaims.KitOf(p) != KitRules.NoKit || !claimSentAt.TryGetValue(pair.Key, out float at) || Time.unscaledTime - at >= ClaimEchoSeconds)
                    pendingDone.Add(pair.Key);
            }
            foreach (int actor in pendingDone) pendingKits.Remove(actor);
        }

        private readonly Dictionary<int, (int team, int kit)> pendingKits = new Dictionary<int, (int, int)>();
        private readonly List<int> pendingDone = new List<int>();

        private static bool EveryHumanHasKit(int team)
        {
            foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
                if (!(player is BotPlayer) && Teams.TryGetPlayingTeam(player, out int t) && t == team && KitClaims.KitOf(player) == KitRules.NoKit)
                    return false;
            return true;
        }

        private static bool RoomHasBots()
        {
            foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
                if (player is BotPlayer) return true;
            return false;
        }

        // The tight walkable map is exactly as wide as the player's capsule.
        private static float BodyRadius()
        {
            float radius = BuildingManager.Instance != null ? BuildingManager.Instance.PlayerBodyRadius : 0f;
            return radius > 0f ? radius : FallbackBodyRadius;
        }

        /// <summary>A bot sees by its team's sight, read from the same VisionConfig as players; a bot holding Scope by the Scope's own
        /// numbers, from the module prefab of the build that carries it.</summary>
        private void ConfigureSight()
        {
            if (vision == null) return;
            ScopeAbility scope = null;
            foreach (BotConfig.Build build in config.Builds)
            {
                GameObject module = build != null && build.Attachment != null ? build.Attachment.ModulePrefab : null;
                scope = module != null ? module.GetComponent<ScopeAbility>() : null;
                if (scope != null) break;
            }
            TeamSightQuery.Configure(vision, scope != null ? scope.SightConeAngleDegrees : 0f, scope != null ? scope.SightConeLength : 0f,
                scope != null ? scope.SightCircleChange : 0f);
        }
    }
}
