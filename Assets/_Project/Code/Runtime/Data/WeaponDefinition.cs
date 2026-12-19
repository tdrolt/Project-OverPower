using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// One weapon's complete stat block: one asset per weapon state in the upgrade tree, all driven by this same
    /// list of numbers, no per-weapon code. A weapon needing behaviour that cannot be expressed here means this block
    /// is missing a field, not that the weapon needs a script.
    /// Read-only properties on purpose (see GameplayConfig): a runtime write works in the Editor and does nothing in a
    /// build. Per-player variation (a charged-up damage value) is copied into a per-player runtime struct on spawn.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("The number this weapon is known by across the network. It must be unique within " +
                 "the Weapon Catalogue, and it must never change once a build is out, because " +
                 "clients look weapons up by this number - never by the weapon's position in the " +
                 "catalogue list. A new asset starts at 0, which means you have not set it yet.")]
        [SerializeField] private int id;
        public int Id => id;

        [Tooltip("The weapon's name as players read it in the shop and on the HUD.")]
        [SerializeField] private string displayName = "";
        public string DisplayName => displayName;

        [Tooltip("One line shown when a player hovers this in the loadout screen. Say what it " +
                 "does, not its numbers - numbers are shown next to it automatically.")]
        [SerializeField, TextArea(1, 3)] private string description = "";
        public string Description => description;

        [Tooltip("The weapon this one upgrades from. Leave it empty if this is a starting weapon. " +
                 "These links are the entire upgrade tree - there is no separate tree asset that " +
                 "could drift out of sync with them.")]
        [SerializeField] private WeaponDefinition parent;
        public WeaponDefinition Parent => parent;

        [Tooltip("The image shown for this weapon in the shop and on the HUD.")]
        [SerializeField] private Sprite icon;
        public Sprite Icon => icon;

        [Tooltip("Gold a player spends to upgrade from the parent weapon to this one. Ignored on " +
                 "a starting weapon, since there is nothing to upgrade from.")]
        [SerializeField] private int goldCost;
        public int GoldCost => goldCost;

        [Tooltip("On: the old version's weapon tree offers this weapon. Off for a weapon that only comes with a kit (Lazer Larry's " +
                 "Mark and its through-walls form), so the old shop stays as it was.")]
        [SerializeField] private bool soldInShop = true;
        public bool SoldInShop => soldInShop;

        [Header("Firing")]
        [Tooltip("Damage one projectile deals, before armor soaks any of it and before any " +
                 "vulnerability debuff increases it. A shot that sends out three projectiles " +
                 "deals this three times if all three connect.")]
        [SerializeField] private float damage = 11f;
        public float Damage => damage;

        [Tooltip("Seconds between shots while the trigger is held down. Lower is faster: 0.32 is " +
                 "roughly three shots per second.")]
        [SerializeField] private float fireInterval = 0.32f;
        public float FireInterval => fireInterval;

        [Tooltip("How many projectiles one trigger pull sends out. Heat and the fire interval are " +
                 "charged once per trigger pull, not once per projectile, so raising this makes " +
                 "the weapon strictly stronger unless you also raise Overheat Per Shot.")]
        [SerializeField] private int projectilesPerShot = 1;
        public int ProjectilesPerShot => projectilesPerShot;

        [Tooltip("Off means the projectiles leave the barrel one after another, spaced by " +
                 "Sequential Delay - a burst. On means they all leave at once, fanned out by " +
                 "Spread Degrees - a shotgun. This switch decides which of those two fields " +
                 "actually does anything.")]
        [SerializeField] private bool simultaneous = false;
        public bool Simultaneous => simultaneous;

        [Tooltip("Seconds between the projectiles inside one burst. Only used when Simultaneous " +
                 "is off; ignored completely when it is on.")]
        [SerializeField] private float sequentialDelay = 0.07f;
        public float SequentialDelay => sequentialDelay;

        [Tooltip("How wide the fan of projectiles is, in degrees, for a shotgun-style shot. Only " +
                 "used when Simultaneous is on; ignored when it is off. This is a fixed pattern " +
                 "and is separate from the aim cone below, which is accuracy and changes as the " +
                 "player fires.")]
        [SerializeField] private float spreadDegrees = 0f;
        public float SpreadDegrees => spreadDegrees;

        [Tooltip("Seconds between pulling the trigger and the shot actually firing. For a BEAM " +
                 "weapon (a Hitscan component on the Projectile Prefab) every player also sees a " +
                 "warning line along the beam's exact path during the wait, so the target can step " +
                 "out of it before it lands. A projectile weapon given a wind-up just fires later - " +
                 "there is no fixed path to draw a warning line along until the shot actually " +
                 "leaves the barrel, so it gets no line. 0 = fires instantly. With Aim Follows Windup on, the " +
                 "line turns with the shooter until the beam leaves.")]
        [SerializeField] private float windupSeconds = 0f;
        public float WindupSeconds => windupSeconds;

        [Tooltip("On: during the wind-up the warning line keeps following the holder's aim and body, and the beam leaves from where he " +
                 "stands, exactly where he aims, at the end, so keep the Accuracy numbers below at 0 (they would only widen the crosshair). " +
                 "Off: the shot is locked at the press. Beam weapons only.")]
        [SerializeField] private bool aimFollowsWindup = false;
        public bool AimFollowsWindup => aimFollowsWindup && windupSeconds > 0f;

        [Tooltip("Heard at the gun when the wind-up starts. Only used when Aim Follows Windup is on; then the fire sound plays as the beam leaves.")]
        [SerializeField] private AudioClip windupSfx;
        public AudioClip WindupSfx => windupSfx;

        [Header("Projectile")]
        [Tooltip("The projectile prefab this weapon spawns. The prefab carries the look of the " +
                 "shot and its hit detection; how fast, how fat and how far it flies come from " +
                 "the three fields below. A prefab with a Hitscan component makes this a beam " +
                 "weapon instead: nothing is spawned, the shot lands instantly, and of the three " +
                 "fields below only Max Range still applies.")]
        [SerializeField] private GameObject projectilePrefab;
        public GameObject ProjectilePrefab => projectilePrefab;

        [Tooltip("How fast the projectile travels, in metres per second. At 55 it crosses a " +
                 "30 metre lane in just over half a second, so players barely need to lead a " +
                 "moving target; lower it to make aiming ahead matter.")]
        [SerializeField] private float projectileSpeed = 55f;
        public float ProjectileSpeed => projectileSpeed;

        [Tooltip("How fat the projectile is for hit detection, in metres. Bigger is more " +
                 "forgiving to aim with. 0.1 is a thin bullet that rewards precision.")]
        [SerializeField] private float projectileRadius = 0.1f;
        public float ProjectileRadius => projectileRadius;

        [Tooltip("How far the projectile flies, in metres, before it disappears. Shots simply " +
                 "stop at this distance - damage does not taper off as range increases.")]
        [SerializeField] private float maxRange = 30f;
        public float MaxRange => maxRange;

        [Header("Accuracy")]
        [Tooltip("The tightest the aim cone ever gets, in degrees - the weapon's accuracy when " +
                 "the player has not been firing. 0 would make it pinpoint.")]
        [SerializeField] private float minConeAngle = 1.5f;
        public float MinConeAngle => minConeAngle;

        [Tooltip("The widest the aim cone's BLOOM can ever open, in degrees, no matter how long the " +
                 "trigger is held - the ceiling on how inaccurate sustained fire alone gets. Moving " +
                 "Spread Degrees below adds ON TOP of this while the player is moving (see " +
                 "AimConeState.EffectiveAngle), so the actual spread while moving can exceed this " +
                 "number - this is a ceiling on bloom, not on the weapon's effective spread.")]
        [SerializeField] private float maxConeAngle = 7f;
        public float MaxConeAngle => maxConeAngle;

        [Tooltip("Degrees added to the aim cone by every trigger pull. This is the whole reason " +
                 "holding the trigger costs you accuracy.")]
        [SerializeField] private float bloomPerShot = 0.8f;
        public float BloomPerShot => bloomPerShot;

        [Tooltip("Degrees the aim cone closes back up per second. Keep this BELOW Bloom Per Shot " +
                 "divided by Fire Interval, or sustained fire can never widen the cone at all " +
                 "and accuracy becomes a decorative number. The Console warns you by name if " +
                 "this weapon crosses that line.")]
        [SerializeField] private float recoveryPerSecond = 2.0f;
        public float RecoveryPerSecond => recoveryPerSecond;

        [Tooltip("How much tighter the cone gets the moment the player stops moving. 1.5 means " +
                 "standing still is one and a half times more accurate than strafing, which is " +
                 "what makes planting your feet a real decision rather than a hidden bonus.")]
        [SerializeField] private float standingStillMultiplier = 1.5f;
        public float StandingStillMultiplier => standingStillMultiplier;

        [Tooltip("Degrees added to this weapon's spread the moment the player starts moving, " +
                 "removed the moment they stop. Makes shooting on the move visibly less accurate.")]
        [SerializeField] private float movingSpreadDegrees = 4f;
        public float MovingSpreadDegrees => movingSpreadDegrees;

        [Tooltip("While the player keeps moving, the spread widens by this many degrees per second " +
                 "toward Max Cone Angle. Recovery Per Second still pulls it back, so this only " +
                 "does anything when it is larger than Recovery Per Second.")]
        [SerializeField] private float movingBloomPerSecond = 3f;
        public float MovingBloomPerSecond => movingBloomPerSecond;

        [Header("Overheat")]
        [Tooltip("Heat added per trigger pull - NOT per projectile. A shot that fires five " +
                 "projectiles still adds this amount once. Divide Overheat Max on the Gameplay " +
                 "Config by this to work out how many shots the player gets before being silenced.")]
        [SerializeField] private float overheatPerShot = 7f;
        public float OverheatPerShot => overheatPerShot;

        [Tooltip("Heat given back when a shot connects with a player, so accurate players get to " +
                 "hold the trigger longer. Only BEAM weapons (a Hitscan component on the Projectile " +
                 "Prefab) use this today: once per beam that strikes at least one target, however " +
                 "many it pierces - hitting a wall does not count. Projectile weapons ignore it. " +
                 "0 means no refund at all.")]
        [SerializeField] private float overheatRefundOnHit = 0f;
        public float OverheatRefundOnHit => overheatRefundOnHit;

        [Header("Charge")]
        [Tooltip("Turn this on for weapons that do something extra when the trigger is held down " +
                 "before firing. The five fields below are ignored entirely while this is off.")]
        [SerializeField] private bool canCharge = false;
        public bool CanCharge => canCharge;

        [Tooltip("Seconds of holding the trigger to reach a full charge. The clock only starts once " +
                 "the weapon is off cooldown (see WeaponFiring.ChargeFraction), so this is the price " +
                 "on top of Fire Interval, not inside it.")]
        [SerializeField] private float maxChargeSeconds = 0f;
        public float MaxChargeSeconds => maxChargeSeconds;

        [Tooltip("How many distinct charge levels the hold passes through on its way to full. " +
                 "Steps give the player readable stages to react to instead of a smooth ramp " +
                 "they have to guess the timing of. Keep this equal to Charge Max Projectiles minus " +
                 "Projectiles Per Shot on a weapon that stacks rounds, so every step is exactly one " +
                 "more round. A step is reached by COMPLETING it: at 2 steps, a hold under half fires " +
                 "the base count, half or more fires one extra, and only a full hold fires them all.")]
        [SerializeField] private int chargeSteps = 0;
        public int ChargeSteps => chargeSteps;

        [Tooltip("Damage at a full charge, as a multiple of the Damage field above. 1 means " +
                 "charging adds no damage; 2 means a full charge hits twice as hard.")]
        [SerializeField] private float chargeDamageMultiplier = 1f;
        public float ChargeDamageMultiplier => chargeDamageMultiplier;

        [Tooltip("Range at a full charge, as a multiple of the Max Range field above. 1 means " +
                 "charging does not change how far the shot travels. Only beam weapons (Hitscan) " +
                 "read this today; projectiles always fly exactly Max Range.")]
        [SerializeField] private float chargeRangeMultiplier = 1f;
        public float ChargeRangeMultiplier => chargeRangeMultiplier;

        [Tooltip("How many projectiles a full charge releases, for weapons that stack shots up " +
                 "while the trigger is held. 0 means charging does not add projectiles.")]
        [SerializeField] private int chargeMaxProjectiles = 0;
        public int ChargeMaxProjectiles => chargeMaxProjectiles;

        [Header("Mark")]
        [Tooltip("Seconds a mark lasts. Hitting an enemy marks them; your NEXT hit on them within " +
                 "this many seconds deals Marked Damage Multiplier times the damage and uses the " +
                 "mark up, and the hit after that marks them again. Only you can use your own mark, " +
                 "and marks never stack. Measured between the two hits landing, on the target's own " +
                 "game, so the wind-up doesn't eat into it. 0 = this weapon does not mark. Only beam " +
                 "weapons (a Hitscan component on the Projectile Prefab) read this today.")]
        [SerializeField] private float markWindowSeconds = 0f;
        public float MarkWindowSeconds => markWindowSeconds;

        [Tooltip("Damage of the hit that uses up a mark, as a multiple of Damage: 1.5 is 50% more. " +
                 "Applied before armour, like any hit's damage, and on top of OverPower's bonus. " +
                 "Ignored while Mark Window Seconds is 0.")]
        [SerializeField] private float markedDamageMultiplier = 1f;
        public float MarkedDamageMultiplier => markedDamageMultiplier;

        [Tooltip("Added to the hit that uses up a mark: this share of the target's max health plus max shield (0.08 = 8%), so a target " +
                 "that buys health or shield still takes about the same number of hits. 0 = none. Ignored while Mark Window Seconds is 0.")]
        [SerializeField, Min(0f)] private float markedBonusShareOfMax = 0f;
        public float MarkedBonusShareOfMax => markedBonusShareOfMax;

        [Tooltip("On: the hit that uses up a mark marks the target again, so a steady stream inside the window pays the mark on every hit " +
                 "after the first (Lazer Larry). Off: mark, cash, mark, cash.")]
        [SerializeField] private bool markCashRenews = false;
        public bool MarkCashRenews => markCashRenews;

        [Header("Reveal")]
        [Min(0f), Tooltip("When this weapon hits an enemy your team can't see, that enemy is shown to your team for this long. 0 = never.")]
        [SerializeField] private float revealOnHitSeconds = 0f;
        public float RevealOnHitSeconds => revealOnHitSeconds;

        [Header("Stand still (Lazer Larry)")]
        [Tooltip("The weapon this one fires instead once its holder has stood still for Stand Seconds: Lazer Larry's Mark turns into " +
                 "the same Mark that goes through walls. Empty = standing still changes nothing (every other weapon).")]
        [SerializeField] private WeaponDefinition throughWallsAfterStanding;
        public WeaponDefinition ThroughWallsAfterStanding => throughWallsAfterStanding;

        [Min(0f), Tooltip("Stand time: how long the holder must stand still before the next shot goes through walls. The ring at " +
                 "his feet fills over this time, and everyone sees it. Turning and shooting keep it; any step, push or pull empties it.")]
        [SerializeField] private float standSeconds = 1.5f;
        public float StandSeconds => standSeconds;

        [Min(0.01f), Tooltip("How far the holder may drift from where he started standing, in metres, and still count as standing " +
                 "still. Small: a real step always empties the ring, but the body settling after a stop does not.")]
        [SerializeField] private float standStepTolerance = 0.1f;
        public float StandStepTolerance => standStepTolerance;

        [Tooltip("On: this weapon's warning line and beam are drawn for everyone, enemies in the fog included, so a shot through a " +
                 "wall always warns its target. Off: an enemy's line shows only where your team can see it (every other weapon).")]
        [SerializeField] private bool lineShownThroughFog;
        public bool LineShownThroughFog => lineShownThroughFog;

        [Header("Full Auto (Bruno Bounce)")]
        [Tooltip("The weapon this one fires while its holder's Full Auto runs: a round at a time, as fast as its Fire Interval, with the " +
                 "heat per round of its own Overheat Per Shot. Empty = Full Auto changes nothing (every other weapon).")]
        [SerializeField] private WeaponDefinition fullAutoForm;
        public WeaponDefinition FullAutoForm => fullAutoForm;

        [Header("Spray (Firebob)")]
        [Min(0f), Tooltip("Spray cone: above 0 this weapon is a flamethrower. Every shot sprays fire over a cone this many degrees wide " +
                 "and Max Range long from the holder, hitting every enemy in it for Damage (so Damage / Fire Interval is the damage a " +
                 "second) and the cone is drawn as fire, not as aim lines. Walls and cover stop it. 0 = an ordinary gun.")]
        [SerializeField] private float sprayConeDegrees = 0f;
        public float SprayConeDegrees => sprayConeDegrees;

        [Min(0.01f), Tooltip("Burn stack every: while an enemy stays in the spray they get one of Firebob's burn stacks on first contact, " +
                 "then one more every this many seconds. Only read when Spray Cone is above 0.")]
        [SerializeField] private float sprayStackEverySeconds = 1f;
        public float SprayStackEverySeconds => sprayStackEverySeconds;

        [Header("Charge levels (Charge Charlie)")]
        [Min(0f), Tooltip("Level 1 after: hold the trigger this many seconds (after the gun is ready again) and the shot becomes a level 1 " +
                 "shot. 0 = no levels (every other weapon; a charging weapon then grows smoothly). Max Charge Seconds should equal Level 2 After.")]
        [SerializeField] private float level1Seconds = 0f;
        public float Level1Seconds => level1Seconds;

        [Min(0f), Tooltip("Level 2 after: hold this many seconds for the full shot. A shorter hold fires what it reached.")]
        [SerializeField] private float level2Seconds = 0f;
        public float Level2Seconds => level2Seconds;

        [Min(0f), Tooltip("Damage of a level 1 shot. A tap (released before level 1) deals Damage above.")]
        [SerializeField] private float level1Damage = 0f;
        public float Level1Damage => level1Damage;

        [Min(0f), Tooltip("Damage of a level 2 shot.")]
        [SerializeField] private float level2Damage = 0f;
        public float Level2Damage => level2Damage;

        [Min(0f), Tooltip("How far he hops on releasing a level 1 shot, in metres, the way he is moving. Standing still = no hop; a wall " +
                 "cuts it short. Not a movement ability: Grounded does not stop it (a trap's hold does).")]
        [SerializeField] private float level1HopMetres = 0f;
        public float Level1HopMetres => level1HopMetres;

        [Min(0f), Tooltip("How far he hops on releasing a level 2 shot, in metres.")]
        [SerializeField] private float level2HopMetres = 0f;
        public float Level2HopMetres => level2HopMetres;

        [Min(0.1f), Tooltip("How fast the hop travels, in metres a second: high reads as a snap step, low as a slide.")]
        [SerializeField] private float hopSpeed = 14f;
        public float HopSpeed => hopSpeed;

        [Min(0), Tooltip("From this level on the shot passes through every enemy it hits, damaging each. 0 = never pierces.")]
        [SerializeField] private int piercesFromLevel = 0;
        public int PiercesFromLevel => piercesFromLevel;

        [Tooltip("The tone heard the moment a hold reaches level 1 (only by the one holding the trigger).")]
        [SerializeField] private AudioClip level1Sfx;
        public AudioClip Level1Sfx => level1Sfx;

        [Tooltip("The higher tone heard the moment a hold reaches level 2.")]
        [SerializeField] private AudioClip level2Sfx;
        public AudioClip Level2Sfx => level2Sfx;

        [Tooltip("The short whoosh of the hop, heard by everyone near.")]
        [SerializeField] private AudioClip hopSfx;
        public AudioClip HopSfx => hopSfx;

        /// <summary>True for a charging weapon whose hold steps through levels (Charge Charlie's shot).</summary>
        public bool HasChargeLevels => canCharge && level1Seconds > 0f;

        [Header("Guided rocket (Missile Marcel)")]
        [Min(0f), Tooltip("How much faster, harder and wider the rocket is at the end of its flight (Max Range), as a fraction: 0.5 = +50% speed, " +
                 "damage and blast radius. It grows evenly with the metres flown. 0 = not a guided rocket (every other weapon). A guided rocket " +
                 "fires one click at a time: while it flies, the next click turns it to the cursor; only after that (or once it has gone off) " +
                 "does a click fire the next one.")]
        [SerializeField] private float guidedMaxBonus = 0f;
        public float GuidedMaxBonus => guidedMaxBonus;

        [Tooltip("How much harder (damage only) the rocket hits at the end of its flight, as a fraction, when it should grow differently from " +
                 "its speed and blast: 1.35 = +135%, so a rocket that travelled far hits much harder than one fired point-blank. It grows " +
                 "with the bonus above (a turn's points count the same share). -1 = the same as the bonus above.")]
        [SerializeField] private float guidedMaxDamageBonus = -1f;
        public float GuidedMaxDamageBonus => guidedMaxDamageBonus;

        [Min(0f), Tooltip("The bonus the turn adds at once, as a fraction (0.2 = 20 points), never past the bonus above. After the turn the " +
                 "rocket flies to the cursor (at most a whole Max Range more) and goes off there, still growing as it flies.")]
        [SerializeField] private float guidedRedirectBonus = 0f;
        public float GuidedRedirectBonus => guidedRedirectBonus;

        [Min(0f), Tooltip("How far from him the rocket can still be turned, in metres: further out a click does nothing until it goes off, and a " +
                 "thin circle this wide round him shows the reach while a rocket of his flies. 0 = any distance.")]
        [SerializeField] private float guidedRedirectRange = 0f;
        public float GuidedRedirectRange => guidedRedirectRange;

        [Min(0f), Tooltip("Once the rocket is further from him than the turning reach above, it flies at most this many metres more and then " +
                 "goes off, turned or not: it cannot be sent across the map. 0 = it flies its whole range.")]
        [SerializeField] private float guidedBeyondReachMetres = 0f;
        public float GuidedBeyondReachMetres => guidedBeyondReachMetres;

        [Tooltip("Heard at the rocket the moment it turns toward the cursor, by everyone near.")]
        [SerializeField] private AudioClip redirectSfx;
        public AudioClip RedirectSfx => redirectSfx;

        /// <summary>True for Missile Marcel's guided rocket.</summary>
        public bool IsGuided => guidedMaxBonus > 0f;

        [Header("Element shots (Totem Tommy)")]
        [Min(0f), Tooltip("How close to his element totem he must stand for his shot to change to the totem's element, in metres. 0 = this " +
                 "gun never changes its shot (every weapon but his). Further away he fires this gun's own shot.")]
        [SerializeField] private float elementShotRange = 0f;
        public float ElementShotRange => elementShotRange;

        [Tooltip("The shot he fires near a Fire totem (its own weapon asset, found by its id). Empty = his plain shot there too. An element " +
                 "shot fires at its own pace and heat (its Fire Interval and Overheat Per Shot), not this gun's.")]
        [SerializeField] private WeaponDefinition fireElementShot;

        [Tooltip("The shot he fires near an Earth totem. Empty = his plain shot there too.")]
        [SerializeField] private WeaponDefinition earthElementShot;

        [Tooltip("The shot he fires near an Ice totem. Empty = his plain shot there too.")]
        [SerializeField] private WeaponDefinition iceElementShot;

        /// <summary>The shot this gun fires for an element; the gun itself for None or an element with no shot of its own.</summary>
        public WeaponDefinition ElementShotFor(Overpower.Combat.TotemElement element)
        {
            WeaponDefinition shot = element == Overpower.Combat.TotemElement.Fire ? fireElementShot
                                  : element == Overpower.Combat.TotemElement.Earth ? earthElementShot
                                  : element == Overpower.Combat.TotemElement.Ice ? iceElementShot
                                  : null;
            return shot != null ? shot : this;
        }

        /// <summary>Whose Fire Interval and Overheat Per Shot a pull of <paramref name="fired"/> spends: its own for Bruno's Full Auto form
        /// and Tobias's element shots, this held gun's for anything else (Larry's through-walls Mark keeps his gun's pace).</summary>
        public WeaponDefinition PacedBy(WeaponDefinition fired) =>
            fired != null && (fired == fullAutoForm || fired == fireElementShot || fired == earthElementShot || fired == iceElementShot)
                ? fired
                : this;

        [Header("Empowered shot (Shotgun Silviu)")]
        [Tooltip("Every this many seconds his next shot is empowered: it hits harder and slows the enemy it hits. " +
                 "Tudor named 10 and 15. 0 = this weapon has no empowered shot.")]
        [SerializeField, Min(0f)] private float empowerEverySeconds = 0f;
        public float EmpowerEverySeconds => empowerEverySeconds;

        [Tooltip("The empowered shot's damage as a multiple of a normal shot (1.35 = 35% more), on top of any buff.")]
        [SerializeField, Min(1f)] private float empowerDamageMultiplier = 1.2f;
        public float EmpowerDamageMultiplier => empowerDamageMultiplier;

        [Tooltip("How much slower the enemy an empowered shot hits moves (0.6 = 60% slower). However many pellets land, it is one slow.")]
        [SerializeField, Range(0f, 1f)] private float empowerSlow = 0.6f;
        public float EmpowerSlow => empowerSlow;

        [Tooltip("How long that slow lasts, in seconds.")]
        [SerializeField, Min(0f), UnityEngine.Serialization.FormerlySerializedAs("empowerSilenceSeconds")] private float empowerSlowSeconds = 1.25f;
        public float EmpowerSlowSeconds => empowerSlowSeconds;

        [Tooltip("Played with the empowered shot, on top of the fire sound. Empty = only the fire sound.")]
        [SerializeField] private AudioClip empoweredSfx;
        public AudioClip EmpoweredSfx => empoweredSfx;

        [Header("Feedback")]
        [Tooltip("Effect spawned at the barrel each time the weapon fires. Leave it empty for no " +
                 "muzzle effect.")]
        [SerializeField] private GameObject muzzleVfx;
        public GameObject MuzzleVfx => muzzleVfx;

        [Tooltip("Sound played each time the weapon fires. Leave it empty for a silent weapon.")]
        [SerializeField] private AudioClip fireSfx;
        public AudioClip FireSfx => fireSfx;

        [Tooltip("Effect spawned where a projectile lands. Leave it empty for no impact effect.")]
        [SerializeField] private GameObject impactVfx;
        public GameObject ImpactVfx => impactVfx;

#if UNITY_EDITOR
        /// <summary>
        /// Catches the accuracy misconfiguration that is invisible in play: if the cone closes faster than sustained
        /// fire opens it, it never leaves Min Cone Angle, every other accuracy number stops mattering, and the weapon
        /// feels fine. The Console warning lets the designer catch it without a test.
        /// </summary>
        private void OnValidate()
        {
            if (aimFollowsWindup && projectilePrefab != null && projectilePrefab.GetComponent<Overpower.Weapons.Hitscan>() == null)
                Debug.LogWarning($"{name}: Aim Follows Windup only works for a beam weapon, and its Projectile Prefab has no Hitscan.", this);

            if (fireInterval > 0f && bloomPerShot > 0f)
            {
                float bloomPerSecond = bloomPerShot / fireInterval;
                if (recoveryPerSecond >= bloomPerSecond)
                {
                    Debug.LogWarning(
                        $"Weapon '{name}': accuracy currently does nothing. Holding the trigger adds " +
                        $"{bloomPerSecond:0.##} degrees of spread per second ({bloomPerShot} Bloom Per " +
                        $"Shot every {fireInterval}s), but Recovery Per Second removes {recoveryPerSecond} " +
                        $"- so the cone never leaves Min Cone Angle and sustained fire is as accurate as " +
                        $"a single shot. Fix it by lowering Recovery Per Second below {bloomPerSecond:0.##}, " +
                        $"or by raising Bloom Per Shot above {recoveryPerSecond * fireInterval:0.##}.",
                        this);
                }
            }

            // Same trap for the moving bloom: if it doesn't outpace recovery, moving never widens the cone
            // past the flat moving spread, and Moving Bloom Per Second is a decorative number.
            if (movingBloomPerSecond > 0f && movingBloomPerSecond <= recoveryPerSecond)
            {
                Debug.LogWarning(
                    $"{name}: Moving Bloom Per Second ({movingBloomPerSecond}) is not larger than Recovery Per Second " +
                    $"({recoveryPerSecond}), so moving never widens the cone - the bloom is decorative. Raise Moving " +
                    $"Bloom Per Second above {recoveryPerSecond}, or set it to 0 on purpose.", this);
            }

            // A wind-up as long as or longer than the cooldown lets a second trigger pull land its RPC, and so
            // show ITS OWN warning line, before the first beam has fired; two overlapping lines read as a glitch.
            if (windupSeconds > 0f && windupSeconds >= fireInterval)
            {
                Debug.LogWarning(
                    $"{name}: Windup Seconds ({windupSeconds}) is not less than Fire Interval " +
                    $"({fireInterval}), so a second trigger pull can start a new warning line before " +
                    "this one's beam has fired - the warnings would overlap. Lower Windup Seconds " +
                    $"below {fireInterval}, or raise Fire Interval above {windupSeconds}.", this);
            }

            // The two ways a marking weapon can be misconfigured into doing nothing. Warn, pin no number:
            // WeaponConfigRuleTests pins the SHAPE of these rules, never a tuning value.
            if (markWindowSeconds > 0f && markedDamageMultiplier <= 1f && markedBonusShareOfMax <= 0f)
            {
                Debug.LogWarning(
                    $"{name}: Mark Window Seconds is {markWindowSeconds} but Marked Damage Multiplier " +
                    $"is {markedDamageMultiplier} - the mark pays nothing. Raise Marked Damage " +
                    "Multiplier above 1, or set Mark Window Seconds to 0 on purpose.", this);
            }

            if (markWindowSeconds > 0f && (projectilePrefab == null || projectilePrefab.GetComponent<Overpower.Weapons.Hitscan>() == null))
            {
                Debug.LogWarning(
                    $"{name}: Mark Window Seconds is {markWindowSeconds} but the Projectile Prefab has " +
                    "no Hitscan component - only beams read the mark fields today, so this weapon's " +
                    "mark will never apply.", this);
            }
        }
#endif
    }
}
