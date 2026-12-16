using System.Collections.Generic;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;
using Photon.Pun;
using UnityEngine;

namespace Overpower.Bots
{
    /// <summary>
    /// The kit version's half of the brain: the kit the director claimed for this bot (its range from BotConfig's kit line, its shield
    /// upgrades from the build of that range), its role and lane, each kit ability by its own rule (BotKitAbilityRules, and the old
    /// builds' rules for the abilities they share), and the guns that charge or turn on a second click (BotKitRules).
    /// </summary>
    public sealed partial class BotBrain
    {
        private const float KitReadSeconds = 0.5f;
        // How far past the first Link marker the second one is aimed when no second enemy is in sight, in metres.
        private const float LinkPastMetres = 6f;
        // The picker needs a moment to open before the key that places the totem.
        private const float PickerFollowUpSeconds = 0.15f;
        // A Portal pair's second pad follows the first this soon.
        private const float PadFollowUpSeconds = 0.2f;
        private const float BlinkAwayMetres = 9f;

        private PlayerItems items;
        private int kitId = BotKitRules.NoKit;
        private BotConfig.KitBot kitBot;
        private float nextKitReadAt;

        private BotRole role = BotRole.None;
        private int laneZone = -1;
        private int ownTierTwo = -1;
        private readonly List<int> lanes = new List<int>();
        private readonly int[] downByTeam = new int[ZoneThreat.MaxTeams];

        // Follow-up presses (a second marker, a second pad, a picked element, a Cover's turns and placing), each at its time, in order.
        private readonly List<(PendingPress Press, float At)> queuedPresses = new List<(PendingPress, float)>();
        private bool hasQueued => queuedPresses.Count > 0;
        private Vector3? dronePick;
        private float lastSteerAt = -99f;
        private float lastEnemyNearAt = -99f;
        private float chargeSince = -1f;
        private Vector3 coverSpot;
        private float coverSeenAt = -99f;
        private float hideUntil;
        private float rocketFiredAt = -99f;

        /// <summary>The kit version (GameplayConfig has a kit catalogue), with or without a kit held yet.</summary>
        private bool KitVersion => director != null && director.Gameplay != null && director.Gameplay.Kits != null;

        /// <summary>The kit version with a kit held: the kit rules play this bot.</summary>
        public bool KitMode => kitId != BotKitRules.NoKit;
        public int KitId => kitId;
        public BotRole Role => role;
        /// <summary>The laner's lane zone; -1 for none.</summary>
        public int LaneZone => laneZone;

        private float FightMin => kitBot != null ? kitBot.FightRangeMin : build != null ? build.FightRangeMin : 6f;
        private float FightMax => kitBot != null ? kitBot.FightRangeMax : build != null ? build.FightRangeMax : 12f;

        /// <summary>The kit the room says this bot holds, read twice a second. A new kit brings its range build and an armour-only shop plan
        /// (the kit is the weapon and the abilities).</summary>
        private void ReadKit()
        {
            if (Time.time < nextKitReadAt) return;
            nextKitReadAt = Time.time + KitReadSeconds;
            int now = director != null && director.Gameplay != null && director.Gameplay.Kits != null ? KitClaims.KitOf(bot) : BotKitRules.NoKit;
            if (now == kitId) return;
            kitId = now;
            if (!KitMode)
            {
                kitBot = null;
                build = cfg.BuildAt(bot.Build);
                plan = PlanOf(build);
                return;
            }
            kitBot = cfg.KitBotFor(kitId);
            build = cfg.BuildAt(kitBot != null ? kitBot.Range : BotConfig.Burst);
            plan = new BuildPlan { Absorb = build != null ? build.AbsorbUpgrades : 0, Recharge = build != null ? build.RechargeUpgrades : 0 };
        }

        /// <summary>Its role and lane (the director's BotKitRules), its team's Tier II, and how many of each team are down right now.</summary>
        private void UpdateRole()
        {
            role = BotRole.None;
            laneZone = ownTierTwo = -1;
            if (!KitMode || director == null) return;
            int team = Team;
            if (team < 0) return;
            director.LanesOf(team, lanes, out ownTierTwo);
            role = director.RoleOf(view.OwnerActorNr, team, lanes.Count, out int lane);
            laneZone = lane >= 0 && lane < lanes.Count ? lanes[lane] : -1;
        }

        /// <summary>Counts the players of each team whose body is down now (See's walk over the room fills it).</summary>
        private void NoteDown(int team, bool alive)
        {
            if (!alive && team >= 0 && team < downByTeam.Length) downByTeam[team]++;
        }

        private bool TeamDown(int team) => team >= 0 && team < downByTeam.Length && downByTeam[team] > 0;

        /// <summary>The lane of a teammate laner who is dead now (a roamer covers it while standing in it).</summary>
        private bool DeadMatesLane(int zone)
        {
            if (director == null || zone < 0) return false;
            int team = Team;
            IReadOnlyList<BotBrain> brains = director.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                BotBrain other = brains[i];
                if (other != null && other != this && !other.Alive && other.Team == team && other.Role == BotRole.Laner && other.LaneZone == zone) return true;
            }
            return false;
        }

        /// <summary>Whether another living bot of its team is in a fight within the guard distance of a zone's centre.</summary>
        private bool TeammateFightsNear(Vector3 centre)
        {
            if (director == null) return false;
            int team = Team;
            IReadOnlyList<BotBrain> brains = director.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                BotBrain other = brains[i];
                if (other != null && other != this && other.Alive && other.Engaged && other.Team == team
                    && Flat(other.transform.position, centre) <= cfg.ObjectiveGuardMetres) return true;
            }
            return false;
        }

        /// <summary>Whether zone is adjacent to the laner's lane.</summary>
        private bool NextToLane(int zone, BuildingManager zones)
        {
            if (laneZone < 0 || zones.Map == null) return false;
            IReadOnlyList<int> next = zones.Map.AdjacentTo(laneZone);
            for (int i = 0; i < next.Count; i++)
                if (next[i] == zone) return true;
            return false;
        }

        /// <summary>For an enemy capital: its team holds that capital's Tier II, and that Tier II is next to the laner's lane.</summary>
        private bool OpenedFromLane(int capital, int team, BuildingManager zones)
        {
            if (laneZone < 0 || zones.Map == null) return false;
            IReadOnlyList<int> next = zones.Map.AdjacentTo(capital);
            for (int i = 0; i < next.Count; i++)
                if (zones.BaseTierOf(next[i]) == 2 && zones.Current.OwnerOf(next[i]) == team && NextToLane(next[i], zones)) return true;
            return false;
        }

        /// <summary>The team a Tier II guards (the capital next to it), or -1.</summary>
        private static int GuardedTeam(int zone, BuildingManager zones)
        {
            if (zones.Map == null) return -1;
            IReadOnlyList<int> next = zones.Map.AdjacentTo(zone);
            for (int i = 0; i < next.Count; i++)
            {
                int capitalTeam = zones.Map.CapitalTeamOf(next[i]);
                if (capitalTeam >= 0) return capitalTeam;
            }
            return -1;
        }

        /// <summary>A laner whose kit holds its lane (BotConfig kit line Holds Lane).</summary>
        private bool HoldsLane => role == BotRole.Laner && kitBot != null && kitBot.HoldsLane;

        /// <summary>The kit's fight point: back to cover after a shot for a peeking kit (BotKitRules.DuckBack), else kept near its zone for an
        /// anchored kit (BotKitRules.Anchor).</summary>
        private Vector3 KitFightPoint(Vector3 fight)
        {
            if (kitBot == null) return fight;
            bool hasCover = Time.time - coverSeenAt <= cfg.ZoneIntelSeconds;
            if (BotKitRules.DuckBack(kitBot.PeeksFromCover, Time.time < hideUntil, hasCover, Flat(coverSpot, Position), cfg.CoverMaxMetres))
                return coverSpot;
            return objectiveZone >= 0 ? BotKitRules.Anchor(fight, objectiveCentre, kitBot.AnchorMetres) : fight;
        }

        /// <summary>For a peeking kit: the last spot where its target had no clear line to it.</summary>
        private void NoteCover()
        {
            if (kitBot == null || !kitBot.PeeksFromCover || !TryTargetPosition(out Vector3 at)) return;
            if (!ClearShot(at))
            {
                coverSpot = Position;
                coverSeenAt = Time.time;
            }
        }

        private string RolePrefix() => role == BotRole.None ? "" : role == BotRole.Laner ? "laner (lane " + laneZone + "): " : "roamer: ";

        /// <summary>Larry stands still to shoot a target in his range, so his laser goes through walls; never when too close.</summary>
        private bool HoldsStillToShoot(float distance, float min) =>
            kitBot != null && kitBot.HoldStillToShoot && target >= 0 && Sees(target) && distance >= min && distance <= WeaponRange();

        private WeaponDefinition beamCheckedFor;
        private bool beamCached;

        /// <summary>A beam weapon (a Hitscan on its projectile prefab) lands the instant it fires.</summary>
        private bool IsBeam(WeaponDefinition def)
        {
            if (def != beamCheckedFor)
            {
                beamCheckedFor = def;
                beamCached = def != null && def.ProjectilePrefab != null && def.ProjectilePrefab.GetComponent<Overpower.Weapons.Hitscan>() != null;
            }
            return beamCached;
        }

        // ---- bank shots ----

        private const int BankRays = 24;
        // How near a bounced round must pass the target to count, in metres.
        private const float BankTolerance = 0.8f;
        private const float BankLookSeconds = 0.25f;
        private float bankLookedAt = -99f;
        private bool bankFound;
        private Vector3 bankPoint;
        private WeaponDefinition bounceCheckedFor;
        private bool bounceCached;

        /// <summary>A gun whose rounds bounce off walls (Bruno): with its target out of sight, the wall spot whose bounce reaches it (BotKitRules.BankHits),
        /// nearest first, looked for a few times a second.</summary>
        private bool TryBankShot(Vector3 target, out Vector3 at)
        {
            at = bankPoint;
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            if (!KitMode || def == null) return false;
            if (def != bounceCheckedFor)
            {
                bounceCheckedFor = def;
                bounceCached = def.ProjectilePrefab != null && def.ProjectilePrefab.GetComponent<Overpower.Weapons.BounceOffWalls>() != null;
            }
            if (!bounceCached) return false;
            if (Time.time - bankLookedAt < BankLookSeconds) { at = bankPoint; return bankFound; }
            bankLookedAt = Time.time;
            bankFound = false;
            int walls = LayerMask.GetMask("Building", "Barrier");
            Vector3 from = weapon.SafeMuzzlePosition;
            float range = WeaponRange();
            float best = float.MaxValue;
            for (int i = 0; i < BankRays; i++)
            {
                float angle = i * (360f / BankRays) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                if (!Physics.Raycast(from, dir, out RaycastHit hit, range * 0.6f, walls, QueryTriggerInteraction.Ignore)) continue;
                Vector3 bounce = Vector3.Reflect(dir, hit.normal);
                if (!BotKitRules.BankHits(hit.point, bounce, target, BankTolerance, range - hit.distance)) continue;
                Vector3 off = hit.point + hit.normal * 0.2f;
                Vector3 end = new Vector3(target.x, off.y, target.z);
                if (Physics.Linecast(off, end, walls, QueryTriggerInteraction.Ignore)) continue;
                float length = hit.distance + Flat(hit.point, target);
                if (length < best) { best = length; bankPoint = hit.point; bankFound = true; }
            }
            at = bankPoint;
            return bankFound;
        }

        // ---- items ----

        /// <summary>The next item of its role's list it can buy (BotKitRules.NextItem) and that level's price.</summary>
        private bool TryNextItem(out int itemId, out int price)
        {
            itemId = -1;
            price = 0;
            if (items == null) items = GetComponent<PlayerItems>();
            ItemCatalogue catalogue = items != null ? items.Catalogue : null;
            ItemDefinition[] kitList = kitBot == null ? null : role == BotRole.Roamer ? kitBot.ItemsAsRoamer : kitBot.ItemsAsLaner;
            ItemDefinition[] list = kitList != null && kitList.Length > 0 ? kitList : role == BotRole.Roamer ? cfg.RoamerItems : cfg.LanerItems;
            if (catalogue == null || list == null) return false;
            itemIds.Clear();
            foreach (ItemDefinition item in list)
                if (item != null) itemIds.Add(item.Id);
            itemId = BotKitRules.NextItem(itemIds, items.Carry.LevelOf, items.Carry.Count, catalogue.MaxCarried, Overpower.Combat.ItemRules.MaxLevel);
            if (itemId < 0) return false;
            Overpower.Combat.ItemBuy buy = items.CheckBuy(itemId);
            if (!ItemShopRules.Offered(buy)) return false;
            ItemDefinition definition = catalogue.Resolve(itemId);
            price = ItemShopRules.NextPrice(buy, items.Carry.LevelOf(itemId), catalogue.PricesFor(definition.Band));
            return true;
        }

        private readonly List<int> itemIds = new List<int>();

        /// <summary>Dominion: the item points its team's placings gave it by this round, less the levels it carries.</summary>
        private int DominionItemPointsLeft(int round)
        {
            if (items == null) items = GetComponent<PlayerItems>();
            ItemCatalogue catalogue = items != null ? items.Catalogue : null;
            Overpower.Dominion.DominionDirector dominion = Overpower.Dominion.DominionDirector.Instance;
            if (catalogue == null || dominion == null) return 0;
            int[] teams = MatchDirector.Instance != null && MatchDirector.Instance.TeamsInMatch != null && MatchDirector.Instance.TeamsInMatch.Length > 0
                ? MatchDirector.Instance.TeamsInMatch : Overpower.Dominion.DominionMode.TeamsOfCurrentRoom();
            int earned = Overpower.Dominion.DominionItemPoints.EarnedFor(dominion.RoomState, round, Team, teams, catalogue.PointsBeforeRound,
                catalogue.ComebackByPlace, catalogue.ItemPointCap);
            return Overpower.Dominion.DominionItemPoints.Left(earned, items.Carry.TotalLevels);
        }

        /// <summary>The OverPower key in a fight (BotKitRules.PressOverPower): a target seen in weapon range.</summary>
        private void OpenOverPower()
        {
            if (!KitMode || router == null) return;
            if (items == null) items = GetComponent<PlayerItems>();
            if (items == null) return;
            bool fighting = target >= 0 && Sees(target) && TryTargetPosition(out Vector3 at) && Flat(at, Position) <= WeaponRange();
            if (BotKitRules.PressOverPower(items.Carry.Count > 0, items.KeyReady, fighting)) router.PressBotOverPower();
        }

        // ---- the gun ----

        /// <summary>The trigger for the kit's gun: a charging gun held then let go (BotKitRules.HoldCharge), a guided rocket clicked and turned
        /// (BotKitRules.ClickRocket); every other gun as the fire rule says.</summary>
        private bool KitTrigger(bool want, bool wasDown, bool canAct)
        {
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            if (!KitMode || def == null) return want;
            if (def.CanCharge)
            {
                if (wasDown && chargeSince < 0f) chargeSince = Time.time;
                bool hold = BotKitRules.HoldCharge(want, wasDown, wasDown ? Time.time - chargeSince : 0f, cfg.ChargeReleaseSeconds);
                if (hold && !wasDown) chargeSince = Time.time;
                if (!hold) chargeSince = -1f;
                // The release fired the shot: a peeking kit hops back into cover.
                if (!hold && wasDown && kitBot != null && kitBot.PeeksFromCover) hideUntil = Time.time + kitBot.HideSeconds;
                return hold;
            }
            if (def.IsGuided)
            {
                bool waiting = weapon.GuidedRocketWaiting;
                bool click = BotKitRules.ClickRocket(want && canAct, wasDown, waiting, Time.time - rocketFiredAt, cfg.RocketTurnSeconds);
                if (click && !waiting) rocketFiredAt = Time.time;
                return click;
            }
            return want;
        }

        // ---- the abilities ----

        private AbilityModule Module(AbilitySlot slot) => abilities.StatusFor(slot) as AbilityModule;

        private bool ReadyKit(AbilitySlot slot) =>
            abilities.BlockFor(slot) == CastBlock.None && !abilities.CasterLocked && pending.Slot == PressSlot.None && !hasQueued
            && BotPressRules.MayPressAgain(Time.time - lastPressAt[(int)ToPress(slot)], cfg.PressRetrySeconds);

        private bool MeterFull => ultimate != null && ultimate.IsFull;

        /// <summary>Each slot's ability by its own rule; one press per think (the first that wants it). Nothing else while Tommy's picker is open.</summary>
        private void ChooseKitAbilities()
        {
            if (Module(AbilitySlot.Mobility) is ElementTotemAbility picker && picker.PickerOpen) return;
            bool hasTarget = TryTargetPosition(out Vector3 targetAt);
            bool seen = hasTarget && Sees(target);
            float distance = hasTarget ? Flat(targetAt, Position) : float.MaxValue;
            float nearest = NearestVisibleEnemyMetres();
            Vector3 nearestAt = NearestVisibleEnemyPosition();
            if (nearest <= cfg.MotionSightMetres) lastEnemyNearAt = Time.time;
            var v = new KitView
            {
                HasTarget = hasTarget, Seen = seen, TargetAt = targetAt, Distance = distance, Nearest = nearest, NearestAt = nearestAt,
                Retreating = stance == BotStance.Retreat,
                Quiet = Time.time - lastEnemySeenAt >= cfg.SprintQuietSeconds,
                GoalMetres = goal.HasValue ? Flat(goal.Value, Position) : 0f,
            };
            Use(AbilitySlot.Mobility, PressSlot.Mobility, v);
            Use(AbilitySlot.Ultimate, PressSlot.Ultimate, v);
            Use(AbilitySlot.Attachment, PressSlot.Attachment, v);
        }

        private struct KitView
        {
            public bool HasTarget, Seen, Retreating, Quiet;
            public Vector3 TargetAt, NearestAt;
            public float Distance, Nearest, GoalMetres;
        }

        private void Use(AbilitySlot slot, PressSlot key, KitView v)
        {
            AbilityModule module = Module(slot);
            if (module == null) return;
            bool ready = ReadyKit(slot);
            bool ultimateReady = ready && MeterFull;
            switch (module)
            {
                // The three old builds' abilities keep their rules.
                case ScopeAbility _:
                    bool scope = BotAbilityRules.Scope(v.HasTarget, v.Distance, cfg.ScopeMinMetres) || Time.time < scoutUntil;
                    if (slot == AbilitySlot.Attachment) attachmentHold = scope;
                    else if (slot == AbilitySlot.Mobility) mobilityHold = scope;
                    break;
                case SprintAbility _:
                    bool sprint = BotAbilityRules.Sprint(goal.HasValue && !v.HasTarget && !StandingStill(), Time.time - lastEnemySeenAt, cfg.SprintQuietSeconds,
                        overheat != null ? overheat.Normalised : 0f, cfg.SprintMaxHeat);
                    if (slot == AbilitySlot.Mobility) mobilityHold = sprint;
                    else if (slot == AbilitySlot.Attachment) attachmentHold = sprint;
                    break;
                case ZipGunAbility _:
                    if (!ready) break;
                    if (v.Nearest < float.MaxValue
                        && BotAbilityRules.ZipEscape(Health01, cfg.ZipEscapeHealth, v.Nearest, cfg.ZipEscapeEnemyMetres, WallBehind(v.NearestAt)))
                        Press(key, BotAbilityRules.AwayFrom(Position, v.NearestAt, cfg.ZipMaxMetres));
                    else if (BotAbilityRules.Zip(v.Seen, v.Distance, cfg.ZipMinMetres, cfg.ZipMaxMetres, Health01, cfg.ZipMinHealth, v.Seen && ClearShot(v.TargetAt)))
                        Press(key, v.TargetAt);
                    break;
                case DeployableCoverAbility _:
                    if (ready && BotAbilityRules.Cover(v.Seen, Health01, cfg.CoverHealth, v.Distance, cfg.CoverMinMetres)) PlaceCover(key, v);
                    break;
                case AoeZoneAbility _:
                    if (ultimateReady && BotAbilityRules.HealZone(v.HasTarget || v.Retreating, Health01, LowestTeammateHealthNear(cfg.HealZoneTeammateMetres), cfg.HealZoneHealth))
                        Press(key, null);
                    break;
                case ElectricFenceAbility _:
                    if (ultimateReady && BotAbilityRules.Fence(EnemiesWithin(cfg.FenceMetres), EnemiesWithin(cfg.FenceTwoEnemiesMetres))) Press(key, null);
                    break;
                case BlinkAbility _:
                    if (ready && v.Nearest < float.MaxValue && BotAbilityRules.Blink(Health01, cfg.BlinkHealth, v.Nearest, cfg.BlinkEnemyMetres))
                        Press(key, BotAbilityRules.AwayFrom(Position, v.NearestAt, BlinkAwayMetres));
                    break;

                // The kits' own.
                case HookAbility _:
                    if (ready && BotKitAbilityRules.Hook(v.Seen, v.Distance, cfg.HookMinMetres, cfg.HookMaxMetres, v.Seen && ClearShot(v.TargetAt), Health01, cfg.HookMinHealth))
                        Press(key, v.TargetAt);
                    break;
                case DomeAbility _:
                    if (ready && BotKitAbilityRules.Dome(v.HasTarget, Health01, cfg.DomeHealth, v.Nearest, cfg.DomeEnemyMetres))
                        Press(key, Position + aimDirection * 0.5f);
                    break;
                case MineAbility _:
                    if (ready && BotKitAbilityRules.Trap(v.Nearest, cfg.TrapEnemyMetres)) Press(key, v.NearestAt);
                    break;
                case LazerLanceAbility _:
                    if (ultimateReady && BotKitAbilityRules.Lance(v.Seen, v.Distance, cfg.LanceMetres, Time.time - targetSeenSince, cfg.LanceSeenSeconds))
                        Press(key, v.TargetAt);
                    break;
                case FlameWallAbility _:
                    if (ready && BotKitAbilityRules.FlameWall(v.Seen, v.Distance, cfg.FlameWallMetres)) Press(key, v.TargetAt);
                    break;
                case FireTrailAbility _:
                    if (ready && BotKitAbilityRules.FireTrail(v.HasTarget, v.Distance, FightMax, cfg.FireTrailMetres, v.Retreating, v.Nearest, v.Quiet, v.GoalMetres))
                        Press(key, null);
                    break;
                case FuseAbility _:
                    if (ultimateReady && BotKitAbilityRules.Fuse(EnemiesWithin(cfg.FuseMetres), cfg.FuseEnemies)) Press(key, null);
                    break;
                case PortalPadsAbility _:
                    if (ready && BotKitAbilityRules.PortalHop(v.Retreating, v.Nearest, cfg.PortalEnemyMetres, v.Quiet, v.HasTarget, v.GoalMetres, cfg.PortalTravelMetres))
                        HopByPortal(key);
                    break;
                case MotionSightAbility _:
                    if (ultimateReady && BotKitAbilityRules.MotionSight(Time.time - lastEnemyNearAt, cfg.ZoneIntelSeconds)) Press(key, null);
                    break;
                case ScoutDroneAbility _:
                    bool quietThere = objectiveZone >= 0 && EnemiesKnownNear(objectiveCentre, cfg.ObjectiveGuardMetres, cfg.DroneQuietSeconds) == 0;
                    if (ready && BotKitAbilityRules.ScoutDrone(objectiveZone >= 0, v.HasTarget, objectiveZone >= 0 ? Flat(objectiveCentre, Position) : 0f,
                            cfg.DroneMinMetres, quietThere ? float.MaxValue : 0f, cfg.DroneQuietSeconds))
                    {
                        dronePick = objectiveCentre;
                        Press(key, null);
                    }
                    break;
                case SonicPulseAbility _:
                    if (ready && BotKitAbilityRules.Pulse(v.Nearest, cfg.PulseMetres)) Press(key, v.NearestAt);
                    break;
                case SkyBeamAbility sky:
                    // A burning beam is steered without the meter (the ability's own readiness allows it).
                    if (ready && BotKitAbilityRules.SkyBeam(v.Seen, v.Distance, cfg.SkyBeamMetres, MeterFull, sky.IsActive, Time.time - lastSteerAt, cfg.SkyBeamSteerSeconds))
                    {
                        lastSteerAt = Time.time;
                        Press(key, v.TargetAt);
                    }
                    break;
                case LinkAbility _:
                    if (ready && BotKitAbilityRules.Link(v.Seen, v.Distance, cfg.LinkMetres))
                    {
                        bool hasSecond = SecondEnemy(v.TargetAt, cfg.LinkMetres, out Vector3 second);
                        Press(key, v.TargetAt);
                        Queue(key, BotKitAbilityRules.SecondLinkPoint(Position, v.TargetAt, hasSecond, second, LinkPastMetres), cfg.LinkSecondSeconds);
                    }
                    break;
                case SecondChanceAbility _:
                    if (ultimateReady && BotKitAbilityRules.SecondChance(v.Seen, Health01, cfg.SecondChanceHealth)) Press(key, null);
                    break;
                case InvulnerabilityAbility _:
                    if (ultimateReady && BotKitAbilityRules.Shield(v.HasTarget, Health01, cfg.ShieldHealth)) Press(key, null);
                    break;
                case AirTotemAbility _:
                    if (ready && BotKitAbilityRules.AirTotem(v.Seen, v.Distance, cfg.AirTotemMetres)) Press(key, v.TargetAt);
                    break;
                case ElementTotemAbility _:
                    if (ready) PlaceTotem(key, v);
                    break;
                case TotemBurstAbility _:
                    if (ultimateReady && BotKitAbilityRules.TotemBurst(v.Seen, v.Distance, cfg.TotemBurstMetres)) Press(key, null);
                    break;
            }
        }

        /// <summary>Tommy opens his picker and places the element BotKitAbilityRules.Totem chooses with the key that picks it (Shift Fire,
        /// right click Earth, Space Water), in one go.</summary>
        private void PlaceTotem(PressSlot key, KitView v)
        {
            bool onZone = (objectiveUrgent || (kitBot != null && kitBot.TotemOnZone)) && objectiveStanding;
            bool pushed = onZone || stance != BotStance.Fight;
            BotTotemChoice choice = BotKitAbilityRules.Totem(pushed, v.Seen, v.Distance, cfg.TotemCloseMetres, cfg.ElementTotemMetres);
            if (choice == BotTotemChoice.None) return;
            PressSlot pick = choice == BotTotemChoice.Earth ? PressSlot.Attachment : choice == BotTotemChoice.Water ? PressSlot.Ultimate : PressSlot.Mobility;
            Vector3 spot = choice == BotTotemChoice.Earth ? objectiveCentre : choice == BotTotemChoice.Water ? Position + aimDirection * 0.5f : v.TargetAt;
            Press(key, spot);
            Queue(pick, spot, PickerFollowUpSeconds);
        }

        /// <summary>Bruno's Cover, angled for a bank shot: the wall to one side of the line to his target, turned (BotKitRules.CoverTurns) so
        /// his rounds bounce off it toward the target; right click shows it, Space/Shift turn it, right click places it.</summary>
        private void PlaceCover(PressSlot key, KitView v)
        {
            Vector3 toTarget = v.TargetAt - Position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) return;
            Vector3 side = Vector3.Cross(Vector3.up, toTarget.normalized) * (strafeSide >= 0 ? 1f : -1f);
            Vector3 spot = Position + toTarget * 0.5f + side * cfg.CoverBankSideMetres;
            int turns = BotKitRules.CoverTurns(Position, spot, v.TargetAt, cfg.CoverTurnDegrees, cfg.CoverMaxTurns);
            Press(key, spot);
            PressSlot turnKey = turns > 0 ? PressSlot.Ultimate : PressSlot.Mobility;
            for (int i = 0; i < Mathf.Abs(turns); i++)
                Queue(turnKey, spot, PickerFollowUpSeconds);
            Queue(key, spot, PickerFollowUpSeconds);
        }

        /// <summary>Bruno's hop: the first pad a step ahead on his way, the second further along; walking on he steps through the first.</summary>
        private void HopByPortal(PressSlot key)
        {
            Vector3 way = goal.HasValue ? goal.Value - Position : aimDirection;
            if (hasPath && corners.Length > 1)
            {
                int next = BotPathRules.NextCorner(corners, Position, cfg.CornerReachMetres);
                if (next >= 0) way = corners[next] - Position;
            }
            way.y = 0f;
            if (way.sqrMagnitude < 0.01f) return;
            way.Normalize();
            Vector3 first = Position + way * cfg.PortalFirstPadMetres;
            Press(key, first);
            Queue(key, first + way * cfg.PortalHopMetres, PadFollowUpSeconds);
        }

        /// <summary>The nearest other seen enemy within metres of the target, for Marcel's second Link marker.</summary>
        private bool SecondEnemy(Vector3 first, float metres, out Vector3 at)
        {
            at = default;
            float best = float.MaxValue;
            foreach (var (actor, distance) in visible)
            {
                if (actor == target || distance > metres || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null) continue;
                float d = Flat(body.transform.position, first);
                if (d < best) { best = d; at = body.transform.position; }
            }
            return best < float.MaxValue;
        }

        /// <summary>A follow-up press (the second marker, the second pad, the picked element) after seconds.</summary>
        private void Queue(PressSlot slot, Vector3? aimAt, float seconds)
        {
            float after = queuedPresses.Count > 0 ? queuedPresses[queuedPresses.Count - 1].At : Time.time;
            queuedPresses.Add((new PendingPress { Slot = slot, Stage = 0, AimAt = aimAt }, Mathf.Max(after, Time.time) + seconds));
        }

        private void StartQueuedPress()
        {
            if (!hasQueued || Time.time < queuedPresses[0].At) return;
            PendingPress queued = queuedPresses[0].Press;
            queuedPresses.RemoveAt(0);
            if (!Alive) return;
            pending = queued;
        }

        /// <summary>Once a press is released: Charlie's drone, whose right click starts the minimap aim, gets its spot as the minimap's click would.</summary>
        private void AfterKitPress()
        {
            if (!dronePick.HasValue || pending.Slot != PressSlot.Attachment) return;
            if (Module(AbilitySlot.Attachment) is ScoutDroneAbility drone && drone.IsActive) drone.Pick(dronePick.Value);
            dronePick = null;
        }
    }
}
