using System;
using UnityEngine;

namespace Overpower.Data
{
    /// <summary>The kit version's bots: which kit each role takes, how each kit's bot keeps its distance, the roles' choices and when each
    /// kit's three abilities are used. Read only when GameplayConfig has a kit catalogue.</summary>
    public sealed partial class BotConfig
    {
        /// <summary>How a bot plays one kit: the distance it fights at and how its gun is handled.</summary>
        [Serializable]
        public sealed class KitBot
        {
            [Tooltip("The kit this line is for.")]
            [SerializeField] private KitDefinition kit;
            [Tooltip("Which of the three builds above it plays like for shield upgrades and its range: 0 close (Shotgun), 1 mid (Burst), 2 long (Laser).")]
            [SerializeField, Range(0, 2)] private int range = 1;
            [Tooltip("The closest it likes to fight with this kit, in metres: nearer than this it backs away.")]
            [SerializeField, Min(0f)] private float fightRangeMin = 6f;
            [Tooltip("The furthest it likes to fight with this kit, in metres: further than this it walks in.")]
            [SerializeField, Min(0f)] private float fightRangeMax = 12f;
            [Tooltip("On: it stands still while it shoots a target in range (Lazer Larry, whose laser goes through walls after standing still). Off: it strafes.")]
            [SerializeField] private bool holdStillToShoot;
            [Tooltip("The items a bot buys with this kit as a laner, in order, one level per line (an item listed twice = level 2). Empty = the laners' list below.")]
            [SerializeField] private ItemDefinition[] itemsAsLaner = new ItemDefinition[0];
            [Tooltip("The items it buys with this kit as a roamer. Empty = the roamers' list below.")]
            [SerializeField] private ItemDefinition[] itemsAsRoamer = new ItemDefinition[0];
            [Tooltip("On: with this kit a laner holds its lane and defends it; it never leaves it to push a capital or an enemy Tier II, nor to help elsewhere (Lazer Larry).")]
            [SerializeField] private bool holdsLane;
            [Tooltip("In a fight it stays within this many metres of the zone it holds or goes for, strafing there instead of chasing (Lazer Larry). 0 = it follows the fight.")]
            [SerializeField, Min(0f)] private float anchorMetres;
            [Tooltip("On: it fights around corners: after each charged shot it ducks back to the last spot where the target had no line to it, for Hide Seconds, then peeks again (Charge Charlie).")]
            [SerializeField] private bool peeksFromCover;
            [Tooltip("How long it stays in cover after a shot, in seconds.")]
            [SerializeField, Min(0f)] private float hideSeconds = 1f;
            [Tooltip("On: standing on the zone it holds, with an enemy in reach, it places its Earth totem on the zone, not only when the zone is being taken (Totem Tommy).")]
            [SerializeField] private bool totemOnZone;

            public KitDefinition Kit => kit;
            public int Range => range;
            public float FightRangeMin => fightRangeMin;
            public float FightRangeMax => fightRangeMax;
            public bool HoldStillToShoot => holdStillToShoot;
            public ItemDefinition[] ItemsAsLaner => itemsAsLaner;
            public ItemDefinition[] ItemsAsRoamer => itemsAsRoamer;
            public bool HoldsLane => holdsLane;
            public float AnchorMetres => anchorMetres;
            public bool PeeksFromCover => peeksFromCover;
            public float HideSeconds => hideSeconds;
            public bool TotemOnZone => totemOnZone;
        }

        [Header("Kit bots: kits and roles")]
        [Tooltip("One line per kit: how a bot plays it. A kit with no line here is played at the mid range.")]
        [SerializeField] private KitBot[] kitBots = new KitBot[0];
        [Tooltip("The kits a laner (a bot that holds one of its team's two Tier III lanes) likes best, best first. It takes one of the first free ones (see the next line); with none of these free, the first free kit of the catalogue.")]
        [SerializeField] private KitDefinition[] lanerKits = new KitDefinition[0];
        [Tooltip("The kits a roamer (the bot that plays the centre and helps its lanes) likes best, best first.")]
        [SerializeField] private KitDefinition[] roamerKits = new KitDefinition[0];
        [Tooltip("A bot takes one of the first this-many free kits of its role's list, by chance, so matches do not always show the same kits. 1 = always the first free one.")]
        [SerializeField, Min(1)] private int kitPickAmongFirst = 3;
        [Tooltip("Humans pick first: once the match is live a bot takes its kit after this many seconds (or as soon as every human of its team holds one).")]
        [SerializeField, Min(0f)] private float kitClaimDelaySeconds = 1.5f;
        [Tooltip("A roamer whose team holds the centre goes to take an enemy Tier II next to the centre only when at most this many enemies are known near it (or that team has a player down).")]
        [SerializeField, Min(0)] private int roamerPressureMaxDefenders = 1;
        [Tooltip("A laner holding its lane goes to take the enemy Tier II next to its lane only when at most this many enemies are known near it (or that team has a player down).")]
        [SerializeField, Min(0)] private int lanerPushMaxDefenders = 0;

        [Tooltip("Dominion: a laner holding its lane with no enemy near it walks over to a teammate's fight on another zone, so a 2v2 is not always two 1v1s.")]
        [SerializeField] private bool lanersHelpFights = true;
        [Tooltip("Charge Charlie ducks back only to a cover spot within this many metres, seen in the last few seconds (Zone intel seconds); else he fights in the open.")]
        [SerializeField, Min(0f)] private float coverMaxMetres = 8f;
        [Tooltip("Bruno sets his Cover this many metres to the side of the line to his target, so his rounds can bounce off it to the target.")]
        [SerializeField, Min(0f)] private float coverBankSideMetres = 4f;
        [Tooltip("How far one turn of Bruno's Cover is, in degrees: the ability's own Turn Degrees (30).")]
        [SerializeField, Min(1f)] private float coverTurnDegrees = 30f;
        [Tooltip("The most turns his bot gives the Cover either way (2 = up to 60 degrees).")]
        [SerializeField, Range(0, 6)] private int coverMaxTurns = 2;
        [Tooltip("The items a laner buys, in order; each line is one level, so an item listed twice is bought up to level 2. Bought with gold in Conquest and with item points in Dominion, like a player.")]
        [SerializeField] private ItemDefinition[] lanerItems = new ItemDefinition[0];
        [Tooltip("The items a roamer buys, in order (see the laners' list).")]
        [SerializeField] private ItemDefinition[] roamerItems = new ItemDefinition[0];

        [Header("Kit bots: abilities")]
        [Tooltip("Shotgun Silviu hooks a target between this...")]
        [SerializeField, Min(0f)] private float hookMinMetres = 5f;
        [Tooltip("...and this many metres away (in a clear line)...")]
        [SerializeField, Min(0f)] private float hookMaxMetres = 14f;
        [Tooltip("...while above this much health (0.4 = 40%): pulling someone in is a fight it wants.")]
        [SerializeField, Range(0f, 1f)] private float hookMinHealth = 0.4f;
        [Tooltip("Heal Herbert throws his Dome on himself in a fight below this much health...")]
        [SerializeField, Range(0f, 1f)] private float domeHealth = 0.5f;
        [Tooltip("...or when an enemy comes this close, in metres, to push it out.")]
        [SerializeField, Min(0f)] private float domeEnemyMetres = 5f;
        [Tooltip("Lazer Larry tosses his Trap at an enemy that comes within this many metres of him.")]
        [SerializeField, Min(0f)] private float trapEnemyMetres = 9f;
        [Tooltip("Lazer Larry fires his Lance at a target within this many metres...")]
        [SerializeField, Min(0f)] private float lanceMetres = 26f;
        [Tooltip("...that his team has seen for at least this many seconds (he cannot move while it charges).")]
        [SerializeField, Min(0f)] private float lanceSeenSeconds = 1f;
        [Tooltip("Firebob throws his Flame wall at a target within this many metres.")]
        [SerializeField, Min(0f)] private float flameWallMetres = 10f;
        [Tooltip("Firebob runs his Fire trail when his target is further than his fight range but within this many metres (to catch it), when he backs off with an enemy near, or when he walks somewhere this far away with no enemy around.")]
        [SerializeField, Min(0f)] private float fireTrailMetres = 18f;
        [Tooltip("Firebob lights his Fuse when at least this many enemies...")]
        [SerializeField, Min(1)] private int fuseEnemies = 1;
        [Tooltip("...are within this many metres of him (he stays in the fight while it burns).")]
        [SerializeField, Min(0f)] private float fuseMetres = 5f;
        [Tooltip("Bruno Bounce hops through a pair of Portals placed along his way: when he backs off with an enemy within this many metres, or when he walks somewhere further than the next line with no enemy around.")]
        [SerializeField, Min(0f)] private float portalEnemyMetres = 12f;
        [Tooltip("How far away his goal must be for a travel hop, in metres.")]
        [SerializeField, Min(0f)] private float portalTravelMetres = 30f;
        [Tooltip("Where the first pad goes: this many metres ahead of him along his way...")]
        [SerializeField, Min(0f)] private float portalFirstPadMetres = 2.5f;
        [Tooltip("...and the second this many metres beyond the first (the pads' own reach limits it).")]
        [SerializeField, Min(0f)] private float portalHopMetres = 11f;
        [Tooltip("Bruno lights Motion Sight when an enemy was seen within this many metres of him in the last few seconds (Zone intel seconds).")]
        [SerializeField, Min(0f)] private float motionSightMetres = 23f;
        [Tooltip("Charge Charlie sends his Scout drone over the zone he goes for when it is further than this many metres...")]
        [SerializeField, Min(0f)] private float droneMinMetres = 15f;
        [Tooltip("...and his team has seen no enemy there in the last few seconds.")]
        [SerializeField, Min(0f)] private float droneQuietSeconds = 4f;
        [Tooltip("Charge Charlie launches his guided missile at a seen enemy with an open way to it, no closer than this many metres...")]
        [SerializeField, Min(0f)] private float missileMinMetres = 5f;
        [Tooltip("...and no further than this many. He then keeps his aim on the enemy, which steers it.")]
        [SerializeField, Min(0f)] private float missileMetres = 18f;
        [Tooltip("Against an enemy with a weak spot of its own team's, a bot turns its fighting spot round the enemy by up to this many degrees toward that side, when the way is free.")]
        [SerializeField, Range(0f, 180f)] private float weakSideTurnDegrees = 35f;
        [Tooltip("With no enemy in its line, a bot shoots at an enemy missile coming at it within this many metres. 0 = never.")]
        [SerializeField, Min(0f)] private float shootMissileMetres = 12f;
        [Tooltip("Charge Charlie knocks back an enemy that comes within this many metres with his Sonic Pulse.")]
        [SerializeField, Min(0f)] private float pulseMetres = 6f;
        [Tooltip("Charge Charlie calls his Sky beam on a target within this many metres...")]
        [SerializeField, Min(0f)] private float skyBeamMetres = 20f;
        [Tooltip("...and steers it onto the target again every this-many seconds while it burns.")]
        [SerializeField, Min(0.1f)] private float skyBeamSteerSeconds = 1f;
        [Tooltip("Charge Charlie lets go of his charged shot after holding it this many seconds (1.2 = the strongest level).")]
        [SerializeField, Min(0f)] private float chargeReleaseSeconds = 1.2f;
        [Tooltip("Missile Marcel turns his rocket onto the target with a second click once the rocket is this close (metres) to where the target will be...")]
        [SerializeField, Min(0f)] private float rocketTurnNearMetres = 2.5f;
        [Tooltip("...or, at the latest, when it is this many metres short of leaving his turning reach (Guided Redirect Range), so the turn still lands.")]
        [SerializeField, Min(0f)] private float rocketTurnLastMetres = 1.5f;
        [Tooltip("Missile Marcel fires his Link at a target within this many metres...")]
        [SerializeField, Min(0f)] private float linkMetres = 18f;
        [Tooltip("...and the second marker this many seconds after the first: at a second enemy if he sees one, else just past the first toward a wall.")]
        [SerializeField, Min(0f)] private float linkSecondSeconds = 0.6f;
        [Tooltip("Missile Marcel arms his invulnerability Shield in a fight below this much health.")]
        [SerializeField, Range(0f, 1f)] private float shieldHealth = 0.5f;
        [Tooltip("Missile Marcel arms his Second Chance as a fight starts while above this much health (0.6 = 60%), so a death in it brings him back strong.")]
        [SerializeField, Range(0f, 1f)] private float secondChanceHealth = 0.6f;
        [Tooltip("Totem Tommy places his Air totem when his target is within this many metres.")]
        [SerializeField, Min(0f)] private float airTotemMetres = 12f;
        [Tooltip("Totem Tommy opens his picker and places an element totem in a fight within this many metres: Earth when he is pushed or defends the zone he holds, Fire at a target in close quarters (next line), else Water from the back line.")]
        [SerializeField, Min(0f)] private float elementTotemMetres = 14f;
        [Tooltip("Close quarters for Tommy's Fire totem: a target within this many metres.")]
        [SerializeField, Min(0f)] private float totemCloseMetres = 6f;
        [Tooltip("Totem Tommy bursts his totem in a fight with his target within this many metres.")]
        [SerializeField, Min(0f)] private float totemBurstMetres = 10f;

        [Header("Kit bots: line of fire, escapes and three teams")]
        [Tooltip("After its own line to a target was shut (the target went behind a wall) and opens again, it shoots after this many seconds (a first sight still waits the full reaction time).")]
        [SerializeField, Min(0f)] private float reacquireSeconds = 0.3f;
        [Tooltip("In a fight, once its own line to the target has been shut this many seconds, it steps around the target (20 or 40 degrees either way) to a spot with a line, or walks in.")]
        [SerializeField, Min(0f)] private float lineShutMoveSeconds = 0.5f;
        [Tooltip("Bruno sets his Cover as a bank wall for a target he has no line to that is at least this many metres away...")]
        [SerializeField, Min(0f)] private float coverBankMinMetres = 6f;
        [Tooltip("...and no further than this share of his gun's range (the Cover's own reach is 70% of it).")]
        [SerializeField, Range(0f, 1f)] private float coverReachFraction = 0.7f;
        [Tooltip("Hurt in a fight (below Cover Health), he also sets it to block a chaser, but only one at least this many metres away.")]
        [SerializeField, Min(0f)] private float coverHurtMinMetres = 4f;
        [Tooltip("Bruno backs off through his Portals only while the nearest enemy is further than this many metres: he has to stand on the pad a moment to travel.")]
        [SerializeField, Min(0f)] private float portalSafeMetres = 8f;
        [Tooltip("After placing his second pad he stands on the first for at most this many seconds waiting to travel.")]
        [SerializeField, Min(0f)] private float portalStandSeconds = 2.5f;
        [Tooltip("Marcel's second Link marker, with no second enemy, goes on a wall beside the target at least this many degrees off his line to the target, so it misses the target's body.")]
        [SerializeField, Min(0f)] private float linkWallMinDegrees = 15f;
        [Tooltip("Marcel arms Second Chance only when he was hit within this many seconds...")]
        [SerializeField, Min(0f)] private float secondChanceHitSeconds = 1f;
        [Tooltip("...and an enemy is within this many metres, or two enemies are in his fight range...")]
        [SerializeField, Min(0f)] private float secondChanceCloseMetres = 10f;
        [Tooltip("...or he lost at least this share of his health (0.25 = 25%)...")]
        [SerializeField, Range(0f, 1f)] private float secondChanceLossFraction = 0.25f;
        [Tooltip("...within this many seconds.")]
        [SerializeField, Min(0.1f)] private float secondChanceLossSeconds = 2f;
        [Tooltip("Above this much health, standing in the shooter's line, he first steps out of it before arming, so he comes back somewhere safe.")]
        [SerializeField, Range(0f, 1f)] private float secondChanceWaitHealth = 0.8f;
        [Tooltip("Marcel blinks away below this much health (0.45 = 45%)...")]
        [SerializeField, Range(0f, 1f)] private float kitBlinkHealth = 0.45f;
        [Tooltip("...when the one who shot him has a line to him, or an enemy is within this many metres.")]
        [SerializeField, Min(0f)] private float kitBlinkEnemyMetres = 8f;
        [Tooltip("Firebob lights his Fuse with one enemy only when it is within this many metres and held or slowed.")]
        [SerializeField, Min(0f)] private float fuseCloseMetres = 3f;
        [Tooltip("He never lights it below this much health: it fizzles if he dies before it goes off.")]
        [SerializeField, Range(0f, 1f)] private float fuseMinHealth = 0.35f;
        [Tooltip("Backing off, Firebob throws his Flame wall this many metres toward the chaser, between them.")]
        [SerializeField, Min(0f)] private float flameWallRetreatMetres = 3f;
        [Tooltip("Silviu raises his Fence this many seconds after his Hook pulled someone in...")]
        [SerializeField, Min(0f)] private float fenceAfterHookSeconds = 1.5f;
        [Tooltip("...or when an enemy in his line within Fence metres is below this much health.")]
        [SerializeField, Range(0f, 1f)] private float fenceHurtHealth = 0.5f;
        [Tooltip("Heal Herbert counts teammates within this many metres for his Heal Zone, and throws it onto one of them below Fence Hurt Health.")]
        [SerializeField, Min(0f)] private float herbertHealZoneMetres = 10f;
        [Tooltip("Tommy's Earth totem goes this many metres from the zone centre toward the target when he holds a zone, or this far in front of a chaser.")]
        [SerializeField, Min(0f)] private float totemEarthAheadMetres = 3f;
        [Tooltip("Three teams: when two enemy teams fight each other and neither shoots at it, it waits outside their fight until one of them is below this much health, then takes the weakest.")]
        [SerializeField, Range(0f, 1f)] private float thirdPartyPickHealth = 0.5f;
        [Tooltip("While waiting it keeps this many metres beyond its fight range from them.")]
        [SerializeField, Min(0f)] private float thirdPartyHoldExtraMetres = 3f;
        [Tooltip("A team's players last seen this many metres or more from their own Tier II, fighting the third team, leave it open to the roamer.")]
        [SerializeField, Min(0f)] private float busyAwayMetres = 20f;
        [Tooltip("Dominion roamer: when another team holds the centre it leaves for it this many seconds before the payout (others: Centre Before Payout Seconds).")]
        [SerializeField, Min(0f)] private float roamerCentreEarlySeconds = 20f;
        [Tooltip("A kit bot just back from a respawn waits up to this many seconds at its team's Tier II for a teammate about to come back, and walks out with it.")]
        [SerializeField, Min(0f)] private float kitWalkOutSeconds = 3f;

        public float ReacquireSeconds => reacquireSeconds;
        public float LineShutMoveSeconds => lineShutMoveSeconds;
        public float CoverBankMinMetres => coverBankMinMetres;
        public float CoverReachFraction => coverReachFraction;
        public float CoverHurtMinMetres => coverHurtMinMetres;
        public float PortalSafeMetres => portalSafeMetres;
        public float PortalStandSeconds => portalStandSeconds;
        public float LinkWallMinDegrees => linkWallMinDegrees;
        public float SecondChanceHitSeconds => secondChanceHitSeconds;
        public float SecondChanceCloseMetres => secondChanceCloseMetres;
        public float SecondChanceLossFraction => secondChanceLossFraction;
        public float SecondChanceLossSeconds => secondChanceLossSeconds;
        public float SecondChanceWaitHealth => secondChanceWaitHealth;
        public float KitBlinkHealth => kitBlinkHealth;
        public float KitBlinkEnemyMetres => kitBlinkEnemyMetres;
        public float FuseCloseMetres => fuseCloseMetres;
        public float FuseMinHealth => fuseMinHealth;
        public float FlameWallRetreatMetres => flameWallRetreatMetres;
        public float FenceAfterHookSeconds => fenceAfterHookSeconds;
        public float FenceHurtHealth => fenceHurtHealth;
        public float HerbertHealZoneMetres => herbertHealZoneMetres;
        public float TotemEarthAheadMetres => totemEarthAheadMetres;
        public float ThirdPartyPickHealth => thirdPartyPickHealth;
        public float ThirdPartyHoldExtraMetres => thirdPartyHoldExtraMetres;
        public float BusyAwayMetres => busyAwayMetres;
        public float RoamerCentreEarlySeconds => roamerCentreEarlySeconds;
        public float KitWalkOutSeconds => kitWalkOutSeconds;

        public KitBot[] KitBots => kitBots;
        public KitDefinition[] LanerKits => lanerKits;
        public KitDefinition[] RoamerKits => roamerKits;
        public int KitPickAmongFirst => kitPickAmongFirst;
        public float KitClaimDelaySeconds => kitClaimDelaySeconds;
        public int RoamerPressureMaxDefenders => roamerPressureMaxDefenders;
        public int LanerPushMaxDefenders => lanerPushMaxDefenders;
        public bool LanersHelpFights => lanersHelpFights;
        public float CoverMaxMetres => coverMaxMetres;
        public float CoverBankSideMetres => coverBankSideMetres;
        public float CoverTurnDegrees => coverTurnDegrees;
        public int CoverMaxTurns => coverMaxTurns;
        public ItemDefinition[] LanerItems => lanerItems;
        public ItemDefinition[] RoamerItems => roamerItems;

        public float HookMinMetres => hookMinMetres;
        public float HookMaxMetres => hookMaxMetres;
        public float HookMinHealth => hookMinHealth;
        public float DomeHealth => domeHealth;
        public float DomeEnemyMetres => domeEnemyMetres;
        public float TrapEnemyMetres => trapEnemyMetres;
        public float LanceMetres => lanceMetres;
        public float LanceSeenSeconds => lanceSeenSeconds;
        public float FlameWallMetres => flameWallMetres;
        public float FireTrailMetres => fireTrailMetres;
        public int FuseEnemies => fuseEnemies;
        public float FuseMetres => fuseMetres;
        public float PortalEnemyMetres => portalEnemyMetres;
        public float PortalTravelMetres => portalTravelMetres;
        public float PortalFirstPadMetres => portalFirstPadMetres;
        public float PortalHopMetres => portalHopMetres;
        public float MotionSightMetres => motionSightMetres;
        public float DroneMinMetres => droneMinMetres;
        public float DroneQuietSeconds => droneQuietSeconds;
        public float PulseMetres => pulseMetres;
        public float SkyBeamMetres => skyBeamMetres;
        public float SkyBeamSteerSeconds => skyBeamSteerSeconds;
        public float ChargeReleaseSeconds => chargeReleaseSeconds;
        public float RocketTurnNearMetres => rocketTurnNearMetres;
        public float RocketTurnLastMetres => rocketTurnLastMetres;
        public float LinkMetres => linkMetres;
        public float MissileMinMetres => missileMinMetres;
        public float MissileMetres => missileMetres;
        public float WeakSideTurnDegrees => weakSideTurnDegrees;
        public float ShootMissileMetres => shootMissileMetres;
        public float LinkSecondSeconds => linkSecondSeconds;
        public float ShieldHealth => shieldHealth;
        public float SecondChanceHealth => secondChanceHealth;
        public float AirTotemMetres => airTotemMetres;
        public float ElementTotemMetres => elementTotemMetres;
        public float TotemCloseMetres => totemCloseMetres;
        public float TotemBurstMetres => totemBurstMetres;

        /// <summary>The line for a kit, or null.</summary>
        public KitBot KitBotFor(int kitId)
        {
            if (kitBots == null) return null;
            foreach (KitBot line in kitBots)
                if (line != null && line.Kit != null && line.Kit.Id == kitId) return line;
            return null;
        }
    }
}
