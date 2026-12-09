using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// Every match-wide number that is not specific to one weapon or one ability.
    /// Read-only properties on purpose (the rule for every Data asset): a ScriptableObject is one shared instance
    /// per process, so a runtime write edits the asset in the Editor and does nothing in a build - it looks fine
    /// while testing. Per-player variation is copied into a per-player runtime struct on spawn.
    /// Defaults live in the field initializers, so a fresh asset never silently holds zeros.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Gameplay Config")]
    public sealed class GameplayConfig : ScriptableObject
    {
        [Header("Movement")]
        [Tooltip("How fast a player walks with no buffs, slows or dashes applied, in metres per " +
                 "second. One world unit is one metre in this project, so 5 means a player " +
                 "crosses a 5 metre corridor in one second.")]
        [SerializeField] private float baseMoveSpeed = 5f;
        public float BaseMoveSpeed => baseMoveSpeed;

        [Tooltip("How much slower a player walks straight away from where they aim (0.1 = 10% slower). Straight back is " +
                 "the slice set by Back Slice Degrees, centred behind the aim.")]
        [SerializeField, Range(0f, 1f)] private float backpedalSlow = 0.10f;
        public float BackpedalSlow => backpedalSlow;

        [Tooltip("How much slower a player walks on a back diagonal: away from the aim, but outside the straight-back " +
                 "slice and outside the strafe slice (0.05 = 5% slower).")]
        [SerializeField, Range(0f, 1f)] private float backDiagonalSlow = 0.05f;
        public float BackDiagonalSlow => backDiagonalSlow;

        [Tooltip("Added on top of the two slows above while the gun is shooting and the player steps back or back-" +
                 "diagonally (0.1 = 10% more). Strafing and walking forward are never slowed by shooting.")]
        [SerializeField, Range(0f, 1f)] private float shootingAwaySlow = 0.10f;
        public float ShootingAwaySlow => shootingAwaySlow;

        [Tooltip("How wide the straight-back slice is, in degrees, centred directly behind the aim. 45 means only the " +
                 "back key (with the aim straight ahead) counts as straight back; the back diagonals count as diagonals.")]
        [SerializeField, Range(0f, 180f)] private float backSliceDegrees = 45f;
        public float BackSliceDegrees => backSliceDegrees;

        [Tooltip("How wide each strafe slice is, in degrees, centred on straight left and straight right of the aim. " +
                 "Steps inside it are never slowed.")]
        [SerializeField, Range(0f, 180f)] private float strafeSliceDegrees = 45f;
        public float StrafeSliceDegrees => strafeSliceDegrees;

        [Tooltip("After each shot the gun counts as shooting for one shot's gap plus this many seconds, so holding fire " +
                 "keeps the shooting slow on between shots instead of flickering.")]
        [SerializeField, Min(0f)] private float shootingSlowGraceSeconds = 0.1f;
        public float ShootingSlowGraceSeconds => shootingSlowGraceSeconds;

        [Header("Health")]
        [Tooltip("The health pool every player spawns with. Armor is a separate pool stacked on " +
                 "top of this one and is tuned in the Armor Config asset, so raising this does " +
                 "not change how much damage armor soaks.")]
        [SerializeField] private float maxHealth = 100f;
        public float MaxHealth => maxHealth;

        [Header("Respawn")]
        [Tooltip("How long you wait before respawning from your first death of the match.")]
        [SerializeField] private float respawnBaseSeconds = 5f;
        public float RespawnBaseSeconds => respawnBaseSeconds;

        [Tooltip("Added to the respawn wait for every death after the first. Your second death " +
                 "waits Base plus this, your third waits Base plus twice this, and so on - so " +
                 "dying repeatedly costs a player more and more time.")]
        [SerializeField] private float respawnPerDeathSeconds = 1f;
        public float RespawnPerDeathSeconds => respawnPerDeathSeconds;

        [Tooltip("The longest a respawn can ever take, however many times a player has died. " +
                 "Without this ceiling a late-game death would sideline someone for minutes.")]
        [SerializeField] private float respawnMaxSeconds = 10f;
        public float RespawnMaxSeconds => respawnMaxSeconds;

        [Tooltip("How long a player who comes back after a dropped connection waits before they respawn. The same for " +
                 "everyone, whatever their number of deaths. Their death count is kept, so the next death still counts " +
                 "on from where it was.")]
        [SerializeField, Min(0f)] private float rejoinRespawnSeconds = 5f;
        public float RejoinRespawnSeconds => rejoinRespawnSeconds;

        [Tooltip("How close another living player has to stand to a spawn slot for that slot to count as taken, in metres. A player " +
                 "who appears (at the start, after a death, at a new round or joining late) takes their own slot if nobody stands " +
                 "there, else the first free slot of their team's spawn, so two bodies never appear inside each other. A player is " +
                 "1.4 m wide. 0 = slots are never checked and everyone takes their own.")]
        [SerializeField, Min(0f)] private float spawnSlotClearRadius = 1.5f;
        public float SpawnSlotClearRadius => spawnSlotClearRadius;

        [Tooltip("Fall below this Y height and you are returned to spawn, counted as a death. " +
                 "Set it a few metres under the lowest floor a player can legitimately stand " +
                 "on, so falling off the map ends quickly instead of falling forever.")]
        [SerializeField] private float killHeight = -10f;
        public float KillHeight => killHeight;

        [Header("Match start (2.7b)")]
        [Tooltip("Seconds between the match being started - by the third team's first player arriving, or by the " +
                 "host's Start button - and it going live. 'Match starts in N' shows on every screen meanwhile, and " +
                 "nothing counts yet. Going live is a fresh start: zones, gold, loadouts and respawn timers reset. " +
                 "0 = no countdown.")]
        [SerializeField, Min(0f)] private float matchStartCountdownSeconds = 5f;
        public float MatchStartCountdownSeconds => matchStartCountdownSeconds;

        [Header("Kits")]
        [Tooltip("THE SWITCH BETWEEN THE TWO GAMES. Leave this empty for the old game: free-buy shop for guns and abilities, the countdown " +
                 "above, no kits, no items. Set it (Design/Kits/KitCatalogue) for the kit version: players pick a kit in the warm-up, the " +
                 "host's start runs the kit catalogue's Pick seconds instead of the countdown above, and the shop sells items and shield " +
                 "upgrades instead of guns and abilities.")]
        [SerializeField] private KitCatalogue kits;
        public KitCatalogue Kits => kits;

        [Tooltip("The kit version's items and the OverPower key (X): set = the shop sells items next to the armour and X opens the window " +
                 "they work in. Only used with Kits set. Empty = no items and no X key.")]
        [SerializeField] private ItemCatalogue items;
        /// <summary>Null outside the kit version, so every item path stays off in the old game.</summary>
        public ItemCatalogue Items => kits != null ? items : null;

        [Header("Combat state")]
        [Tooltip("Seconds you must go without dealing or taking any damage before you count as " +
                 "out of combat. Three separate systems read this one timer: armor begins " +
                 "regenerating, the low-health passive switches on, and the shop gate uses its " +
                 "own shorter value below. That is why the game needs no event bus for an " +
                 "\"out of combat\" signal - all three readers already sit on the player.")]
        [SerializeField] private float outOfCombatSeconds = 6f;
        public float OutOfCombatSeconds => outOfCombatSeconds;

        [Tooltip("Seconds out of combat before the shop will let you buy anything. Deliberately " +
                 "shorter than the armor timer above so shopping between fights feels prompt, " +
                 "while still making it impossible to buy your way out of a fight you are losing.")]
        [SerializeField] private float shopOutOfCombatSeconds = 5f;
        public float ShopOutOfCombatSeconds => shopOutOfCombatSeconds;

        [Header("Overheat")]
        [Tooltip("The heat level at which a player is silenced and cannot fire until heat falls " +
                 "again. Divide this by a weapon's Overheat Per Shot to see how many shots that " +
                 "weapon gets before it locks up.")]
        [SerializeField] private float overheatMax = 130f;
        public float OverheatMax => overheatMax;

        [Tooltip("Seconds after the last shot before heat starts falling at all. Firing again " +
                 "restarts this wait, so tapping the trigger never cools you down.")]
        [SerializeField] private float overheatDecayDelay = 1.5f;
        public float OverheatDecayDelay => overheatDecayDelay;

        [Tooltip("How many heat points drain away each second once the decay delay has passed, while the " +
                 "player is NOT locked out. Higher lets a player who stops short of the limit cool off sooner. " +
                 "At 37.5, half of a 130 bar is gone in under 2 seconds.")]
        [SerializeField] private float overheatDecayPerSecond = 37.5f;
        public float OverheatDecayPerSecond => overheatDecayPerSecond;

        [Tooltip("How many heat points drain away each second during a lockout (after the decay delay). " +
                 "This sets how long a full lockout lasts: delay + limit / this, so 0.5 + 130 / 25 = 5.7 seconds, " +
                 "and a Vent on time about 3.85. Kept apart from the drain above so cooling off early can be " +
                 "quick while overheating stays a real punishment.")]
        [SerializeField] private float overheatLockoutDecayPerSecond = 25f;
        public float OverheatLockoutDecayPerSecond => overheatLockoutDecayPerSecond;

        [Tooltip("The heat level at which the HUD starts warning the player. Keep it below " +
                 "Overheat Max so the warning arrives in time to act on, rather than landing " +
                 "at the same moment as the silence.")]
        [SerializeField] private float overheatWarningThreshold = 80f;
        public float OverheatWarningThreshold => overheatWarningThreshold;

        [Tooltip("Seconds into a silence before the Vent window opens - the extra beat you sit " +
                 "locked out before you get a chance to shorten it. 2 means the first two seconds " +
                 "of every silence are unskippable no matter how fast you react. Keep this at " +
                 "least as long as Overheat Decay Delay (1.5) - a hit only cuts the REMAINING " +
                 "lockout exactly in half once decay has actually started, which is guaranteed by " +
                 "the time the window can open when Vent Delay >= Overheat Decay Delay. Shorter " +
                 "still works, it just saves less: a hit landing before decay starts halves a " +
                 "clock that has not moved yet.")]
        [SerializeField, Min(0f)] private float ventDelay = 2f;
        public float VentDelay => ventDelay;

        [Tooltip("How long the Vent window stays open, in seconds, once it opens. Press R while " +
                 "it's open and the rest of your silence is cut in half; miss it and you serve the " +
                 "full lockout. 0 turns Vent off entirely - the window never opens, so R never hits.")]
        [SerializeField, Min(0f)] private float ventWindow = 0.8f;
        public float VentWindow => ventWindow;

        [Tooltip("Off by default: every silence's Vent window opens at exactly Vent Delay. On, each " +
                 "silence instead opens its window at a random moment between Vent Random Delay Min " +
                 "and Vent Random Delay Max, picked fresh every time you overheat - Vent stays a " +
                 "reaction check but you can no longer memorise the exact beat to press R on.")]
        [SerializeField] private bool ventRandomTiming = false;
        public bool VentRandomTiming => ventRandomTiming;

        [Tooltip("Random timing only: the earliest the window can open. Below Overheat Decay Delay " +
                 "(1.5) a hit saves less than half the remaining lockout, the same caveat Vent Delay's " +
                 "own tooltip gives - decay hasn't actually started yet, so halving heat halves a clock " +
                 "that has barely moved. If this ends up larger than Vent Random Delay Max, the smaller " +
                 "of the two is always used as the minimum.")]
        [SerializeField, Min(0f)] private float ventRandomDelayMin = 1.5f;
        public float VentRandomDelayMin => ventRandomDelayMin;

        [Tooltip("Random timing only: the latest the window can open. Swapped below Vent Random Delay " +
                 "Min? The smaller value is always used as the minimum, so the range stays sane either way.")]
        [SerializeField, Min(0f)] private float ventRandomDelayMax = 3f;
        public float VentRandomDelayMax => ventRandomDelayMax;

        [Header("Status caps")]
        [Tooltip("The most a player can ever be slowed, counting every slow effect stacked " +
                 "together. 0.6 means 60 percent slower at worst, so no combination of slows " +
                 "can ever leave a player standing still and unable to escape.")]
        [SerializeField] private float slowCap = 0.60f;
        public float SlowCap => slowCap;

        [Tooltip("The most extra damage a player can ever take from vulnerability debuffs " +
                 "stacked together. 0.6 means 60 percent extra at worst, so piling on debuffs " +
                 "has a floor on how fast it can delete someone.")]
        [SerializeField] private float vulnerabilityCap = 0.60f;
        public float VulnerabilityCap => vulnerabilityCap;

        [Header("Firebob's burn (kit version)")]
        [Tooltip("Burn per stack: damage a second each of Firebob's burn stacks deals. Every one of his abilities adds one stack, so a " +
                 "player at the most stacks burns this many times over. It keeps burning after he dies and counts as his damage.")]
        [SerializeField, Min(0f)] private float burnPerStackDamagePerSecond = 3f;
        public float BurnPerStackDamagePerSecond => burnPerStackDamagePerSecond;

        [Tooltip("How long Firebob's burn lasts, in seconds. Any new stack starts this time again for all of them, so a player he keeps " +
                 "hitting never stops burning.")]
        [SerializeField, Min(0f)] private float burnStackSeconds = 3f;
        public float BurnStackSeconds => burnStackSeconds;

        [Tooltip("The most of Firebob's burn stacks one player can carry at once. A stack past this only restarts the burn.")]
        [SerializeField, Min(1)] private int burnStackCap = 3;
        public int BurnStackCap => burnStackCap;

        [Header("Abilities")]
        [Tooltip("Forgives a cast pressed up to this many seconds before its charge or cooldown " +
                 "actually returns, so a button mashed a frame early still fires instead of being " +
                 "silently dropped. Kept short on purpose - long enough to swallow one frame of " +
                 "timing jitter, too short to let a player queue up a surprise cast for the exact " +
                 "instant a silence ends. Applies to all three ability keys (right mouse, Space, " +
                 "Left Shift), not to the weapon.")]
        [SerializeField] private float abilityPressBufferSeconds = 0.12f;
        public float AbilityPressBufferSeconds => abilityPressBufferSeconds;

        [Header("Shop")]
        [Tooltip("On = everything is free all match, anywhere - test mode. Off = the warm-up before the match " +
                 "goes live is still a free sandbox (2.7b), and the real economy - prices, territory and " +
                 "out-of-combat rules, ultimate bought - starts the moment the match goes live.")]
        [SerializeField] private bool freeLoadout = false;
        public bool FreeLoadout => freeLoadout;

        [Tooltip("Fraction of what you paid that a weapon or armor reset refunds. 0.5 = half " +
                 "back, so re-speccing is possible without making it free to chop and change.")]
        [SerializeField, Range(0f, 1f)] private float sellRefundRate = 0.5f;
        public float SellRefundRate => sellRefundRate;

        [Header("OverPower")]
        [Tooltip("Turn off to disable the OverPower comeback buff entirely for a playtest. Nothing " +
                 "arms, triggers or shows on the HUD.")]
        [SerializeField] private bool enableOverPower = true;
        public bool EnableOverPower => enableOverPower;

        [Tooltip("Seconds between two different enemy teams' hits for them to count as the same " +
                 "'attacked by both enemy teams' moment that arms the comeback buff. Too short and " +
                 "a real 3v1 gang-up would not register as simultaneous; too long and any two " +
                 "unrelated pokes minutes apart would arm it.")]
        [SerializeField, Min(0f)] private float overPowerWindowSeconds = 3f;
        public float OverPowerWindowSeconds => overPowerWindowSeconds;

        [Tooltip("How close, in metres, to the edge of a zone your team owns counts as 'near a " +
                 "territory you control' - both for a hit to arm the buff and for how far you may " +
                 "wander before an active or armed buff ends. 0 is inside the zone itself " +
                 "(BuildingManager.DistanceToOwnedZoneEdge already reports 0 there).")]
        [SerializeField, Min(0f)] private float overPowerRadius = 15f;
        public float OverPowerRadius => overPowerRadius;

        [Tooltip("The buff triggers the instant your health drops below this, while armed. The GDD's " +
                 "own number (p.20) - not a rate or a rescale, so it is not shared with any other " +
                 "health threshold in this asset.")]
        [SerializeField, Range(0f, 100f)] private float overPowerHealthThreshold = 35f;
        public float OverPowerHealthThreshold => overPowerHealthThreshold;

        [Tooltip("Fraction added to damage, fire rate and range while the buff is active - 0.10 = " +
                 "+10% on each, the GDD's own '3 of the highest parameters' number (p.20; damage, " +
                 "fire rate and range are Claude's own reading of 'highest parameters' for a " +
                 "prototype with no per-weapon stat ranking - see assumptions-for-tudor.md).")]
        [SerializeField, Range(0f, 1f)] private float overPowerStatBonus = 0.10f;
        public float OverPowerStatBonus => overPowerStatBonus;

        [Header("Scoreboard")]
        [Tooltip("How many times a second, at most, your own client publishes your scoreboard numbers " +
                 "(kills, deaths, assists, damage, zones) for everyone else's Tab board. Damage adds up fast, so " +
                 "it is sent in batches at this rate; a kill, a death or a zone capture is sent at once. " +
                 "0 = send every change. Lower = less network traffic, but other players' damage number " +
                 "lags a little more behind.")]
        [SerializeField, Min(0f)] private float scoreboardPublishesPerSecond = 4f;
        public float ScoreboardPublishesPerSecond => scoreboardPublishesPerSecond;

        [Header("Connection")]
        [Tooltip("How long, in seconds, a player whose connection dropped keeps their place in the match. Inside this " +
                 "time they can press Rejoin (or, after closing the game, \"Rejoin your match\" on the name screen) and come " +
                 "back as the same player: same team, gold and loadout. After it their place is given up. 0 = a dropped " +
                 "player is removed at once and cannot come back. Read when a room is created, so every player in a " +
                 "room must run the same build.")]
        [SerializeField, Min(0f)] private float rejoinWindowSeconds = 120f;
        public float RejoinWindowSeconds => rejoinWindowSeconds;

        [Tooltip("How long, in seconds, a player whose connection dropped is still counted as alive for their team. A quick " +
                 "reconnect inside this time changes nothing; after it the team counts them as dead (so a team with no base whose " +
                 "last living member is gone is knocked out). 0 = counted as dead the moment the drop is noticed.")]
        [SerializeField, Min(0f)] private float droppedGraceSeconds = 10f;
        public float DroppedGraceSeconds => droppedGraceSeconds;

        [Header("Mech animation")]
        [Tooltip("The shortest time, in seconds, a mech holds its shoot pose after a shot leaves the gun; a slower shoot motion holds it " +
                 "until the motion is done. Other players see a mech's pose about 20 times a second, so below about 0.15 a quick tap " +
                 "may never show on their screens. Only real shots show the pose: holding the trigger while the gun cannot fire yet " +
                 "shows nothing.")]
        [SerializeField, Min(0f)] private float shootPoseMinimumSeconds = 0.2f;
        public float ShootPoseMinimumSeconds => shootPoseMinimumSeconds;

        [Tooltip("How many times faster than normal a mech's shoot motion may play on a fast gun. Every shot restarts the motion, and a " +
                 "gun that fires faster than the motion lasts speeds it up so one motion fits between two shots. Above this cap the next " +
                 "shot cuts the motion short instead. 1 means the motion is never sped up.")]
        [SerializeField, Min(1f)] private float shootMotionMaxSpeed = 5f;
        public float ShootMotionMaxSpeed => shootMotionMaxSpeed;

        [Tooltip("How long, in seconds, a mech blends into its shoot motion when a shot leaves: from standing or running, and from the end " +
                 "of the previous shot's motion back to its start. 0 snaps straight to the first frame.")]
        [SerializeField, Min(0f)] private float shootMotionBlendSeconds = 0.05f;
        public float ShootMotionBlendSeconds => shootMotionBlendSeconds;

        [Tooltip("Where in the shoot motion a held spray (Firebob's flamethrower) stops it, as a share of the motion: the gun kicks back " +
                 "once and stays drawn back for as long as the spray runs, instead of rocking with every pulse. 0.4 is where the gun is " +
                 "furthest back; lower holds it before the kick, higher after it has started forward again.")]
        [SerializeField, Range(0f, 1f)] private float sprayRecoilHoldAt = 0.4f;
        public float SprayRecoilHoldAt => sprayRecoilHoldAt;

        [Header("Debug")]
        [Tooltip("Turns the whole practice range and all of its dummy targets on or off in one " +
                 "click. Handy while tuning weapons. Only the Editor and development builds have it; a " +
                 "player's build never spawns the dummies, whatever this says.")]
        [SerializeField] private bool testRangeEnabled = true;
        public bool TestRangeEnabled => testRangeEnabled;
    }
}
