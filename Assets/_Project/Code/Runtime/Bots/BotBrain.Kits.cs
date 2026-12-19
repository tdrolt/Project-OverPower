using System.Collections.Generic;
using Overpower.Abilities;
using Overpower.Combat;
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
        private bool rocketWasWaiting;

        // Its own line of fire to its target (AimAndFire): open now, since when, shut since when; which aim point passed the wall check.
        private bool lineWasOpen;
        private float openSince = -99f;
        private float lineShutSince = -99f;
        private int aimPick;
        // What a shot fired now would be (read when the gun reports a shot): a bank shot, with an open line, or wasted.
        private bool shotBanking, shotCurving, shotLineOpen, shotWasted;
        // Marcel: a rocket fired past a corner turns once it is this far from him (0 = none out).
        private float curveTurnMetres;
        // The turn RocketTurnPoint gave this frame is a rescue (RocketRescue), counted if the click goes.
        private bool rescueTurn;
        private Vector3? rocketSeenAt;
        private float rocketSeenTime;

        /// <summary>A press it sends now takes effect a round trip to the server later (fire and cast messages go through the server).</summary>
        private static float SendLagSeconds => Mathf.Clamp(PhotonNetwork.GetPing(), 0, 400) / 1000f;
        private float lastBlinkAt = -99f;
        private const float BlinkDeathSeconds = 3f;
        private const float CurveSightSeconds = 1.5f;
        // A rocket past a corner may turn once it has flown this share of the way to its corner spot (it seldom flies exactly through it).
        private const float CurveTurnEarly = 0.8f;
        // A rocket past a corner may fly on past its corner spot before it turns: that much of its way out must be open too (about 0.1 s).
        private const float CurvePastSpotMetres = 3f;
        // Where a rocket past a corner with no open turn left may still be sent: the target and points beside it (metres across).
        private static readonly float[] RescueAcross = { 0f, 1f, -1f, 2f, -2f, 3f, -3f };
        // A rocket (where it will be when a turn reaches it) with a wall this near straight ahead, short of the target, is about to be lost.
        private const float WallAheadMetres = 2.5f;
        // The rocket grows as it flies: flights it must make are swept this much fatter than it leaves the gun.
        private const float RocketGrowthMargin = 1.5f;

        /// <summary>How much fatter than it leaves the gun its next shot gets in flight (a guided rocket grows; every other shot keeps its size).</summary>
        private float ShotGrowth()
        {
            WeaponDefinition next = weapon != null ? weapon.WeaponForNextShot : null;
            return next != null && next.IsGuided ? RocketGrowthMargin : 1f;
        }

        /// <summary>A rocket's flight from one point to another crosses no wall, swept a little fatter than it is (it grows in flight).</summary>
        private bool RocketFlightClear(Vector3 rocket, Vector3 to, float radius)
        {
            Vector3 leg = new Vector3(to.x, rocket.y, to.z) - rocket;
            return leg.magnitude < 0.05f
                || !Physics.SphereCast(rocket, radius * RocketGrowthMargin, leg.normalized, out _, leg.magnitude, WallMask, QueryTriggerInteraction.Ignore);
        }
        // Each recent trigger pull (WeaponFiring.LastShotNumber): its target's distance then (MaxValue with none) and whether it went past a
        // corner; read when that pull's shots end. A wall end this much short of that distance counts as a wall in front.
        private readonly Dictionary<int, (float targetMetres, bool curve)> shotFacts = new Dictionary<int, (float, bool)>();
        private readonly List<int> oldShotFacts = new List<int>();
        private const float ShortWallMarginMetres = 1f;
        private float aimTargetMetres = float.MaxValue;
        private readonly List<Vector3> shooterSpots = new List<Vector3>();
        private float seenShotAt = float.NegativeInfinity;
        private bool shotClockRead;
        private bool actAlive;
        private Vector3 actLastAt;
        // Bruno's hop: the first pad he stands on until he travels.
        private float portalStandUntil;
        private Vector3 portalPad;
        // Bruno's Cover, placed as a bank wall: where and when.
        private Vector3 coverWallAt;
        private float coverWallSince = -99f;
        // Whether each slot's last press had a line to the enemy it was for (a line-needing cast without one is counted as wasted).
        private readonly bool[] pressHadLine = { true, true, true, true };
        private float lastHookAt = -99f;
        private bool thirdPartyHold;
        private readonly List<ThirdPartyEnemy> thirdEnemies = new List<ThirdPartyEnemy>();
        private readonly List<(float time, float health)> healthSamples = new List<(float, float)>();
        private readonly List<(Vector3 point, bool clear)> wallHits = new List<(Vector3, bool)>();
        private readonly List<(Vector3 at, bool standable, bool hidden)> blinkSpots = new List<(Vector3, bool, bool)>();

        // A portal trip moves the body further than this in one frame (nothing else a portal kit has does).
        private const float TripMetres = 4f;
        private const float LineCacheSeconds = 0.1f;
        // Short of the target's centre, so its own body is not counted as a wall.
        private const float LineStopShortMetres = 0.4f;
        private const int LinkWallDirections = 12;
        private static readonly float[] BlinkTurns = { 0f, 45f, -45f, 90f, -90f };
        private static int wallMask = -1;
        private static int WallMask => wallMask >= 0 ? wallMask : (wallMask = LayerMask.GetMask("Building"));
        private readonly RaycastHit[] lineHits = new RaycastHit[16];
        private readonly HashSet<Collider> lineColliders = new HashSet<Collider>();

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
            if (role == BotRole.Laner && DominionMode.IsActive()) lane = BotKitRules.ComebackLane(lane, lanes.Count, LostRounds());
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
            // A full charge held in cover: peek out a step or two to the side of the cover spot where the target is in line.
            bool chargeFull = chargeSince >= 0f && Time.time - chargeSince >= cfg.ChargeReleaseSeconds;
            if (kitBot.PeeksFromCover && hasCover && chargeFull && TryTargetPosition(out Vector3 enemy) && PeekSpot(enemy, out Vector3 peek)) return peek;
            return objectiveZone >= 0 ? BotKitRules.Anchor(fight, objectiveCentre, kitBot.AnchorMetres) : fight;
        }

        private static readonly float[] PeekMetres = { 1.5f, -1.5f, 2f, -2f };

        /// <summary>A spot 1.5-2 m to either side of the cover spot (across the line to the target) from which the target is in line.</summary>
        private bool PeekSpot(Vector3 enemy, out Vector3 at)
        {
            Vector3 toEnemy = enemy - coverSpot; toEnemy.y = 0f;
            at = coverSpot;
            if (toEnemy.sqrMagnitude < 0.01f) return false;
            Vector3 across = Vector3.Cross(Vector3.up, toEnemy.normalized);
            float height = Muzzle().y - Position.y;
            foreach (float side in PeekMetres)
            {
                Vector3 spot = coverSpot + across * side;
                if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out UnityEngine.AI.NavMeshHit hit, 0.75f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (WallsBetween(hit.position + Vector3.up * height, enemy, ShotRadius()) > 0) continue;
                at = hit.position;
                return true;
            }
            return false;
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

        // ---- its own line of fire ----

        private Vector3 Muzzle() => weapon != null ? weapon.SafeMuzzlePosition : Position + Vector3.up;

        /// <summary>The radius of the shot its gun fires next (the walls a fat rocket clips, a thin round slips past).</summary>
        private float ShotRadius()
        {
            WeaponDefinition next = weapon != null ? weapon.WeaponForNextShot : null;
            return next != null ? Mathf.Max(0.02f, next.ProjectileRadius) : 0.1f;
        }

        /// <summary>How many walls its next shot may cross (BotFireRules.AllowedWalls): Lazer Larry's through-walls form, once his ring is full.</summary>
        private int AllowedWalls()
        {
            WeaponDefinition next = weapon != null ? weapon.WeaponForNextShot : null;
            Overpower.Weapons.IgnoreWalls through = next != null && next.ProjectilePrefab != null ? next.ProjectilePrefab.GetComponent<Overpower.Weapons.IgnoreWalls>() : null;
            return BotFireRules.AllowedWalls(through != null, through != null ? through.MaxWalls : 0);
        }

        /// <summary>The walls (distinct Building colliders; Barrier and Dome never stop a shot) a shot of this radius crosses from `from` to
        /// just short of `to`, at the height it leaves from.</summary>
        private int WallsBetween(Vector3 from, Vector3 to, float radius)
        {
            Vector3 end = new Vector3(to.x, from.y, to.z);
            Vector3 leg = end - from;
            float length = leg.magnitude - LineStopShortMetres;
            if (length <= 0.01f) return 0;
            int count = Physics.SphereCastNonAlloc(from, radius, leg / leg.magnitude, lineHits, length, WallMask, QueryTriggerInteraction.Ignore);
            lineColliders.Clear();
            for (int i = 0; i < count; i++)
                if (lineHits[i].collider != null) lineColliders.Add(lineHits[i].collider);
            return lineColliders.Count;
        }

        private float targetWallsAt = -99f;
        private int targetWallsFor = -1;
        private int targetWalls;

        /// <summary>WallsBetween its muzzle and its target, looked at ten times a second.</summary>
        private int TargetWalls(Vector3 at)
        {
            if (targetWallsFor == target && Time.time - targetWallsAt < LineCacheSeconds) return targetWalls;
            targetWallsFor = target;
            targetWallsAt = Time.time;
            targetWalls = WallsBetween(Muzzle(), at, ShotRadius());
            return targetWalls;
        }

        /// <summary>A clear line (no wall at all) from its muzzle to a point, for an ability shot of the given radius.</summary>
        private bool LineTo(Vector3 at, float radius) => WallsBetween(Muzzle(), at, radius) == 0;

        /// <summary>A clear line from an enemy body to this bot, at shoulder height: whether that enemy can shoot it.</summary>
        private bool EnemyLineTo(Vector3 enemy, Vector3 to) => WallsBetween(enemy + Vector3.up * (Muzzle().y - Position.y), to, 0.1f) == 0;

        /// <summary>A queued follow-up (a picked element, a Cover's turn and placing, the second marker or pad) or an open picker or Cover
        /// hologram: the gun stays quiet until it is done, or its shot would close the picker or cancel the Cover.</summary>
        private bool HoldGun =>
            hasQueued
            || (Module(AbilitySlot.Mobility) is ElementTotemAbility totem && totem.PickerOpen)
            || (Module(AbilitySlot.Attachment) is DeployableCoverAbility cover && cover.PickerOpen);

        /// <summary>Each frame: a shot that left the gun since the last frame (its counts read from what AimAndFire found then), and a portal
        /// trip (Bruno: a jump of several metres in one frame).</summary>
        private void NoteShotAndTrip()
        {
            if (weapon != null && weapon.LastShotTime != seenShotAt)
            {
                bool counted = shotClockRead;
                shotClockRead = true;
                seenShotAt = weapon.LastShotTime;
                if (counted)
                {
                    tally.Shots++;
                    int number = weapon.LastShotNumber;
                    shotFacts[number] = (aimTargetMetres, shotCurving);
                    if (shotFacts.Count > 64)
                    {
                        oldShotFacts.Clear();
                        foreach (int key in shotFacts.Keys)
                            if (key < number - 32) oldShotFacts.Add(key);
                        foreach (int key in oldShotFacts) shotFacts.Remove(key);
                    }
                    if (shotBanking) tally.Banks++;
                    else if (shotCurving) tally.CurveShots++;
                    else if (shotWasted) tally.WastedShots++;
                    if (weapon.Weapon != null && weapon.Weapon.CanCharge && !shotLineOpen) tally.BlindReleases++;
                }
            }
            // Larry's beam leaves a while after the press: it is judged by how far the target is as it goes.
            if (weapon != null && weapon.WindingShotNumber != 0) shotFacts[weapon.WindingShotNumber] = (aimTargetMetres, false);
            shotClockRead = true;
            if (actAlive && Flat(actLastAt, Position) > TripMetres && HasPortals())
            {
                tally.PortalTravels++;
                portalStandUntil = 0f;
            }
            actAlive = true;
            actLastAt = Position;
        }

        private bool HasPortals() =>
            Module(AbilitySlot.Mobility) is PortalPadsAbility || Module(AbilitySlot.Attachment) is PortalPadsAbility || Module(AbilitySlot.Ultimate) is PortalPadsAbility;

        /// <summary>A real cast (AbilityRunner.Cast: on this machine, after the cast went out; not a follow-up, not a refused press).</summary>
        private void OnCast(AbilitySlot slot, int abilityId)
        {
            if (slot == AbilitySlot.Attachment) tally.CastsAttach++;
            else if (slot == AbilitySlot.Mobility) tally.CastsMove++;
            else if (slot == AbilitySlot.Ultimate) tally.CastsUlt++;
            AbilityModule module = abilities != null ? Module(slot) : null;
            if (module is HookAbility) lastHookAt = Time.time;
            if (module is BlinkAbility) lastBlinkAt = Time.time;
            bool needsLine = module is LinkAbility || module is SonicPulseAbility || module is DomeAbility || module is MineAbility || module is FlameWallAbility;
            if (needsLine && !pressHadLine[(int)ToPress(slot)]) tally.WastedCasts++;
        }

        /// <summary>Where one of its own weapon shots ended (ShotOutcomes, raised on this machine for every shot it runs).</summary>
        /// A wall end short of the distance to its target when that shot's trigger was pulled is a shot into a wall in front of it
        /// (WallShotsShort); the rest of the wall ends are misses that flew past the target into the wall behind, and bank shots. A copy of a
        /// shot (Tommy's air totem, number 0) leaves from elsewhere: it counts as a wall end, never as short or past a corner.
        private void OnShotEnded(int shooter, Overpower.Weapons.ShotOutcome outcome, bool bounced, float metres, int shotNumber)
        {
            if (view == null || shooter != view.OwnerActorNr || !KitMode) return;
            tally.ShotEnds++;
            if (outcome == Overpower.Weapons.ShotOutcome.Hurt) tally.ShotsHurt++;
            else if (outcome == Overpower.Weapons.ShotOutcome.Wall)
            {
                tally.WallShots++;
                if (bounced) tally.WallShotsBanked++;
                if (shotNumber <= 0 || !shotFacts.TryGetValue(shotNumber, out var fact)) return;
                if (Overpower.Weapons.ShotOutcomes.StoppedShort(outcome, bounced, metres, fact.targetMetres, ShortWallMarginMetres)) tally.WallShotsShort++;
                if (fact.curve) tally.CurveWalls++;
            }
        }

        /// <summary>It just died: with its ultimate meter full, or within a few seconds of a Blink.</summary>
        private void NoteDeath()
        {
            tally.Deaths++;
            if (KitMode && MeterFull) tally.DeathsUltReady++;
            if (Time.time - lastBlinkAt <= BlinkDeathSeconds) tally.BlinkDeaths++;
        }

        /// <summary>Its health a few times a second over the last seconds (how fast it is losing it).</summary>
        private void NoteHealth()
        {
            healthSamples.Add((Time.time, Health01));
            float keep = cfg.SecondChanceLossSeconds;
            while (healthSamples.Count > 0 && Time.time - healthSamples[0].time > keep) healthSamples.RemoveAt(0);
        }

        private float HealthLostLately()
        {
            float most = Health01;
            foreach (var (_, h) in healthSamples) most = Mathf.Max(most, h);
            return most - Health01;
        }

        private bool HitWithin(float seconds)
        {
            foreach (var pair in hitAt)
                if (Time.time - pair.Value <= seconds) return true;
            return false;
        }

        /// <summary>Hit lately by an enemy that has a line to it now; where each such enemy stands goes in shooterSpots.</summary>
        private bool HitByOneWithLine()
        {
            shooterSpots.Clear();
            foreach (var pair in hitAt)
            {
                if (Time.time - pair.Value > cfg.HitMemorySeconds || !enemyBodies.TryGetValue(pair.Key, out PhotonView body) || body == null) continue;
                if (EnemyLineTo(body.transform.position, Position)) shooterSpots.Add(body.transform.position);
            }
            return shooterSpots.Count > 0;
        }

        /// <summary>Seen enemies within metres that its own muzzle has a clear line to (for the abilities that need one).</summary>
        private int EnemiesInLineWithin(float metres)
        {
            int count = 0;
            foreach (var (actor, distance) in visible)
                if (distance <= metres && enemyBodies.TryGetValue(actor, out PhotonView body) && body != null && LineTo(body.transform.position, 0.1f)) count++;
            return count;
        }

        /// <summary>The nearest seen enemy its muzzle has a clear line to: metres (float.MaxValue with none) and where.</summary>
        private float NearestInLine(out Vector3 at)
        {
            at = Position + transform.forward;
            float best = float.MaxValue;
            foreach (var (actor, distance) in visible)
            {
                if (distance >= best || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null || !LineTo(body.transform.position, 0.1f)) continue;
                best = distance;
                at = body.transform.position;
            }
            return best;
        }

        // ---- three teams ----

        /// <summary>Three-team fights in Dominion (BotThirdPartyRules): wait while two enemy teams fight each other, then take the weakest;
        /// else the weakest of the closest, ties toward the round leader. Two-team matches keep the plain pick.</summary>
        private int ThirdPartyPick(int picked)
        {
            thirdPartyHold = false;
            if (!KitMode || !DominionMode.IsActive()) return picked;
            thirdEnemies.Clear();
            int firstTeam = -1;
            bool twoTeams = false;
            foreach (var (actor, distance) in candidates)
            {
                if (!enemyBodies.TryGetValue(actor, out PhotonView body) || body == null || !enemyTeams.TryGetValue(actor, out int team)) continue;
                PlayerHealth theirs = body.GetComponent<PlayerHealth>();
                float h = theirs != null && theirs.MaxHealth > 0f ? theirs.Health / theirs.MaxHealth : 1f;
                thirdEnemies.Add(new ThirdPartyEnemy { Actor = actor, Team = team, Position = body.transform.position, Distance = distance, Health01 = h, HitMeLately = HitMeLately(actor),
                    HitMyTeamLately = TeamHitBy(actor) });
                if (firstTeam < 0) firstTeam = team;
                else if (team != firstTeam) twoTeams = true;
            }
            if (thirdEnemies.Count == 0) return picked;
            ThirdPartyChoice choice = BotThirdPartyRules.Choose(thirdEnemies, cfg.TeammateFightMetres, cfg.ThirdPartyPickHealth, cfg.TargetSwitchMetres, RoundLeader(),
                objectiveStanding);
            if (!twoTeams) return choice.Target >= 0 && choice.Target != picked && picked >= 0 ? KeepUnlessWeaker(picked, choice.Target) : picked;
            thirdPartyHold = choice.Hold;
            return choice.Target >= 0 ? choice.Target : picked;
        }

        /// <summary>Whether that enemy hit a teammate bot lately.</summary>
        private bool TeamHitBy(int actor)
        {
            if (director == null) return false;
            int team = Team;
            IReadOnlyList<BotBrain> brains = director.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                BotBrain other = brains[i];
                if (other != null && other != this && other.Team == team && other.HitMeLately(actor)) return true;
            }
            return false;
        }

        /// <summary>With one enemy team in sight, a switch to a weaker enemy is made only from a target not already being shot at.</summary>
        private int KeepUnlessWeaker(int current, int weaker) => current == target && lineWasOpen ? current : weaker;

        /// <summary>The team with the most points this round, or -1.</summary>
        private static int RoundLeader()
        {
            DominionDirector dominion = DominionDirector.Instance;
            int[] points = dominion != null ? dominion.RoomState.Points : null;
            if (points == null) return -1;
            int best = -1;
            for (int t = 0; t < points.Length; t++)
                if (best < 0 || points[t] > points[best]) best = t;
            return best >= 0 && points[best] > 0 ? best : -1;
        }

        /// <summary>In a duel with one team, a player of another enemy team close (BotThirdPartyRules.SecondTeamArrived): where to back off to
        /// (its nearest held zone, else its Tier II).</summary>
        private bool SecondTeamAtMyDuel(out Vector3 at)
        {
            at = default;
            if (!KitMode || !DominionMode.IsActive() || target < 0 || !enemyTeams.TryGetValue(target, out int duelTeam) || objectiveStanding) return false;
            if (!BotThirdPartyRules.SecondTeamArrived(thirdEnemies, duelTeam, cfg.OutnumberedRadiusMetres) || thirdPartyHold) return false;
            BuildingManager zones = BuildingManager.Instance;
            if (zones == null || zones.Current == null) return false;
            float best = float.MaxValue;
            int team = Team;
            for (int z = 0; z < zones.ZoneCount; z++)
            {
                if (zones.Current.OwnerOf(z) != team || zones.IsSpawnZone(z) || !zones.TryGetZoneCentre(z, out Vector3 centre)) continue;
                float d = Flat(centre, Position);
                if (d < best) { best = d; at = SpotIn(z); }
            }
            if (best == float.MaxValue && ownTierTwo >= 0) { at = SpotIn(ownTierTwo); best = 0f; }
            return best < float.MaxValue && Flat(at, Position) > ArriveMetres * 3f;
        }

        /// <summary>A team whose players its team saw lately are all far from a zone, and at least one of them close to a player of the third
        /// team (they are fighting each other): its zone is open to the roamer.</summary>
        private bool TeamBusyAway(int team, Vector3 zone)
        {
            bool any = false, fighting = false;
            foreach (var pair in lastSeen)
            {
                if (!enemyTeams.TryGetValue(pair.Key, out int theirs) || theirs != team || Time.time - pair.Value.time > cfg.ZoneIntelSeconds) continue;
                any = true;
                if (Flat(pair.Value.position, zone) < cfg.BusyAwayMetres) return false;
                foreach (var other in lastSeen)
                    if (enemyTeams.TryGetValue(other.Key, out int third) && third != team && Time.time - other.Value.time <= cfg.ZoneIntelSeconds
                        && Flat(other.Value.position, pair.Value.position) <= cfg.TeammateFightMetres) fighting = true;
            }
            return any && fighting;
        }

        /// <summary>Rounds its team did not win so far this match (Dominion).</summary>
        private int LostRounds()
        {
            DominionDirector dominion = DominionDirector.Instance;
            if (dominion == null) return 0;
            DominionRoomState room = dominion.RoomState;
            int finished = room.HistoryWinners != null ? room.HistoryWinners.Length : Mathf.Max(0, room.Round - 1);
            int team = Team, lost = 0;
            for (int r = 0; r < finished; r++)
            {
                int[] winners = DominionHistory.WinnersOfRound(room.History, room.HistoryWinners, r);
                if (winners == null || System.Array.IndexOf(winners, team) < 0) lost++;
            }
            return lost;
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
            // Only Building stops (and bounces) a round: Barrier and Dome let every shot through. The round is a sphere, so both legs are swept
            // with its radius and the bounce takes the sphere's own contact normal.
            float radius = Mathf.Max(0.02f, def.ProjectileRadius);
            Vector3 from = weapon.SafeMuzzlePosition;
            float range = WeaponRange();
            float best = float.MaxValue;
            bool coverWall = Time.time - coverWallSince <= CoverWallSeconds;
            for (int i = 0; i < BankRays + (coverWall ? CoverWallRays : 0); i++)
            {
                Vector3 dir;
                bool atCover = i >= BankRays;
                if (atCover)
                {
                    Vector3 toWall = coverWallAt - from; toWall.y = 0f;
                    dir = Quaternion.Euler(0f, (i - BankRays - CoverWallRays / 2) * 4f, 0f) * toWall.normalized;
                }
                else
                {
                    float angle = i * (360f / BankRays) * Mathf.Deg2Rad;
                    dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                }
                if (!BankRay(from, dir, radius, range, target, out Vector3 centre, out float firstLeg)) continue;
                // His own Cover, placed for this, is taken first.
                float length = firstLeg + Flat(centre, target) - (atCover ? 1000f : 0f);
                if (length < best) { best = length; bankPoint = centre; bankFound = true; }
            }
            at = bankPoint;
            return bankFound;
        }

        /// <summary>A round sent along dir: it meets a wall within 60% of its range, and its bounce off that wall (the sphere's own contact
        /// normal) passes the target and reaches it in the open.</summary>
        private bool BankRay(Vector3 from, Vector3 dir, float radius, float range, Vector3 target, out Vector3 centre, out float firstLeg)
        {
            centre = default;
            firstLeg = 0f;
            if (!Physics.SphereCast(from, radius, dir, out RaycastHit hit, range * 0.6f, WallMask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 normal = hit.normal; normal.y = 0f;
            if (normal.sqrMagnitude < 1e-4f) return false;
            firstLeg = hit.distance;
            centre = from + dir * hit.distance;
            Vector3 bounce = Vector3.Reflect(dir, normal.normalized);
            if (!BotKitRules.BankHits(centre, bounce, target, BankTolerance, range - hit.distance)) return false;
            Vector3 off = centre + normal.normalized * 0.05f;
            Vector3 end = new Vector3(target.x, off.y, target.z);
            Vector3 leg = end - off;
            return leg.magnitude <= LineStopShortMetres
                || !Physics.SphereCast(off, radius, leg.normalized, out _, leg.magnitude - LineStopShortMetres, WallMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A bank shot along the gun's own aim (not the wall spot it turned toward) still reaches the target.</summary>
        private bool BankAlong(Vector3 aimDir, Vector3 target)
        {
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            Vector3 dir = aimDir; dir.y = 0f;
            if (def == null || dir.sqrMagnitude < 1e-4f) return false;
            return BankRay(weapon.SafeMuzzlePosition, dir.normalized, Mathf.Max(0.02f, def.ProjectileRadius), WeaponRange(), target, out _, out _);
        }

        // Marcel's rocket past a corner: the turns off the line to the target tried for the first leg, and the first-leg lengths (metres).
        private static readonly float[] CurveTurns = { 20f, -20f, 35f, -35f, 50f, -50f, 65f, -65f };
        private static readonly float[] CurveLegs = { 5f, 8f, 11f };
        private float curveLookedAt = -99f;
        private bool curveFound;
        private Vector3 curvePoint;
        private readonly List<(Vector3 at, bool firstLegOpen, bool secondLegOpen)> curveSpots = new List<(Vector3, bool, bool)>();

        /// <summary>Missile Marcel with his own line to a seen target shut: a spot his rocket reaches in the open and from which a turn reaches the
        /// target in the open, within his turning reach (BotKitRules.CurvePick), looked for a few times a second.</summary>
        private bool TryCurveShot(Vector3 target, out Vector3 at)
        {
            at = curvePoint;
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            if (!KitMode || def == null || !def.IsGuided || def.GuidedRedirectRange <= 0f) return false;
            if (Time.time - curveLookedAt < BankLookSeconds) { at = curvePoint; return curveFound; }
            curveLookedAt = Time.time;
            curveFound = false;
            float radius = Mathf.Max(0.02f, def.ProjectileRadius);
            float reach = def.GuidedRedirectRange - cfg.RocketTurnLastMetres;
            Vector3 from = Muzzle();
            Vector3 toTarget = target - Position; toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f || toTarget.magnitude > WeaponRange()) return false;
            curveSpots.Clear();
            foreach (float turn in CurveTurns)
                foreach (float leg in CurveLegs)
                {
                    if (leg > reach) continue;
                    Vector3 spot = from + Quaternion.Euler(0f, turn, 0f) * toTarget.normalized * leg;
                    bool first = CurveFirstLegOpen(from, spot, radius);
                    bool second = first && CurveSecondLegOpen(from, spot, target, radius);
                    curveSpots.Add((spot, first, second));
                }
            int pick = BotKitRules.CurvePick(curveSpots, from, target);
            if (pick < 0) return false;
            curveFound = true;
            curvePoint = curveSpots[pick].at;
            at = curvePoint;
            return true;
        }

        /// <summary>The rocket's way out to its corner spot, and on past it this far (it may turn late, or not at all), crosses no wall.</summary>
        private bool CurveFirstLegOpen(Vector3 from, Vector3 spot, float radius)
        {
            Vector3 way = spot - from; way.y = 0f;
            if (way.sqrMagnitude < 0.01f) return false;
            return WallsBetween(from, spot + way.normalized * (CurvePastSpotMetres + LineStopShortMetres), radius) == 0;
        }

        /// <summary>The turn onto the target is open from the corner spot and from the earliest point it may turn (CurveTurnEarly).</summary>
        private bool CurveSecondLegOpen(Vector3 from, Vector3 spot, Vector3 target, float radius)
        {
            Vector3 early = from + (spot - from) * CurveTurnEarly;
            return WallsBetween(spot, target, radius * RocketGrowthMargin) == 0 && WallsBetween(early, target, radius * RocketGrowthMargin) == 0;
        }

        /// <summary>A rocket past a corner fired along the gun's own aim (not exactly at the corner spot): its first leg and its turn are open.</summary>
        private bool CurveAlong(Vector3 aimDir, Vector3 spot, Vector3 target)
        {
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            Vector3 dir = aimDir; dir.y = 0f;
            if (def == null || dir.sqrMagnitude < 1e-4f) return false;
            float radius = Mathf.Max(0.02f, def.ProjectileRadius);
            Vector3 from = Muzzle();
            Vector3 aimedSpot = from + dir.normalized * Flat(spot, from);
            return CurveFirstLegOpen(from, aimedSpot, radius) && CurveSecondLegOpen(from, aimedSpot, target, radius);
        }

        /// <summary>A gun whose rounds scatter in a cone (Herbert's SMG): the middle half of the cone it fires through now is open to the target
        /// too, not only its centre line.</summary>
        private bool SpreadOpen(float distance)
        {
            WeaponDefinition def = weapon != null ? weapon.WeaponForNextShot : null;
            if (def == null || def.Simultaneous || aim == null) return true;
            float half = aim.EffectiveConeAngle * 0.25f;
            if (half < 0.5f) return true;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 edge = Quaternion.Euler(0f, side * half, 0f) * aimDirection;
                if (WallsBetween(Muzzle(), Muzzle() + edge * distance, ShotRadius()) > 0) return false;
            }
            return true;
        }

        private const float CoverWallSeconds = 10f;
        private const int CoverWallRays = 5;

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

        /// <summary>The trigger for the kit's gun: a charging gun held then let go (BotKitRules.HoldCharge; kept while its line is shut), a
        /// guided rocket clicked, and turned only at turnAt (BotKitRules.ClickRocket); every other gun as the fire rule says.</summary>
        private bool KitTrigger(bool want, bool wasDown, bool canAct, bool lineOpen, Vector3? turnAt)
        {
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            if (!KitMode || def == null) return want;
            if (def.CanCharge)
            {
                if (wasDown && chargeSince < 0f) chargeSince = Time.time;
                bool hold = BotKitRules.HoldCharge(want, wasDown, wasDown ? Time.time - chargeSince : 0f, cfg.ChargeReleaseSeconds, lineOpen);
                if (hold && !wasDown) chargeSince = Time.time;
                if (!hold) chargeSince = -1f;
                // The release fired the shot: a peeking kit hops back into cover.
                if (!hold && wasDown && kitBot != null && kitBot.PeeksFromCover) hideUntil = Time.time + kitBot.HideSeconds;
                return hold;
            }
            if (def.IsGuided)
            {
                bool waiting = weapon.GuidedRocketWaiting;
                bool click = BotKitRules.ClickRocket(want && canAct, wasDown, waiting, weapon.GuidedRocketInReach, turnAt.HasValue);
                if (click && waiting) tally.RocketTurns++;
                if (click && waiting && rescueTurn) tally.CurveRescues++;
                // Once a rocket has turned or gone off, a peeking kit ducks back into cover before the next.
                if (rocketWasWaiting && !waiting && kitBot != null && kitBot.PeeksFromCover) hideUntil = Time.time + kitBot.HideSeconds;
                rocketWasWaiting = waiting;
                return click;
            }
            return want;
        }

        /// <summary>Where to turn Missile Marcel's waiting rocket now (BotKitRules.RocketTurnNow): onto the point the target will be at when the
        /// rocket gets there; null for no turn.</summary>
        private Vector3? RocketTurnPoint(bool seen, PhotonView body, bool aimingAbility)
        {
            WeaponDefinition def = weapon != null ? weapon.Weapon : null;
            if (def != null && def.IsGuided && !weapon.GuidedRocketWaiting && Time.time - weapon.LastShotTime > 0.5f) curveTurnMetres = 0f;
            if (def == null || !def.IsGuided || !weapon.GuidedRocketWaiting || body == null) return null;
            rescueTurn = false;
            Vector3? flying = weapon.GuidedRocketPosition;
            if (!flying.HasValue || !weapon.GuidedRocketInReach) { rocketSeenAt = null; return null; }
            // The turn reaches the rocket a round trip to the server later: it is judged from where the rocket will be by then.
            Vector3 rocket = flying.Value;
            bool tracked = rocketSeenAt.HasValue && Time.time > rocketSeenTime && Time.time - rocketSeenTime < 0.2f
                && Flat(rocket, rocketSeenAt.Value) < weapon.GuidedRocketSpeed * 0.25f + 0.5f;
            Vector3 onward = tracked ? rocket - rocketSeenAt.Value : rocket - Muzzle();
            onward.y = 0f;
            rocketSeenAt = flying.Value;
            rocketSeenTime = Time.time;
            if (onward.sqrMagnitude > 1e-4f) rocket += onward.normalized * weapon.GuidedRocketSpeed * SendLagSeconds;
            Vector3 enemy = body.transform.position;
            Vector3 moving = targetVelocity;
            // A rocket sent past a corner still turns onto where its team last saw the target, if that was a moment ago.
            if (!seen && curveTurnMetres > 0f && lastSeen.TryGetValue(target, out var last0) && Time.time - last0.time <= CurveSightSeconds)
            {
                enemy = last0.position;
                moving = Vector3.zero;
                seen = true;
            }
            Vector3 point = enemy + moving * (Flat(rocket, enemy) / Mathf.Max(1f, weapon.GuidedRocketSpeed));
            point.y = enemy.y;
            bool clear = RocketFlightClear(rocket, point, def.ProjectileRadius);
            // A rocket past a corner whose led point is still behind the wall turns onto the target itself if that flight is open.
            if (!clear && curveTurnMetres > 0f && RocketFlightClear(rocket, enemy, def.ProjectileRadius))
            {
                point = new Vector3(enemy.x, enemy.y, enemy.z);
                clear = true;
            }
            Vector3 toRocket = rocket - Position; toRocket.y = 0f;
            Vector3 toPoint = point - Position; toPoint.y = 0f;
            bool ahead = Vector3.Dot(toRocket, toPoint) > 0f;
            float last = def.GuidedRedirectRange - cfg.RocketTurnLastMetres;
            // A rocket sent past a corner turns as soon as it is out beyond the corner with a clear flight to the target.
            if (curveTurnMetres > 0f) last = Mathf.Min(last, curveTurnMetres * CurveTurnEarly);
            bool now = BotKitRules.RocketTurnNow(seen, aimingAbility, clear, ahead, Flat(rocket, point), Flat(rocket, Position), cfg.RocketTurnNearMetres, last);
            if (now) return point;
            // A rocket past a corner out at its corner spot with no open turn: sent where it gets nearest the target, if that beats flying on.
            // Any rocket about to fly into a wall short of the target gets the same: its one turn is better spent than lost on the wall.
            bool pastSpot = curveTurnMetres > 0f && Flat(rocket, Position) >= curveTurnMetres;
            bool wallAhead = onward.sqrMagnitude > 1e-4f && Flat(rocket, Position) < Flat(enemy, Position)
                && Physics.SphereCast(rocket, def.ProjectileRadius * RocketGrowthMargin, onward.normalized, out _, WallAheadMetres, WallMask, QueryTriggerInteraction.Ignore);
            if (seen && !aimingAbility && (pastSpot || wallAhead) && RocketRescue(rocket, onward, enemy, def, out Vector3 rescue))
            {
                rescueTurn = true;
                return rescue;
            }
            return null;
        }

        /// <summary>Of the target and points beside it, the turn whose flight (to that point, or to the first wall on the way) passes nearest
        /// the target, if nearer than the rocket flying straight on; turns back past him are not taken.</summary>
        private bool RocketRescue(Vector3 rocket, Vector3 onward, Vector3 enemy, WeaponDefinition def, out Vector3 at)
        {
            at = default;
            Vector3 toEnemy = enemy - rocket; toEnemy.y = 0f;
            if (onward.sqrMagnitude < 0.01f || toEnemy.sqrMagnitude < 0.01f) return false;
            float radius = def.ProjectileRadius * RocketGrowthMargin;
            float left = Mathf.Max(1f, def.MaxRange - Flat(rocket, Muzzle()));
            float best = PassesAt(rocket, onward.normalized, left, radius, enemy) - 0.5f;
            Vector3 across = Vector3.Cross(Vector3.up, toEnemy.normalized);
            bool found = false;
            foreach (float metres in RescueAcross)
            {
                Vector3 point = enemy + across * metres; point.y = enemy.y;
                Vector3 way = point - rocket; way.y = 0f;
                Vector3 fromSelf = point - Position; fromSelf.y = 0f;
                if (way.sqrMagnitude < 0.01f || Vector3.Dot(rocket - Position, fromSelf) <= 0f) continue;
                float passes = PassesAt(rocket, way.normalized, way.magnitude, radius, enemy);
                if (passes < best) { best = passes; at = point; found = true; }
            }
            return found;
        }

        /// <summary>How near a rocket flying from `from` along dir for metres (or to the first wall) passes the target.</summary>
        private float PassesAt(Vector3 from, Vector3 dir, float metres, float radius, Vector3 enemy)
        {
            float length = Physics.SphereCast(from, radius, dir, out RaycastHit hit, metres, WallMask, QueryTriggerInteraction.Ignore) ? hit.distance : metres;
            Vector3 rel = enemy - from; rel.y = 0f;
            float along = Mathf.Clamp(Vector3.Dot(rel, dir), 0f, length);
            Vector3 nearest = from + dir * along;
            return Flat(nearest, enemy);
        }

        // ---- the abilities ----

        /// <summary>Its own guided missile is in the air: the bot's aim steers it.</summary>
        private bool SteersMissile => Module(AbilitySlot.Attachment) is GuidedMissileAbility missile && missile.Driving;

        private float MissileMetres() =>
            Module(AbilitySlot.Attachment) is GuidedMissileAbility missile ? Flat(missile.MissilePosition, Position) : 0f;

        /// <summary>The fighting spot's side of the enemy, turned toward the weak spot this bot's team opened on it when that spot stands on the map and has
        /// a line to the enemy; unchanged otherwise.</summary>
        private Vector3 TowardWeakSide(Vector3 enemy, Vector3 away, float keep)
        {
            if (!enemyBodies.TryGetValue(target, out PhotonView body) || body == null || !body.TryGetComponent(out WeakSpot spot) || !spot.IsOpen
                || !FriendlyFire.IsSelfOrTeammate(spot.OpenerActor, view.OwnerActorNr, spot.OpenerTeam, Team)) return away;
            float turn = BotKitAbilityRules.WeakSideTurn(WeakSpotRule.Bearing(away), spot.Side, cfg.WeakSideTurnDegrees);
            Vector3 turned = Quaternion.Euler(0f, turn, 0f) * away;
            if (!UnityEngine.AI.NavMesh.SamplePosition(enemy + turned * keep, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) return away;
            return WallsBetween(hit.position + Vector3.up * (Muzzle().y - Position.y), enemy, ShotRadius()) == 0 ? turned : away;
        }

        // An enemy missile counts as coming at this bot when it points this close to it.
        private const float MissileComingDegrees = 40f;

        /// <summary>The nearest enemy missile coming at this bot that its gun can reach (BotKitAbilityRules.ShootsMissile), and where to aim at it.</summary>
        private bool IncomingMissile(float range, out Vector3 at)
        {
            at = default;
            float best = Mathf.Min(range, cfg.ShootMissileMetres);
            // By index: foreach over this list allocates, and a walking bot asks every frame.
            for (int i = 0; i < GuidedMissileBody.Live.Count; i++)
            {
                GuidedMissileBody missile = GuidedMissileBody.Live[i];
                if (missile == null || !missile.IsAlive || FriendlyFire.IsSelfOrTeammate(view.OwnerActorNr, missile.ActorNumber, Team, missile.TeamId)) continue;
                Vector3 there = missile.transform.position;
                float distance = Flat(there, Position);
                if (distance > best) continue;
                float off = Mathf.Abs(Mathf.DeltaAngle(missile.Heading, WeakSpotRule.Bearing(Position - there)));
                Vector3 floor = new Vector3(there.x, Position.y, there.z);
                if (!BotKitAbilityRules.ShootsMissile(TeamSightQuery.CanTeamSee(Team, floor), LineTo(there, ShotRadius()), distance, best, off, MissileComingDegrees)) continue;
                best = distance;
                at = floor;
            }
            return best < Mathf.Min(range, cfg.ShootMissileMetres);
        }

        private AbilityModule Module(AbilitySlot slot) => abilities.StatusFor(slot) as AbilityModule;

        /// <summary>A slot it may press now. An emergency press (an escape Blink, Second Chance under fire) does not wait for queued follow-ups:
        /// it drops them.</summary>
        private bool ReadyKit(AbilitySlot slot, bool emergency = false) =>
            abilities.BlockFor(slot) == CastBlock.None && !abilities.CasterLocked && pending.Slot == PressSlot.None && (!hasQueued || emergency)
            && BotPressRules.MayPressAgain(Time.time - lastPressAt[(int)ToPress(slot)], cfg.PressRetrySeconds);

        private bool MeterFull => ultimate != null && ultimate.IsFull;

        /// <summary>Each slot's ability by its own rule; one press per think (the first that wants it). Nothing else while Tommy's picker is open.
        /// Silviu weighs his Hook before his Zip (the better catch for a shotgun).</summary>
        private void ChooseKitAbilities()
        {
            if (Module(AbilitySlot.Mobility) is ElementTotemAbility picker && picker.PickerOpen) return;
            bool hasTarget = TryTargetPosition(out Vector3 targetAt);
            bool seen = hasTarget && Sees(target);
            float distance = hasTarget ? Flat(targetAt, Position) : float.MaxValue;
            float nearest = NearestVisibleEnemyMetres();
            Vector3 nearestAt = NearestVisibleEnemyPosition();
            float nearestInLine = NearestInLine(out Vector3 nearestInLineAt);
            if (nearest <= cfg.MotionSightMetres) lastEnemyNearAt = Time.time;
            var v = new KitView
            {
                HasTarget = hasTarget, Seen = seen, TargetAt = targetAt, Distance = distance, Nearest = nearest, NearestAt = nearestAt,
                NearestInLine = nearestInLine, NearestInLineAt = nearestInLineAt,
                InLine = seen && LineTo(targetAt, 0.1f),
                Retreating = stance == BotStance.Retreat,
                Quiet = Time.time - lastEnemySeenAt >= cfg.SprintQuietSeconds,
                GoalMetres = goal.HasValue ? Flat(goal.Value, Position) : 0f,
            };
            if (Module(AbilitySlot.Attachment) is HookAbility)
            {
                Use(AbilitySlot.Attachment, PressSlot.Attachment, v);
                Use(AbilitySlot.Mobility, PressSlot.Mobility, v);
                Use(AbilitySlot.Ultimate, PressSlot.Ultimate, v);
                return;
            }
            Use(AbilitySlot.Mobility, PressSlot.Mobility, v);
            Use(AbilitySlot.Ultimate, PressSlot.Ultimate, v);
            Use(AbilitySlot.Attachment, PressSlot.Attachment, v);
        }

        private struct KitView
        {
            public bool HasTarget, Seen, InLine, Retreating, Quiet;
            public Vector3 TargetAt, NearestAt, NearestInLineAt;
            public float Distance, Nearest, NearestInLine, GoalMetres;
        }

        /// <summary>A press of an ability that needs a line, noting whether it had one (a cast without one counts as wasted).</summary>
        private void PressWithLine(PressSlot key, Vector3? aimAt, bool hadLine)
        {
            if (pending.Slot != PressSlot.None) return;
            pressHadLine[(int)key] = hadLine;
            Press(key, aimAt);
        }

        private void Use(AbilitySlot slot, PressSlot key, KitView v)
        {
            AbilityModule module = Module(slot);
            if (module == null) return;
            bool ready = ReadyKit(slot);
            bool ultimateReady = ready && MeterFull;
            bool rocketOut = weapon != null && weapon.Weapon != null && weapon.Weapon.IsGuided && weapon.GuidedRocketWaiting;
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
                    if (ready && BotKitAbilityRules.CoverUse(v.HasTarget, lineWasOpen, v.Distance, WeaponRange(), cfg.CoverBankMinMetres, cfg.CoverReachFraction,
                            v.Seen, Health01, cfg.CoverHealth, cfg.CoverHurtMinMetres))
                        PlaceCover(key, v);
                    break;
                case AoeZoneAbility zone:
                    if (zone.CanThrow)
                    {
                        // The zone is out and follows him: throw it onto a hurt teammate near him (no meter).
                        if (ready && HurtTeammateNear(cfg.HerbertHealZoneMetres, cfg.FenceHurtHealth, out Vector3 mateAt)) Press(key, mateAt);
                    }
                    else if (ultimateReady && BotAbilityRules.HealZone(v.HasTarget || v.Retreating, Health01, LowestTeammateHealthNear(cfg.HerbertHealZoneMetres), cfg.HealZoneHealth))
                        Press(key, null);
                    break;
                case ElectricFenceAbility _:
                    bool hookLanded = Time.time - lastHookAt <= cfg.FenceAfterHookSeconds && v.HasTarget && v.Distance <= cfg.FenceMetres;
                    bool closeHurt = NearestInLineHealth01(cfg.FenceMetres) < cfg.FenceHurtHealth;
                    if (ultimateReady && BotKitAbilityRules.SilviuFence(hookLanded, EnemiesInLineWithin(cfg.FenceMetres), closeHurt)) Press(key, null);
                    break;
                case BlinkAbility _:
                    if (ReadyKit(slot, true) && BotKitAbilityRules.BlinkEscape(Health01, cfg.KitBlinkHealth, HitByOneWithLine(), v.Nearest, cfg.KitBlinkEnemyMetres)
                        && BlinkSpot(v, out Vector3 landing))
                    {
                        queuedPresses.Clear();
                        Press(key, landing);
                    }
                    break;

                // The kits' own.
                case HookAbility hook:
                    if (ready && BotKitAbilityRules.Hook(v.Seen, v.Distance, cfg.HookMinMetres, Mathf.Min(cfg.HookMaxMetres, hook.Range), v.Seen && ClearShot(v.TargetAt),
                            Health01, cfg.HookMinHealth))
                        Press(key, v.TargetAt);
                    break;
                case DomeAbility _:
                    if (ready && BotKitAbilityRules.Dome(v.Seen, Health01, cfg.DomeHealth, v.NearestInLine, cfg.DomeEnemyMetres))
                        PressWithLine(key, Position + aimDirection * 0.5f, v.NearestInLine <= cfg.DomeEnemyMetres || Health01 <= cfg.DomeHealth);
                    break;
                case MineAbility _:
                    if (ready && BotKitAbilityRules.Trap(v.NearestInLine, cfg.TrapEnemyMetres)) PressWithLine(key, v.NearestInLineAt, true);
                    break;
                case LazerLanceAbility _:
                    if (ultimateReady && BotKitAbilityRules.Lance(v.Seen, v.Distance, cfg.LanceMetres, Time.time - targetSeenSince, cfg.LanceSeenSeconds))
                        Press(key, v.TargetAt);
                    break;
                case FlameWallAbility _:
                    if (ready && BotKitAbilityRules.FlameWall(v.InLine, v.Distance, cfg.FlameWallMetres))
                        PressWithLine(key, v.Retreating ? Position + (v.TargetAt - Position).normalized * cfg.FlameWallRetreatMetres : v.TargetAt, true);
                    break;
                case FireTrailAbility _:
                    if (ready && BotKitAbilityRules.FireTrail(v.HasTarget, v.Distance, FightMax, cfg.FireTrailMetres, v.Retreating, v.Nearest, v.Quiet, v.GoalMetres))
                        Press(key, null);
                    break;
                case FuseAbility _:
                    if (ultimateReady && BotKitAbilityRules.Fuse(EnemiesInLineWithin(cfg.FuseMetres), cfg.FuseEnemies, CloseEnemyHeldOrSlowed(cfg.FuseCloseMetres),
                            Health01, cfg.FuseMinHealth))
                        Press(key, null);
                    break;
                case PortalPadsAbility _:
                    if (ready && BotKitAbilityRules.PortalHop(v.Retreating, v.Nearest, cfg.PortalEnemyMetres, cfg.PortalSafeMetres, v.Quiet, v.HasTarget, v.GoalMetres,
                            cfg.PortalTravelMetres))
                        HopByPortal(key);
                    break;
                case MotionSightAbility _:
                    if (ultimateReady && BotKitAbilityRules.MotionSight(Time.time - lastEnemyNearAt, cfg.ZoneIntelSeconds, v.NearestInLine <= cfg.MotionSightMetres))
                        Press(key, null);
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
                case GuidedMissileAbility missile:
                    if (ready && BotKitAbilityRules.Missile(v.Seen, v.Distance, cfg.MissileMinMetres, cfg.MissileMetres, v.Seen && LineTo(v.TargetAt, missile.StickRadius)))
                        PressWithLine(key, v.TargetAt, true);
                    break;
                case SonicPulseAbility pulse:
                    if (ready && BotKitAbilityRules.Pulse(v.NearestInLine, Mathf.Min(cfg.PulseMetres, pulse.ConeRange))) PressWithLine(key, v.NearestInLineAt, true);
                    break;
                case SkyBeamAbility sky:
                    // A burning beam is steered without the meter (the ability's own readiness allows it).
                    if (ready && BotKitAbilityRules.SkyBeam(v.Seen, v.Distance, Mathf.Min(cfg.SkyBeamMetres, sky.Range), MeterFull, sky.IsActive,
                            Time.time - lastSteerAt, cfg.SkyBeamSteerSeconds))
                    {
                        lastSteerAt = Time.time;
                        Press(key, v.TargetAt);
                    }
                    break;
                case LinkAbility link:
                    if (ready && !rocketOut && BotKitAbilityRules.Link(v.Seen, v.Distance, Mathf.Min(cfg.LinkMetres, link.MarkerRange),
                            v.Seen && LineTo(v.TargetAt, link.MarkerRadius)))
                    {
                        Vector3 second;
                        bool hasSecond = SecondEnemy(v.TargetAt, cfg.LinkMetres, link.MaxApart * LinkApartShare, out second, out int secondActor)
                            && LineTo(second, link.MarkerRadius);
                        if (!hasSecond && !SecondLinkWallSpot(v.TargetAt, link, out second)) break;
                        // The first marker goes where the target will be when it gets there, unless that spot is behind a wall.
                        Vector3 led = v.TargetAt + targetVelocity * (v.Distance / Mathf.Max(1f, link.MarkerSpeed) + SendLagSeconds);
                        led.y = v.TargetAt.y;
                        Vector3 linkAt = LineTo(led, link.MarkerRadius) ? led : v.TargetAt;
                        PressWithLine(key, linkAt, LineTo(linkAt, link.MarkerRadius));
                        Queue(key, second, cfg.LinkSecondSeconds);
                        linkSecond = (hasSecond ? secondActor : -1, second, Time.time, linkAt, target, key, true);
                    }
                    break;
                case SecondChanceAbility _:
                    bool exposed = v.Nearest < float.MaxValue && EnemyLineTo(v.NearestAt, Position);
                    if (ReadyKit(slot, true) && MeterFull
                        && BotKitAbilityRules.SecondChance(Health01, cfg.SecondChanceHealth, HitWithin(cfg.SecondChanceHitSeconds), EnemiesWithin(FightMax), v.Nearest,
                            cfg.SecondChanceCloseMetres, HealthLostLately(), cfg.SecondChanceLossFraction, exposed, cfg.SecondChanceWaitHealth))
                    {
                        queuedPresses.Clear();
                        Press(key, null);
                    }
                    break;
                case InvulnerabilityAbility _:
                    if (ultimateReady && BotKitAbilityRules.Shield(v.HasTarget, Health01, cfg.ShieldHealth)) Press(key, null);
                    break;
                case AirTotemAbility _:
                    if (ready && BotKitAbilityRules.AirTotem(v.InLine, v.Distance, cfg.AirTotemMetres)) Press(key, v.TargetAt);
                    break;
                case ElementTotemAbility _:
                    if (ready) PlaceTotem(key, v);
                    break;
                case TotemBurstAbility _:
                    if (ultimateReady && TotemBurstWanted(v)) Press(key, null);
                    break;
            }
        }

        /// <summary>Tommy's burst where it goes off, at his totem (BotKitAbilityRules.TotemBurst).</summary>
        private bool TotemBurstWanted(KitView v)
        {
            ElementTotem totem = ElementTotem.LiveFor(view.OwnerActorNr);
            if (totem == null) return false;
            BotTotemChoice element = totem.Element == TotemElement.Ice ? BotTotemChoice.Water : totem.Element == TotemElement.Earth ? BotTotemChoice.Earth
                : totem.Element == TotemElement.Fire ? BotTotemChoice.Fire : BotTotemChoice.None;
            int matesNear = 0;
            foreach (var (_, at) in mates)
                if (Flat(at, totem.Position) <= TotemBurstReach) matesNear++;
            return BotKitAbilityRules.TotemBurst(true, element, v.HasTarget ? Flat(v.TargetAt, totem.Position) : float.MaxValue, v.Seen, matesNear, TotemBurstReach);
        }

        // Totem Burst's reach round the totem (Totem Burst.prefab: earth and ice radius 5).
        private const float TotemBurstReach = 5f;

        /// <summary>A living teammate within metres below health01, the most hurt first (Herbert throws his Heal Zone onto them).</summary>
        private bool HurtTeammateNear(float metres, float health01, out Vector3 at)
        {
            at = default;
            float lowest = health01;
            int team = Team;
            foreach (Photon.Realtime.Player player in PhotonNetwork.CurrentRoom.Players.Values)
            {
                if (player.ActorNumber == view.OwnerActorNr || Overpower.Net.Teams.IsSpectator(player) || !Overpower.Net.Teams.TryGetTeam(player, out int theirs) || theirs != team) continue;
                PhotonView body = PlayerLookup.GetPhotonViewFor(player.ActorNumber);
                PlayerHealth h = body != null ? body.GetComponent<PlayerHealth>() : null;
                if (h == null || !h.IsAlive || h.MaxHealth <= 0f || Flat(body.transform.position, Position) > metres) continue;
                float f = h.Health / h.MaxHealth;
                if (f >= lowest) continue;
                lowest = f;
                at = body.transform.position;
            }
            return lowest < health01;
        }

        /// <summary>The health (0..1) of the nearest enemy in its line within metres; 1 with none.</summary>
        private float NearestInLineHealth01(float metres)
        {
            float best = float.MaxValue, health01 = 1f;
            foreach (var (actor, distance) in visible)
            {
                if (distance > metres || distance >= best || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null || !LineTo(body.transform.position, 0.1f)) continue;
                PlayerHealth h = body.GetComponent<PlayerHealth>();
                if (h == null || h.MaxHealth <= 0f) continue;
                best = distance;
                health01 = h.Health / h.MaxHealth;
            }
            return health01;
        }

        /// <summary>A seen enemy within metres that is held, stunned or slowed (Firebob's one-enemy Fuse).</summary>
        private bool CloseEnemyHeldOrSlowed(float metres)
        {
            foreach (var (actor, distance) in visible)
            {
                if (distance > metres || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null) continue;
                PlayerStatusEffects status = body.GetComponent<PlayerStatusEffects>();
                if (status != null && (status.IsHeld || status.IsStunned || status.Slow > 0f)) return true;
            }
            return false;
        }

        /// <summary>Marcel's Blink landing (BotKitAbilityRules.BlinkPick): straight away from the nearest enemy that shot him with a line (else the
        /// nearest enemy), or 45 or 90 degrees off it, on the map, reachable in a straight line, and out of the line of every enemy that shot him
        /// lately and of the nearest; the one nearest his zone or Tier II.</summary>
        private bool BlinkSpot(KitView v, out Vector3 at)
        {
            at = default;
            Vector3 threat = v.Nearest < float.MaxValue ? v.NearestAt : v.HasTarget ? v.TargetAt : Position - transform.forward;
            float closestShooter = float.MaxValue;
            foreach (Vector3 shooter in shooterSpots)
                if (Flat(shooter, Position) < closestShooter) { closestShooter = Flat(shooter, Position); threat = shooter; }
            Vector3 away = Position - threat; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();
            blinkSpots.Clear();
            foreach (float turn in BlinkTurns)
            {
                Vector3 spot = Position + Quaternion.Euler(0f, turn, 0f) * away * BlinkAwayMetres;
                bool standable = UnityEngine.AI.NavMesh.SamplePosition(spot, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)
                    && (director == null || director.NavMesh.ClearWalk(Position, hit.position));
                Vector3 landing = standable ? hit.position : spot;
                bool hidden = !EnemyLineTo(threat, landing) && (v.Nearest == float.MaxValue || !EnemyLineTo(v.NearestAt, landing));
                for (int s = 0; hidden && s < shooterSpots.Count; s++) hidden = !EnemyLineTo(shooterSpots[s], landing);
                blinkSpots.Add((landing, standable, hidden));
            }
            Vector3 prefer = objectiveZone >= 0 ? objectiveCentre : ownTierTwo >= 0 && BuildingManager.Instance != null
                && BuildingManager.Instance.TryGetZoneCentre(ownTierTwo, out Vector3 tierTwo) ? tierTwo : HomePoint();
            int pick = BotKitAbilityRules.BlinkPick(blinkSpots, prefer);
            if (pick < 0) return false;
            at = blinkSpots[pick].at;
            return true;
        }

        /// <summary>Marcel's second Link marker with no second enemy: a wall beside the target (BotKitAbilityRules.SecondLinkWall), found by
        /// rays from the target in twelve directions as far as the marks may be apart and his marker still reaches.</summary>
        private bool SecondLinkWallSpot(Vector3 first, LinkAbility link, out Vector3 at)
        {
            wallHits.Clear();
            float reach = link.MarkerRange;
            float length = Mathf.Min(link.MaxApart, reach - Flat(first, Position));
            Vector3 from = new Vector3(first.x, Muzzle().y, first.z);
            if (length > 0.5f)
                for (int i = 0; i < LinkWallDirections; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, i * (360f / LinkWallDirections), 0f) * Vector3.forward;
                    if (!Physics.Raycast(from, dir, out RaycastHit hit, length, WallMask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 point = hit.point - dir * (link.MarkerRadius + 0.05f);
                    Vector3 toWall = hit.point - Muzzle(); toWall.y = 0f;
                    // The marker must reach this wall itself: the first wall on its way from him is this one.
                    bool clear = toWall.magnitude > 0.1f && Physics.SphereCast(Muzzle(), link.MarkerRadius, toWall.normalized, out RaycastHit first2, toWall.magnitude + 0.5f,
                        WallMask, QueryTriggerInteraction.Ignore) && first2.collider == hit.collider;
                    wallHits.Add((point, clear));
                }
            return BotKitAbilityRules.SecondLinkWall(Position, first, wallHits, cfg.LinkWallMinDegrees, reach, out at);
        }

        /// <summary>Tommy opens his picker and places the element BotKitAbilityRules.Totem chooses with the key that picks it (Shift Fire,
        /// right click Earth, Space Water), in one go. Earth goes between the zone he holds and the target, or in front of a chaser.</summary>
        private void PlaceTotem(PressSlot key, KitView v)
        {
            bool onZone = (objectiveUrgent || (kitBot != null && kitBot.TotemOnZone)) && objectiveStanding && objectiveZone >= 0;
            bool pushed = onZone || stance != BotStance.Fight;
            bool backLine = false;
            foreach (var (_, at) in mates)
                if (Flat(at, v.TargetAt) < v.Distance - 1f) backLine = true;
            bool rangedTarget = false;
            Photon.Realtime.Player enemy = target >= 0 && PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.GetPlayer(target) : null;
            if (enemy != null)
            {
                BotConfig.KitBot line = cfg.KitBotFor(KitClaims.KitOf(enemy));
                rangedTarget = line != null && line.Range == BotConfig.Laser;
            }
            BotTotemChoice choice = BotKitAbilityRules.Totem(pushed, v.Seen, v.Distance, cfg.TotemCloseMetres, cfg.ElementTotemMetres, v.InLine, backLine, rangedTarget);
            if (choice == BotTotemChoice.None) return;
            PressSlot pick = choice == BotTotemChoice.Earth ? PressSlot.Attachment : choice == BotTotemChoice.Water ? PressSlot.Ultimate : PressSlot.Mobility;
            Vector3 spot;
            if (choice == BotTotemChoice.Earth)
            {
                Vector3 from = onZone ? objectiveCentre : v.TargetAt;
                Vector3 toward = onZone ? v.TargetAt - objectiveCentre : Position - v.TargetAt;
                toward.y = 0f;
                spot = from + (toward.sqrMagnitude > 0.01f ? toward.normalized * Mathf.Min(cfg.TotemEarthAheadMetres, toward.magnitude) : Vector3.zero);
            }
            else spot = choice == BotTotemChoice.Water ? Position + aimDirection * 0.5f : v.TargetAt;
            Press(key, spot);
            Queue(pick, spot, PickerFollowUpSeconds, NeedsPicker.Totem);
        }

        /// <summary>Bruno's Cover as a bank wall: to one side of the line to his target, turned (BotKitRules.CoverTurns) so his rounds bounce off it
        /// to the target; the side whose bounce reaches it (BotKitRules.BankHits), none when neither does. Right click shows it, Space/Shift turn
        /// it, right click places it; TryBankShot then tries this wall first.</summary>
        private void PlaceCover(PressSlot key, KitView v)
        {
            Vector3 toTarget = v.TargetAt - Position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) return;
            float range = WeaponRange();
            Vector3 chosen = default;
            int chosenTurns = 0;
            bool found = false;
            for (int s = 0; s < 2 && !found; s++)
            {
                float sideSign = (s == 0 ? 1f : -1f) * (strafeSide >= 0 ? 1f : -1f);
                Vector3 side = Vector3.Cross(Vector3.up, toTarget.normalized) * sideSign;
                Vector3 spot = Position + toTarget * 0.5f + side * cfg.CoverBankSideMetres;
                int turns = BotKitRules.CoverTurns(Position, spot, v.TargetAt, cfg.CoverTurnDegrees, cfg.CoverMaxTurns);
                Vector3 incoming = spot - Position; incoming.y = 0f;
                Vector3 normal = Quaternion.Euler(0f, turns * cfg.CoverTurnDegrees, 0f) * incoming.normalized;
                Vector3 bounce = Vector3.Reflect(incoming.normalized, normal);
                if (!BotKitRules.BankHits(spot, bounce, v.TargetAt, BankTolerance * 2f, range - incoming.magnitude)) continue;
                if (!LineTo(spot, 0.1f) || WallsBetween(new Vector3(spot.x, Muzzle().y, spot.z), v.TargetAt, 0.1f) > 0) continue;
                chosen = spot;
                chosenTurns = turns;
                found = true;
            }
            if (!found) return;
            coverWallAt = chosen;
            coverWallSince = Time.time;
            Press(key, chosen);
            PressSlot turnKey = chosenTurns > 0 ? PressSlot.Ultimate : PressSlot.Mobility;
            for (int i = 0; i < Mathf.Abs(chosenTurns); i++)
                Queue(turnKey, chosen, PickerFollowUpSeconds, NeedsPicker.Cover);
            Queue(key, chosen, PickerFollowUpSeconds, NeedsPicker.Cover);
        }

        /// <summary>Bruno's hop: the first pad a step ahead on his way, the second further along; then he stands on the first until he travels.</summary>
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
            portalPad = first;
            portalStandUntil = Time.time + PadFollowUpSeconds + cfg.PortalStandSeconds;
        }

        /// <summary>For Marcel's second Link marker: of the other seen enemies within metres of him, the nearest to the first, if within apart of it.</summary>
        private bool SecondEnemy(Vector3 first, float metres, float apart, out Vector3 at, out int actorAt)
        {
            at = default;
            actorAt = -1;
            float best = float.MaxValue;
            foreach (var (actor, distance) in visible)
            {
                if (actor == target || distance > metres || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null) continue;
                float d = Flat(body.transform.position, first);
                if (d <= apart && d < best) { best = d; at = body.transform.position; actorAt = actor; }
            }
            return best < float.MaxValue;
        }

        /// <summary>What a queued key needs still open when it goes: Tommy's element picker or Bruno's Cover hologram.</summary>
        private enum NeedsPicker { None, Totem, Cover }

        /// <summary>A follow-up press (the second marker, the second pad, the picked element) after seconds.</summary>
        private void Queue(PressSlot slot, Vector3? aimAt, float seconds, NeedsPicker needs = NeedsPicker.None)
        {
            float after = queuedPresses.Count > 0 ? queuedPresses[queuedPresses.Count - 1].At : Time.time;
            queuedPresses.Add((new PendingPress { Slot = slot, Stage = 0, AimAt = aimAt, Needs = (int)needs }, Mathf.Max(after, Time.time) + seconds));
        }

        private void StartQueuedPress()
        {
            if (!hasQueued || Time.time < queuedPresses[0].At) return;
            PendingPress queued = queuedPresses[0].Press;
            queuedPresses.RemoveAt(0);
            if (!Alive) return;
            // Its picker or hologram closed (cancelled, or timed out): the keys left would cast other abilities. Drop them.
            bool open = queued.Needs == (int)NeedsPicker.Totem ? Module(AbilitySlot.Mobility) is ElementTotemAbility t && t.PickerOpen
                : queued.Needs != (int)NeedsPicker.Cover || (Module(AbilitySlot.Attachment) is DeployableCoverAbility c && c.PickerOpen);
            if (!open)
            {
                queuedPresses.Clear();
                return;
            }
            if (linkSecond.queued && queued.Slot == linkSecond.key)
            {
                linkSecond.queued = false;
                queued.AimAt = LinkSecondAim(queued.AimAt);
            }
            pending = queued;
        }

        // Marcel's second Link marker, queued: the enemy it was meant for (-1 for a wall), where and when that enemy stood, the first marker's spot.
        private (int actor, Vector3 at, float when, Vector3 first, int firstActor, PressSlot key, bool queued) linkSecond
            = (-1, default, 0f, default, -1, PressSlot.None, false);
        // The second enemy must stand this share of the Link's reach from the first (they move while the markers fly).
        private const float LinkApartShare = 0.75f;

        /// <summary>Where a marker sent now meets this enemy (led by its pace since the first marker), if that is in reach, within the Link's
        /// reach of the mark and in his line.</summary>
        private bool LinkEnemyNear(LinkAbility link, Vector3 mark, int actor, out Vector3 at)
        {
            at = default;
            if (actor < 0 || !Sees(actor) || !enemyBodies.TryGetValue(actor, out PhotonView body) || body == null) return false;
            Vector3 now = body.transform.position;
            Vector3 pace = actor == target ? targetVelocity : Vector3.zero;
            pace.y = 0f;
            Vector3 led = now + pace * (Flat(now, Position) / Mathf.Max(1f, link.MarkerSpeed) + SendLagSeconds);
            led.y = now.y;
            foreach (Vector3 spot in new[] { led, now })
                if (Flat(spot, Position) <= link.MarkerRange && Flat(spot, mark) <= link.MaxApart * 0.9f && LineTo(spot, link.MarkerRadius))
                {
                    at = spot;
                    return true;
                }
            return false;
        }

        /// <summary>The second marker as it goes: the enemy it was meant for where it will be when the marker gets there (its pace since the
        /// first marker), or where it stands; with neither in his line, a wall beside the first marker; else the spot it was queued with.</summary>
        private Vector3? LinkSecondAim(Vector3? queuedAt)
        {
            LinkAbility link = Module(AbilitySlot.Attachment) as LinkAbility ?? Module(AbilitySlot.Mobility) as LinkAbility ?? Module(AbilitySlot.Ultimate) as LinkAbility;
            if (link == null) return queuedAt;
            // The first marker missed its enemy and marked a wall: two walls make no Link, so the second goes for an enemy near that mark.
            if (link.FirstMarkLanded && !link.FirstMarkOnPlayer)
                return LinkEnemyNear(link, link.FirstMarkPoint, linkSecond.firstActor, out Vector3 enemyAt)
                    || LinkEnemyNear(link, link.FirstMarkPoint, linkSecond.actor, out enemyAt) ? enemyAt : queuedAt;
            if (linkSecond.actor < 0) return queuedAt;
            if (Sees(linkSecond.actor) && enemyBodies.TryGetValue(linkSecond.actor, out PhotonView body) && body != null)
            {
                Vector3 now = body.transform.position;
                float seconds = Time.time - linkSecond.when;
                Vector3 pace = seconds > 0.05f ? (now - linkSecond.at) / seconds : Vector3.zero;
                pace.y = 0f;
                Vector3 led = now + pace * (Flat(now, Position) / Mathf.Max(1f, link.MarkerSpeed) + SendLagSeconds);
                led.y = now.y;
                Vector3 firstNow = linkSecond.firstActor >= 0 && Sees(linkSecond.firstActor) && enemyBodies.TryGetValue(linkSecond.firstActor, out PhotonView firstBody)
                    && firstBody != null ? firstBody.transform.position : linkSecond.first;
                float apart = link.MaxApart * 0.9f;
                if (Flat(led, Position) <= link.MarkerRange && Flat(led, firstNow) <= apart && LineTo(led, link.MarkerRadius)) return led;
                if (Flat(now, Position) <= link.MarkerRange && Flat(now, firstNow) <= apart && LineTo(now, link.MarkerRadius)) return now;
            }
            return SecondLinkWallSpot(linkSecond.first, link, out Vector3 wall) ? wall : queuedAt;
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
