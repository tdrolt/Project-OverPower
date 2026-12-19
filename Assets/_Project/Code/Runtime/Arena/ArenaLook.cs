using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Overpower.Arena
{
    /// <summary>The world-look numbers and the look of every ability, in one asset (UiTheme.arenaLook points here). The table is
    /// read by id, never by position; effects take their colour from it through LookColours as they are built.</summary>
    [CreateAssetMenu(menuName = "OverPower/Arena Look", fileName = "ArenaLook")]
    public sealed class ArenaLook : ScriptableObject
    {
        [Header("Look table")]
        [Tooltip("The look of every ability: its shape and what its colour means. One row per ability Id from 14 Dash to 28 Scope; the three debug pings have none. No two rows may share both shape and colour family, so no two abilities look alike.")]
        [SerializeField] private List<AbilityLook> abilityLooks = new List<AbilityLook>();
        [Tooltip("The look of the respawn bubble. It is not an ability, so its Ability Id is unused; it must differ from the Shield in both shape and colour family so a fresh respawn never reads as a cast Shield.")]
        [SerializeField] private AbilityLook respawnBubbleLook = new AbilityLook(-1, LookShape.HologramSphere, LookFamily.Team);

        [Header("Respawn bubble (hologram)")]
        [Tooltip("How much brighter the bubble's rim is than the middle of its glass: 0 is an even tint, 1 is a glowing edge with an almost empty middle.")]
        [Range(0f, 1f)] public float hologramRim = 0.8f;
        [Tooltip("How many thin horizontal scan-lines fit in each metre of the bubble's height.")]
        public float hologramScanDensity = 4f;
        [Tooltip("How fast the scan-lines drift upward over the bubble, in metres per second.")]
        public float hologramScanSpeed = 0.6f;
        [Tooltip("How strongly the bubble flickers: 0 is perfectly steady, 1 is flickering hard.")]
        [Range(0f, 1f)] public float hologramFlicker = 0.08f;
        [Tooltip("How bright the whole bubble is. It adds light to what is behind it, so keep it modest over a floor already painted in the same team colour.")]
        public float hologramIntensity = 1f;

        [Header("Shield shell")]
        [Tooltip("How wide the dark seams between the Shield's hexagon plates are, as a fraction of one plate: 0 and the plates touch, higher shows more of the player through the gaps.")]
        [Range(0f, 0.4f)] public float shieldSeamFraction = 0.08f;
        [Tooltip("How long the Shield's plates take to snap up from the ring on the floor when the Shield triggers, in seconds.")]
        public float shieldRiseSeconds = 0.15f;
        [Tooltip("How much the lowest plates lead the highest ones as the Shield rises, as a fraction of the rise time: 0 moves every plate together, higher sends the bottom plates up first.")]
        [Range(0f, 1f)] public float shieldRiseStagger = 0.35f;
        [Tooltip("How much the Shield's gold plates glow on their own, as a multiple of the gold: 0 is plain lit metal, about 0.5 keeps them readable in the dark without a bloom halo that hides the player.")]
        [Min(0f)] public float shieldPlateGlow = 0.4f;
        [Tooltip("The colour seen through the seams between the Shield's plates, wherever the player is not behind them. Keep it near black so the seams read dark over any floor or team colour.")]
        public Color shieldSeamShade = new Color(0.035f, 0.03f, 0.025f, 1f);
        [Tooltip("How big the Shield's gold shell is drawn, as a multiple of the Shield Diameter on the Shield ability: about 1.18 draws it 2.6 m across, so the whole mech fits inside. Only the look: the respawn bubble keeps its size from the Shield Diameter, and the plates still rise from the armed ring on the floor.")]
        [Min(0.1f)] public float shieldShellScale = 1.18f;
        [Tooltip("How thick the thin ring in the caster's team colour is that lies on the floor round the base of the Shield's gold shell, in metres. It says whose Shield it is; keep it thin so the gold still says Shield.")]
        [Min(0f)] public float shieldTeamRingWidth = 0.06f;
        [Tooltip("How high above the caster's feet the team-colour ring round the Shield's base lies, in metres. Just above the floor, where the gold shell meets the ground.")]
        [Min(0f)] public float shieldTeamRingHeight = 0.04f;
        [Tooltip("How solid the team-colour ring round the Shield's base is, from 0 (hidden) to 1 (solid).")]
        [Range(0f, 1f)] public float shieldTeamRingAlpha = 0.9f;
        [Tooltip("How brightly the team-colour ring round the Shield's base glows: 1 is the plain team colour, more makes it bloom. Keep it above the owned floor's Owned Edge Glow, or on its own team's floor the ring reads as one more floor line.")]
        [Min(0f)] public float shieldTeamRingGlow = 2f;

        [Header("Materials")]
        [Tooltip("The see-through glowing glass of the respawn bubble (the Overpower/Hologram shader). Every bubble wears its own copy in its owner's team colour, so this file is never changed while playing.")]
        public Material hologram;
        [Tooltip("The metal of the Shield's hexagon plates: solid and lit, so the player inside is only seen through the seams. Its gold and the seams' shade are put on each Shield when it triggers, so this file is never changed while playing.")]
        public Material shieldPlates;
        [Tooltip("The dark lit metal of Charge Charlie's guided missile (its body), the same file as the placed mines and traps. Its colour is put on each missile as it is built, so this file is never changed while playing.")]
        public Material missileHull;
        [Tooltip("The plain bright material of the missile's nose, band and fins. It wears the colour of Charlie's team, so this file is never changed while playing.")]
        public Material missileTeamParts;
        [Tooltip("The material that adds light, put on the Flamethrower's embers each time it sprays and on the embers of the Rocket's burning ground as it lights. The stun burst's bright spikes use the same file through their own prefab, so change the file itself to change both. Adding light turns any colour paler over the grey floor, so effects whose colour must read stay on Fx Alpha. It draws whatever colour the effect gives it, so this file is never changed while playing.")]
        public Material fxAdditive;
        [Tooltip("The see-through material for effects whose colour must read over any floor, put on the Sonic Pulse arch, the arcs on a stunned player, the Flamethrower's flames, the flames of the Rocket's burning ground, the Dash streak and chevrons, the Blink shards and ring and the Sprint speed-lines as they are built. The stun bolt's crackle and its burst use the same file through their own prefabs, so change the file itself to change them all. It draws whatever colour the effect gives it, so this file is never changed while playing.")]
        public Material fxAlpha;

        [Header("Stun Gun")]
        [Tooltip("How bright the sparks of an ability's own shot are (the crackle behind the Stun Gun bolt and the burst where it lands), as a multiple of its look colour. 1 is exactly the STUNNED label's blue; above 1 the blue lifts toward the paler blue of the health bar and the cyan team.")]
        [Min(0f)] public float abilitySparkGlow = 1f;
        [Tooltip("How brightly the Stun Gun bolt's core glows in its own electric blue: above 1 it glows past the arena's stripes and blooms. The blue stays blue however high this goes, because only its blue part grows. About 6 wraps the bolt in a soft blue halo, so it reads about as big as the old ball at play zoom.")]
        [Min(0f)] public float stunBoltGlow = 6f;
        [Tooltip("How long the thin line in the caster's team colour lingers behind a Stun Gun bolt, in seconds: the tail is this long times the bolt's speed. It says whose bolt it is; 0 draws none.")]
        [Min(0f)] public float stunTrailSeconds = 0.12f;
        [Tooltip("How thick the team-colour line behind a Stun Gun bolt is where it leaves the bolt, in metres; it thins out behind. Keep it thinner than the bolt so the electric blue still says Stun Gun.")]
        [Min(0f)] public float stunTrailWidth = 0.08f;
        [Tooltip("How many electric arcs crackle around a stunned player.")]
        [Range(1, 6)] public int stunArcCount = 4;
        [Tooltip("How many times a second the arcs on a stunned player jump to a new shape. The shape comes from the server clock and the player, so everyone sees the same arcs.")]
        [Min(1f)] public float stunArcRate = 15f;
        [Tooltip("How far the arcs on a stunned player sit from the middle of their body, in metres. A little wider than the body, so the arcs wrap around the mech instead of hiding inside it.")]
        [Min(0.1f)] public float stunArcRadius = 0.85f;
        [Tooltip("How far up and down from the middle of a stunned player's body the arcs reach, in metres.")]
        [Min(0f)] public float stunArcHeight = 0.75f;
        [Tooltip("How jagged the arcs on a stunned player are: 0 draws smooth curves, about 0.25 draws sharp zig-zags like lightning.")]
        [Range(0f, 0.6f)] public float stunArcJitter = 0.25f;
        [Tooltip("How thick each arc on a stunned player is, in metres.")]
        [Min(0.005f)] public float stunArcWidth = 0.1f;
        [Tooltip("How far round a stunned player's body each arc runs, in degrees: each arc picks a length between the first number (shortest) and the second (longest). Shorter arcs read as separate sparks; long ones join into a ring round the feet when seen from above.")]
        public Vector2 stunArcSweepDegrees = new Vector2(50f, 100f);
        [Tooltip("How brightly the arcs on a stunned player glow: 1 is exactly the STUNNED label's blue; above 1 the arcs lift toward the paler blue of the player's own health bar and stop matching the label.")]
        [Min(0f)] public float stunArcGlow = 1f;
        [Tooltip("How thick the bright line down the middle of each arc on a stunned player is, as a share of the arc's thickness: 0 draws no bright line, 0.4 leaves a darker blue edge either side of it.")]
        [Range(0f, 1f)] public float stunArcCoreWidth = 0.4f;
        [Tooltip("How brightly the line down the middle of each arc glows in the stun's own electric blue: above 1 it blooms. The blue stays blue however high this goes, because only its blue part grows.")]
        [Min(0f)] public float stunArcCoreGlow = 3f;

        [Header("Grounded")]
        [Tooltip("How many short electric sparks crackle on the floor round a Grounded player's feet (Shotgun Silviu's Fence). They say: this player cannot use a movement ability right now.")]
        [Range(1, 6)] public int groundedSparkCount = 4;
        [Tooltip("How far from the middle of a Grounded player's feet the sparks sit, in metres: a little wider than the body, so they show round it from above.")]
        [Min(0.1f)] public float groundedSparkRadius = 0.75f;
        [Tooltip("How high the sparks round a Grounded player's feet jump, in metres. Low keeps them on the floor, apart from the stun's arcs round the body.")]
        [Min(0f)] public float groundedSparkHeight = 0.12f;
        [Tooltip("How thick each spark round a Grounded player's feet is, in metres.")]
        [Min(0.005f)] public float groundedSparkWidth = 0.09f;
        [Tooltip("How many times a second the sparks round a Grounded player's feet jump to a new shape (from the server clock, so everyone sees the same).")]
        [Min(1f)] public float groundedSparkRate = 12f;
        [Tooltip("How brightly the sparks round a Grounded player's feet glow in their electric blue: above 1 they bloom.")]
        [Min(0f)] public float groundedSparkGlow = 3f;
        [Tooltip("The short electric clamp heard at a player's feet the moment they become Grounded (not on each restart).")]
        public AudioClip groundedSound;
        [Tooltip("How long the flash of electric spikes lasts where a Stun Gun bolt strikes a player, in seconds.")]
        [Min(0.01f)] public float stunFlashSeconds = 0.18f;
        [Tooltip("How many electric spikes burst out of the point where a Stun Gun bolt strikes a player.")]
        [Range(3, 16)] public int stunFlashRayCount = 8;
        [Tooltip("How far the flash's spikes shoot out from the point where a Stun Gun bolt strikes a player, in metres.")]
        [Min(0.05f)] public float stunFlashReach = 0.9f;
        [Tooltip("How thick each spike of the flash is at its base, in metres; it narrows to a point at its tip.")]
        [Min(0.01f)] public float stunFlashRayWidth = 0.18f;
        [Tooltip("How brightly the flash's spikes glow in the stun's own electric blue: above 1 they bloom. The blue stays blue however high this goes.")]
        [Min(0f)] public float stunFlashGlow = 4f;
        [Tooltip("How strongly the flash lights the floor and walls around the point where a Stun Gun bolt strikes a player, in electric blue. 0 lights nothing.")]
        [Min(0f)] public float stunFlashLightIntensity = 3f;
        [Tooltip("How far the flash's light reaches from the point where a Stun Gun bolt strikes a player, in metres.")]
        [Min(0.1f)] public float stunFlashLightRange = 4f;
        [Tooltip("How long the electric shock ring on the floor under a struck player takes to spread out and fade, in seconds.")]
        [Min(0.01f)] public float stunRingSeconds = 0.45f;
        [Tooltip("How wide the shock ring is when it appears, in metres from its middle. About the size of the bolt itself, so the ring starts where the bolt struck.")]
        [Min(0f)] public float stunRingStartRadius = 0.45f;
        [Tooltip("How wide the shock ring has spread when it has faded out, in metres from its middle.")]
        [Min(0.05f)] public float stunRingRadius = 1.8f;
        [Tooltip("How thick the shock ring's band is, in metres.")]
        [Min(0.01f)] public float stunRingWidth = 0.14f;
        [Tooltip("How jagged the shock ring is, like the arcs: 0 draws a smooth circle, about 0.12 draws a crackling one.")]
        [Range(0f, 0.5f)] public float stunRingJitter = 0.12f;
        [Tooltip("How brightly the shock ring glows in the stun's own electric blue: above 1 it blooms. The blue stays blue however high this goes.")]
        [Min(0f)] public float stunRingGlow = 2.5f;
        [Tooltip("On: a player's own camera gives a short shake when they are stunned, on their screen only. Off: no shake.")]
        public bool stunShakeOn = true;
        [Tooltip("How far a stunned player's own camera jolts at the start of the shake, in metres; it settles to still by the end. Keep it small: about 0.1 is a jolt, above 0.3 is hard to watch.")]
        [Min(0f)] public float stunShakeStrength = 0.12f;
        [Tooltip("How long a stunned player's own camera shakes, in seconds. The stun itself lasts longer; this is only the jolt at its start.")]
        [Min(0.01f)] public float stunShakeSeconds = 0.25f;
        [Tooltip("How many times a second the shaking camera jumps to a new spot. Higher feels like a buzz, lower like a wobble.")]
        [Min(1f)] public float stunShakeFrequency = 25f;

        [Header("Sonic Pulse")]
        [Tooltip("How many arches the Sonic Pulse sends out: the arch itself plus fainter after-images trailing behind it.")]
        [FormerlySerializedAs("pulseBandCount")]
        [Range(1, 3)] public int pulseArchCount = 2;
        [Tooltip("How long the Sonic Pulse's arch takes to travel from the caster to the end of the pulse's reach, in seconds.")]
        [Min(0.01f)] public float pulseSweepSeconds = 0.2f;
        [Tooltip("How long the Sonic Pulse's arch takes to vanish once it reaches the end of the pulse's reach, in seconds.")]
        [Min(0f)] public float pulseFadeSeconds = 0.2f;
        [Tooltip("How far each after-image trails the arch ahead of it, as a share of the pulse's reach: 0 stacks them on the arch.")]
        [FormerlySerializedAs("pulseBandSpacing")]
        [Range(0f, 0.5f)] public float pulseArchSpacing = 0.18f;
        [Tooltip("How thick the Sonic Pulse's arch is, in metres.")]
        [FormerlySerializedAs("pulseBandWidth")]
        [Min(0.01f)] public float pulseArchWidth = 0.3f;
        [Tooltip("How tall the Sonic Pulse's arch stands, as a share of half its width: 1 is a half circle, lower is a flatter arch.")]
        [Range(0.1f, 1.5f)] public float pulseArchHeight = 0.8f;
        [Tooltip("The tallest the Sonic Pulse's arch ever stands, in metres, so at the far end it does not tower over the players it pushes.")]
        [Min(0.1f)] public float pulseArchMaxHeight = 2.2f;
        [Tooltip("How much the foot of the Sonic Pulse's arch curves: 1 follows the round edge of the ground the pulse really reaches, 0 is a straight arch between the cone's two edges, which stops short of the full reach in the middle.")]
        [Range(0f, 1f)] public float pulseArchBend = 1f;
        [Tooltip("How solid the Sonic Pulse's arch is as it leaves the caster, from 0 (invisible) to 1 (solid). Below about 0.8 the blue mixes with the grey floor into a dull slate; at 1 it hides the players it passes.")]
        [FormerlySerializedAs("pulseBandAlpha")]
        [Range(0f, 1f)] public float pulseArchAlpha = 0.85f;
        [Tooltip("How solid the Sonic Pulse's arch still is when it reaches the end of the pulse's reach, as a share of how it started: lower fades it out as it arrives.")]
        [Range(0f, 1f)] public float pulseArchEndStrength = 0.5f;
        [Tooltip("How solid the last after-image is, as a share of the arch: 1 makes every after-image as solid as the arch, lower fades them. Too low and they vanish into the grey floor.")]
        [Range(0f, 1f)] public float pulseTrailAlpha = 0.55f;
        [Tooltip("How pale the thin line along the middle of the Sonic Pulse's arch is: 0 is the arch's own blue, 1 is white. A paler middle keeps the arch visible over a grey floor for players who tell colours apart by brightness.")]
        [Range(0f, 1f)] public float pulseCoreWhiteness = 0.55f;
        [Tooltip("How thick the pale line along the middle of the Sonic Pulse's arch is, as a share of the arch's thickness.")]
        [Range(0.05f, 1f)] public float pulseCoreWidth = 0.3f;
        [Tooltip("How brightly the pale line along the middle of the Sonic Pulse's arch glows. Above 1 it blooms like the stun bolt, so the arch reads as electric, not painted; 1 is its plain colour, much above 3 the arch turns into a white smear.")]
        [Min(0f)] public float pulseCoreGlow = 2f;
        [Tooltip("How thick the thin outline in the caster's team colour is that runs just outside the Sonic Pulse's arch, in metres. It says whose pulse it is; 0 hides it.")]
        [Min(0f)] public float pulseEdgeWidth = 0.06f;
        [Tooltip("How solid the team-colour outline of the Sonic Pulse's arch is, as a share of the arch: it fades with the arch and its after-images. It lies beside the tube, never over it, so the arch keeps its own blue.")]
        [Range(0f, 1f)] public float pulseEdgeStrength = 0.8f;

        [Header("Flamethrower")]
        [Tooltip("The see-through material put on the flames of the Flamethrower each time it sprays and of the Rocket's burning ground as it lights: the Fire Body sheet, 64 frames of a flame with three tongues, a red rim and a yellow inner tongue, played as a flicker (made by make_fire.py in Shared/FX/Textures/Source~). It takes each flame's colour over its life from the UiTheme, so the same frames serve every team.")]
        public Material flameJetMaterial;
        [Tooltip("The material that adds light, put on the hot heart drawn over every flame of the Flamethrower and of the Rocket's burning ground: the Fire Core sheet, the same 64 frames' yellow inner tongue. Adding light lets the heart glow past white and bloom while the flame around it keeps its orange-red.")]
        public Material flameCoreMaterial;
        [Tooltip("How big each flame's hot heart is next to its flame: 1 the same size, lower keeps it inside the flame's yellow inner tongue.")]
        [Range(0.3f, 1f)] public float flameCoreSize = 0.9f;
        [Tooltip("Up to this many flames a second, every hot heart in the Flamethrower's jet is drawn at full strength; past it each heart is fainter in step, so a denser jet adds up to the same glow instead of washing out to pale yellow near the gun. 95 is the fire bake-off's jet; 0 never fades them.")]
        [Min(0f)] public float flameCoreFullRate = 95f;
        [Tooltip("How fast the flames of the Flamethrower and the Rocket's burning ground flicker, in frames of the fire sheet a second: each flame starts on a frame of its own and plays on through the sheet's 64. Lower looks lazy and slow, much higher looks like a sped-up film.")]
        [Range(4f, 60f)] public float flameFlickerFps = 32f;
        [Tooltip("How far each flame leans at random off the way it points, in degrees: the Flamethrower's flames point along their flight and the burning ground's straight up. 0 lines every flame up exactly, so the fire looks combed.")]
        [Range(0f, 45f)] public float flameLean = 10f;
        [Tooltip("How many flames overlap at every point along the Flamethrower's jet: 1 is just enough for one unbroken stream from the gun to the target, more makes it thicker and brighter but costs more to draw.")]
        [Min(0.5f)] public float flameJetOverlap = 1.5f;
        [Tooltip("How much of the Flamethrower's cone the flames' paths fan out over, as a share of its angle: low keeps a tight stream whose growing flames fill the cone's sides by the end, 0.9 sends them close to its edges, where the flames must stay thin to stay inside it.")]
        [Range(0.1f, 0.9f)] public float flameJetSpread = 0.5f;
        [Tooltip("How wide the Flamethrower's flames grow by the time they land, as a share of the widest they can be while staying inside the ground the cone burns: 1 lets the outermost flames touch its edge.")]
        [Range(0.2f, 1f)] public float flameJetWidth = 1f;
        [Tooltip("How big a flame is as it leaves the Flamethrower's gun, as a share of its full size where it lands; it grows evenly in between, so the jet is thin at the gun and widens as it flies. Lower needs more flames to stay unbroken near the gun.")]
        [Range(0.02f, 1f)] public float flameJetStartSize = 0.15f;
        [Tooltip("The most flames one Flamethrower spray keeps in the air at once. In the open the jet needs far fewer; pressed against a wall its gun is pulled back and its flames shrink, so this keeps a spray there as cheap to draw as in the open, at the cost of small gaps near the gun.")]
        [Min(10)] public int flameJetMostFlames = 150;
        [Tooltip("How fast each of the Flamethrower's flames still flies where it lands, as a share of its speed leaving the gun: low makes the flames burst out of the gun and then hang and billow at the end of the jet, 1 keeps them as fast all the way. They land as far out either way.")]
        [Range(0.1f, 1f)] public float flameJetSlowdown = 0.35f;
        [Tooltip("How far each of the Flamethrower's flames drifts upward over its flight, in metres, as hot fire does: the jet itself stays level at the gun's height, 0 keeps every flame exactly there.")]
        [Min(0f)] public float flameJetRise = 0.25f;
        [Tooltip("How brightly the hot heart of every flame glows, in light: its colour over life (UiTheme Fire Core Over Life) times this. Above 1 the heart blooms, so fire reads hot; much above 3 the jet turns into a white blob that hides the players in it.")]
        [Min(0f)] public float flameGlow = 2f;
        [Tooltip("How bright the flames themselves are, in light: their colour over life (UiTheme Fire Body Over Life) times this. Keep it at or near 1: only the heart should bloom, and a body pushed past white washes out to a pale cream that reads as smoke.")]
        [Range(0.2f, 1.5f)] public float flameBodyGlow = 1.05f;
        [Tooltip("How many embers fly from the Flamethrower's gun each second.")]
        [Min(0f)] public float flameEmbersPerSecond = 8f;
        [Tooltip("How far the middles of the Flamethrower's flames fly from the gun, as a share of the way to the end of its reach. Their soft fronts reach on past that, and the flames are kept small enough never to burn past the edge of the ground the cone burns: higher sends them farther but leaves the far flames less room to grow.")]
        [Range(0.3f, 1f)] public float flameJetReach = 0.75f;
        [Tooltip("How strong the flat fan on the floor under the Flamethrower's spray is: 1 is fully bright, lower leaves a faint marker of the ground that burns.")]
        [Range(0f, 1f)] public float flameFanStrength = 0.4f;

        [Header("Team fire")]
        [Tooltip("How fully the fire of the Flamethrower and of the Rocket's burning ground takes the colour of the team that fired it: 1 burns in the team's own colour, lower turns it part of the way from orange-red toward it, and 0 leaves every fire orange-red. Each flame keeps its own brightness either way. Fire whose team is unknown is always orange-red.")]
        [Range(0f, 1f)] public float fireTeamHue = 1f;
        [Tooltip("How much paler than its flame the hot heart of a team's fire is: 0 gives the heart the flame's full colour, 1 makes it plain white with only its glow. Higher reads hotter but tells the teams apart less in the middle of the fire; above about 0.2 the Orange team's fire looks paler than fire of no team.")]
        [Range(0f, 1f)] public float fireTeamHeartWhiteness = 0.2f;
        [Tooltip("The see-through material put on the flames of a team's fire: the same Fire Body frames as Flame Jet Material in plain grey, so the team colour over its life comes through unchanged (the orange sheet would darken a blue or purple flame almost to black). Made by make_fire.py in Shared/FX/Textures/Source~. Empty draws team fire on Flame Jet Material.")]
        public Material flameJetTeamMaterial;
        [Tooltip("The material that adds light, put on the hot heart of a team's fire: the Fire Core frames of Flame Core Material in plain white, so the heart glows in the team's paled colour. Empty draws it on Flame Core Material.")]
        public Material flameCoreTeamMaterial;

        [Header("Rocket Cursor Fire")]
        [Tooltip("How many flames rise each second from every square metre of the Rocket's burning ground: more makes a denser fire, fewer leaves a few big, lazy flames. Together with each flame's life (on the Fire Field prefab) it sets how many burn at once.")]
        [Min(0f)] public float fireFieldFlamesPerSquareMetre = 3f;
        [Tooltip("How many embers rise each second from every square metre of the Rocket's burning ground.")]
        [Min(0f)] public float fireFieldEmbersPerSquareMetre = 1.5f;
        [Tooltip("How long each flame of the Rocket's burning ground takes to catch, as a share of its life: it swells up from nothing over this, so the fire builds up after the rocket lands instead of flaring all at once. 0 lets each flame appear at full strength.")]
        [Range(0f, 0.6f)] public float fireFieldFlameCatch = 0.3f;
        [Tooltip("How solid each flame of the Rocket's burning ground is at its densest, 0 to 1: lower lets the floor and whoever stands in the fire show through it and the flames layer into each other, near 1 the fire piles up into one opaque blob that hides the players in it.")]
        [Range(0.2f, 0.9f)] public float fireFieldFlameOpacity = 0.7f;

        [Header("Guns")]
        [Tooltip("How many shots can light up the floor under them at the same time. Only shots you can see get a light, the nearest to your view first; more lights cost frame time in a big SMG fight, 0 turns the shot lights off.")]
        [Range(0, 8)] public int shotLightCap = 4;
        [Tooltip("How far, in metres, the light under a shot reaches across the floor and walls around it. Wide, so it reads as a soft wash moving with the shot rather than a spot.")]
        [Min(0f)] public float shotLightRange = 8f;
        [Tooltip("How bright the light under a shot is, in the shooter's team colour. Keep it faint: brighter, its glint on the glossy floor reads as a second bullet in the wrong place, and it can hide a player standing there.")]
        [Min(0f)] public float shotLightIntensity = 0.25f;
        [Tooltip("How many copies of one impact or muzzle flash can be on screen at once. Past this the oldest copy is moved to the newest hit, so a long SMG fight never makes new objects.")]
        [Min(1)] public int fxPoolCap = 24;
        [Tooltip("How far, in metres, each impact and muzzle flash is drawn toward your camera from the spot it happened. It stays on the same spot on screen, and a flash on a wall is not half hidden inside the wall; 0 draws it exactly where it happened.")]
        [Min(0f)] public float fxCameraPull = 1f;
        [Tooltip("How thick, in metres, the rocket's flat shockwave ring is drawn at the edge of its real blast.")]
        [Min(0.01f)] public float blastRingWidth = 0.2f;
        [Tooltip("How high, in metres, the light under a shot hangs over the floor straight below the shot (never above the shot itself). Higher spreads its glint on the glossy floor into a soft smudge; low, about 0.5, makes it a sharp bright dot that reads as a misplaced bullet.")]
        [Min(0.05f)] public float shotLightHeight = 1.6f;
        [Tooltip("How much of the light under a shot glints off the glossy floor and walls (0 to 1). The glint sits where the camera sees the reflection, not under the shot, so it reads as a second bullet in the wrong place; 0 keeps only the soft wash on the surface under the shot.")]
        [Range(0f, 1f)] public float shotLightShine = 0f;
        [Tooltip("How much brighter than plain Flash White every gun flash is drawn (impacts, the muzzle flash, the ricochet chevron). Above 1 the flash glows past the arena's stripes so a hit stands out; 1 is plain white, and much above 3 the glow swallows the flash's outline into a round blob that hides the player it hit.")]
        [Min(0f)] public float gunFlashGlow = 2.5f;

        [Header("Team accent")]
        [Tooltip("How much of the caster's team colour tints the grey of the movement abilities (the Dash streak and chevrons, the Blink shards and ring, the Sprint lines, the Zip Gun's cable and harpoon, the Teleport rings): 0 keeps them plain grey, 1 paints them fully in the team colour. A faint tint tells whose move it was while the grey still says movement.")]
        [Range(0f, 1f)] public float movementTeamTint = 0.3f;

        [Header("Dash")]
        [Tooltip("How wide the Dash's grey streak is at the dasher's end, in metres. It narrows to a sharp point where the dash began.")]
        [Min(0.01f)] public float dashStreakWidth = 0.5f;
        [Tooltip("How high above the floor the Dash streak runs, in metres. About hip height, so it reads as the path the body took.")]
        [Min(0f)] public float dashStreakHeight = 0.5f;
        [Tooltip("How solid the Dash streak and its floor chevrons are while the dash travels, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float dashStreakAlpha = 1f;
        [Tooltip("How long the Dash streak and its floor chevrons take to fade once the dash has ended, in seconds.")]
        [Min(0f)] public float dashFadeSeconds = 0.25f;
        [Tooltip("How many flat chevrons the Dash leaves on the floor where it began, pointing the way it went. 0 draws only the streak.")]
        [Range(0, 4)] public int dashChevronCount = 3;
        [Tooltip("How far apart the Dash's floor chevrons are, in metres. On a dash too short to hold them all they squeeze closer, and a dash stopped short by a wall shows only the chevrons it reached.")]
        [Min(0f)] public float dashChevronSpacing = 0.7f;
        [Tooltip("How wide each Dash floor chevron is from wing tip to wing tip, in metres.")]
        [Min(0.05f)] public float dashChevronSize = 0.6f;
        [Tooltip("How thick the lines of each Dash floor chevron are, in metres.")]
        [Min(0.01f)] public float dashChevronWidth = 0.1f;
        [Tooltip("How far behind the dasher the Dash streak's wide end stops, in metres, so the streak never paints over the dasher's legs.")]
        [Min(0f)] public float dashStreakGap = 1.05f;

        [Header("Blink")]
        [Tooltip("How many grey shards burst out where a player blinked away from.")]
        [Range(3, 16)] public int blinkShardCount = 8;
        [Tooltip("How long each Blink shard is from its base to its point, in metres.")]
        [Min(0.01f)] public float blinkShardLength = 0.45f;
        [Tooltip("How wide each Blink shard is at its base, in metres. It narrows to a sharp point.")]
        [Min(0.01f)] public float blinkShardWidth = 0.2f;
        [Tooltip("How far the Blink shards fly out from where the player stood, in metres.")]
        [Min(0f)] public float blinkShardReach = 1.5f;
        [Tooltip("How high above the floor the Blink shards burst, in metres: about the middle of the body that vanished.")]
        [Min(0f)] public float blinkShardHeight = 0.8f;
        [Tooltip("How long the Blink shards fly and fade, in seconds.")]
        [Min(0.01f)] public float blinkShardSeconds = 0.35f;
        [Tooltip("How far the flat hexagon ring reaches out on the floor where a player blinked to, in metres, measured to its corners.")]
        [Min(0.05f)] public float blinkRingRadius = 1.3f;
        [Tooltip("How thick the Blink landing ring's line is, in metres.")]
        [Min(0.01f)] public float blinkRingWidth = 0.12f;
        [Tooltip("How long the Blink landing ring takes to snap out to its full size, in seconds.")]
        [Min(0.01f)] public float blinkRingSnapSeconds = 0.12f;
        [Tooltip("How long the Blink landing ring takes to fade once it has snapped out, in seconds.")]
        [Min(0f)] public float blinkRingFadeSeconds = 0.3f;
        [Tooltip("How much wider the Blink landing ring keeps growing while it fades, as a share of its size: 0.35 ends it 35% wider. A ring that keeps moving reads as a landing, not as a lit floor tile; 0 holds it still.")]
        [Min(0f)] public float blinkRingSpread = 0.35f;
        [Tooltip("How solid the Blink shards and landing ring are at their strongest, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float blinkAlpha = 1f;

        [Header("Zip Gun")]
        [Tooltip("The Zip Gun's cable, in flight and during the pull: short grey segments with small chevrons between them that run toward the target. Its colour is put on each cable while playing, so this file is never changed while playing.")]
        public Material zipCable;
        [Tooltip("How wide the Zip Gun's cable is drawn, in metres. Its chevrons fill this width; the cable's segments are a thin line along its middle.")]
        [Min(0.01f)] public float zipCableWidth = 0.24f;
        [Tooltip("How far apart the chevrons on the Zip Gun's cable are, in metres.")]
        [Min(0.05f)] public float zipChevronSpacing = 0.6f;
        [Tooltip("How fast the chevrons run along the Zip Gun's cable toward the target, in metres per second. 0 holds them still.")]
        [Min(0f)] public float zipChevronSpeed = 8f;
        [Tooltip("How brightly the Zip Gun's harpoon glows in its grey: 0 is plain lit metal, about 0.6 keeps it readable over the dark floor without a halo.")]
        [Min(0f)] public float abilityShotGlow = 0.6f;
        [Tooltip("How long the Zip Gun's harpoon is drawn, as a multiple of the width of what it can hit: 1 spans exactly the hit, 1.5 draws it half as long again (it then reads bigger than the hit). Its point always sits at the front of the hit, so it touches a target exactly when it hooks it.")]
        [Range(0.5f, 3f)] public float zipHarpoonSize = 1.5f;

        [Header("Hook")]
        [Tooltip("Shotgun Silviu's Hook chain, in flight and while it drags the victim in: a row of links. Its colour (the Hook's row in the look table) is put on each chain while playing, so this file is never changed while playing.")]
        public Material hookChain;
        [Tooltip("How wide the Hook's chain is drawn, in metres.")]
        [Min(0.01f)] public float hookChainWidth = 0.26f;
        [Tooltip("How long one pair of links of the Hook's chain is (one seen flat, one edge-on), in metres. Shorter reads as a finer chain.")]
        [Min(0.05f)] public float hookLinkLength = 0.42f;
        [Tooltip("How fast the links run back toward Silviu while the chain drags the victim in, in metres per second. 0 holds them still.")]
        [Min(0f)] public float hookReelSpeed = 14f;
        [Tooltip("How long the hook head is drawn, as a multiple of the width of what it can hit: 1 spans exactly the hit. Its point sits at the front of the hit.")]
        [Range(0.5f, 3f)] public float hookHeadSize = 1.8f;

        [Header("Dome")]
        [Tooltip("How much brighter the Dome's edge is than the middle of its glass: 1 leaves the middle almost clear, so whoever is inside reads plainly and the team-coloured rim says whose it is.")]
        [Range(0f, 1f)] public float domeRim = 0.92f;
        [Tooltip("How bright Heal Herbert's Dome glows overall. Low keeps it a clear bubble rather than a solid ball.")]
        [Min(0f)] public float domeIntensity = 0.7f;
        [Tooltip("How many faint scan-lines drift up the Dome's glass per metre. 0 turns them off.")]
        [Min(0f)] public float domeScanDensity = 2.5f;
        [Tooltip("How wide the bright ring on the floor along the Dome's wall is, in metres: the line nobody walks through.")]
        [Min(0.01f)] public float domeRingWidth = 0.14f;
        [Tooltip("How opaque the floor ring along the Dome wall is: 1 is solid colour, lower lets the floor show through it.")]
        [Range(0f, 1f)] public float domeRingAlpha = 0.9f;
        [Tooltip("The Dome blinks to warn everyone it is about to go: for this last share of its life (0.25 = the last quarter).")]
        [Range(0f, 1f)] public float domeBlinkShare = 0.25f;
        [Tooltip("How many times a second the ending Dome blinks.")]
        [Min(0.1f)] public float domeBlinkPerSecond = 3f;
        [Tooltip("How dim the blinking Dome gets at the bottom of each blink: 1 = never dims, 0 = vanishes.")]
        [Range(0f, 1f)] public float domeBlinkLow = 0.3f;
        [Tooltip("How wide the shockwave ring is that snaps out when the Dome lands and shoves everyone out, in metres.")]
        [Min(0.01f)] public float domeLandRingWidth = 0.3f;
        [Tooltip("How long the Dome takes to pop at the end of its life, in seconds: it swells a little and fades.")]
        [Min(0.01f)] public float domePopSeconds = 0.22f;
        [Tooltip("How much bigger the Dome swells while it pops, as a share of its size (0.15 = 15% bigger).")]
        [Range(0f, 1f)] public float domePopGrowth = 0.15f;
        [Tooltip("Heard where the Dome lands: a heavy thump with a rising shimmer as it shoves everyone out.")]
        public AudioClip domeLandSound;
        [Tooltip("Heard where the Dome pops at the end of its life.")]
        public AudioClip domePopSound;

        [Header("Lazer Larry")]
        [Tooltip("Heard on Larry's own screen the moment his stand-still ring closes: his next shot goes through walls.")]
        public AudioClip standReadySound;
        [Tooltip("How long the Trap flies from Larry's hand to where it lands, in seconds. Only the look: it is placed at once.")]
        [Min(0f)] public float trapTossSeconds = 0.35f;
        [Tooltip("How high the Trap's toss arcs at its top, in metres.")]
        [Min(0f)] public float trapTossHeight = 1.6f;
        [Tooltip("How wide the Trap's open jaws are on the floor, in metres from its middle to the tips of the teeth.")]
        [Min(0.05f)] public float trapJawRadius = 0.6f;
        [Tooltip("How thick the lines of the Trap's jaws and teeth are, in metres.")]
        [Min(0.005f)] public float trapJawWidth = 0.11f;
        [Tooltip("How many teeth each of the Trap's two jaws has.")]
        [Range(2, 12)] public int trapTeethPerJaw = 6;
        [Tooltip("How long the Trap's jaws take to snap shut on a player, in seconds.")]
        [Min(0.01f)] public float trapSnapSeconds = 0.08f;
        [Tooltip("How much the Trap's teeth glow in Larry's team colour: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float trapJawGlow = 2.5f;
        [Tooltip("How long the closed jaws take to fade once the hold is over, in seconds.")]
        [Min(0.01f)] public float trapFadeSeconds = 0.3f;
        [Tooltip("Heard where Larry's Trap lands after its toss: a small metal clunk on the floor.")]
        public AudioClip trapLandSound;
        [Tooltip("Heard where the Trap snaps shut on a player: a hard metal snap.")]
        public AudioClip trapSnapSound;
        [Tooltip("How bright the Motion Sight outline is: it adds Larry's team colour over a moving enemy, through walls and fog.")]
        [Min(0f)] public float motionOutlineIntensity = 1.4f;
        [Tooltip("How much of the Motion Sight outline is its edge: 1 draws only the rim, so it reads as an outline round the body.")]
        [Range(0f, 1f)] public float motionOutlineRim = 0.95f;
        [Tooltip("How much bigger than the body the Motion Sight outline is drawn, as a multiple of the body's size.")]
        [Min(1f)] public float motionOutlineScale = 1.15f;
        [Tooltip("How wide the faint ring on the floor is that shows Motion Sight's reach round Larry, in metres. His team sees it while it runs.")]
        [Min(0.01f)] public float motionReachRingWidth = 0.12f;
        [Tooltip("How see-through Motion Sight's reach ring is: 1 is solid.")]
        [Range(0f, 1f)] public float motionReachRingAlpha = 0.35f;
        [Tooltip("Heard round Larry when he casts Motion Sight: a low sonar sweep as the radar comes on.")]
        public AudioClip motionSightCastSound;
        [Tooltip("Heard on an enemy's own screen the moment Motion Sight outlines them.")]
        public AudioClip motionSeenSound;
        [Tooltip("How see-through the Lazer Lance's warning strip on the floor is as Larry starts casting: the whole 40 m path, as wide as the " +
                 "beam, shown to everyone, through the fog too. 1 is solid.")]
        [Range(0f, 1f)] public float lanceWarningAlpha = 0.16f;
        [Tooltip("How solid the brighter strip is that runs along the warning from Larry to the far end over the cast: when it reaches the end, " +
                 "the beam fires. 1 is solid.")]
        [Range(0f, 1f)] public float lanceFillAlpha = 0.42f;
        [Tooltip("How thick the outline round the warning strip is, in metres, drawn in Larry's team colour so everyone reads whose beam it is.")]
        [Min(0.01f)] public float lanceEdgeWidth = 0.1f;
        [Tooltip("How much the warning strip's outline glows: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float lanceEdgeGlow = 1.6f;
        [Tooltip("How long the fired beam stays on screen, in seconds: full width as it fires, narrowing to nothing over this time.")]
        [Min(0.05f)] public float lanceBeamSeconds = 0.55f;
        [Tooltip("Heard round Larry as he starts casting the Lazer Lance: a charge that rises over the cast.")]
        public AudioClip lanceChargeSound;
        [Tooltip("Heard along the Lazer Lance's line as it fires: a heavy blast with a long zap.")]
        public AudioClip lanceFireSound;

        [Header("Fire on the floor")]
        [Tooltip("The flat-coloured material every fire standing on the floor is drawn with (the Rocket's burning ground, Firebob's wall, " +
                 "trail and burning players, Tommy's fire): the Toon Fire shader cuts each flame from the Fire Toon sheet into a darker rim, " +
                 "its own colour and a pale hot middle, with a crisp edge, and shrinks it as it dies instead of fading it. Empty draws them " +
                 "on the Flamethrower's sheets.")]
        public Material toonFlameMaterial;
        [Tooltip("The same, for the hot heart drawn inside each of those flames: paler and brighter, so it blooms a little.")]
        public Material toonHeartMaterial;
        [Tooltip("The soft light every fire on the floor throws round itself (Kenney's circle_05, added light): it makes the fire sit on " +
                 "the floor and read from above even where its flames are thin. Empty draws no light.")]
        public Material fireGlowMaterial;
        [Tooltip("How bright the light round a fire on the floor is: 0 none, 1 the fire's own colour added at full strength.")]
        [Range(0f, 1.5f)] public float fireGlowStrength = 0.8f;
        [Tooltip("How far the light round a fire reaches, as a multiple of the fire's own size: 1 lights just the burning ground, more " +
                 "spills a soft glow past its edge.")]
        [Range(0.8f, 3f)] public float fireGlowReach = 1.7f;
        [Tooltip("How much the light round a fire flickers: 0 steady, 0.5 wavers by half its brightness.")]
        [Range(0f, 0.8f)] public float fireGlowFlicker = 0.25f;

        [Header("Firebob")]
        [Tooltip("How far apart the pillars of flame stand along Firebob's wall (and Tommy's Fire pillars), in metres: lower packs more " +
                 "pillars into the same wall and costs more flames, higher leaves gaps you can see the floor through.")]
        [Min(0.3f)] public float flameWallPillarSpacing = 1f;
        [Tooltip("How wide each flame of a pillar is, in metres.")]
        [Min(0.05f)] public float flamePillarWidth = 1.15f;
        [Tooltip("How tall each flame of a pillar is next to its width: 1 round, 2 twice as tall as wide.")]
        [Min(0.5f)] public float flamePillarStretch = 2f;
        [Tooltip("How high the flames of a pillar climb over their life, in metres: the height of the column of fire.")]
        [Min(0f)] public float flamePillarRise = 2.4f;
        [Tooltip("How many flames a second climb each pillar: more makes a solid column, fewer a flickering one, and costs more.")]
        [Min(0f)] public float flamePillarFlamesPerSecond = 11f;
        [Tooltip("How big the flames of Firebob's trail are, as a share of the Rocket's burning ground's: low, small fire that smothers " +
                 "the path rather than standing tall.")]
        [Range(0.1f, 1f)] public float fireTrailFlameScale = 0.65f;
        [Tooltip("How long a piece of Firebob's trail takes to spread to its wider size, in seconds: it creeps out rather than snapping.")]
        [Min(0f)] public float fireTrailSpreadSeconds = 0.3f;
        [Tooltip("How high the flames on a burning player climb up their body over each flame's life, in metres.")]
        [Min(0f)] public float burnBodyRise = 1.2f;
        [Tooltip("How far in front of a burning player (toward the camera) their flames stand, in metres: 0 burns round their feet, where " +
                 "the body hides half the fire.")]
        [Min(0f)] public float burnBodyFront = 0.4f;
        [Tooltip("The flames Firebob's wall, his trail and every burning body are built from: the Floor Flames of the Rocket's burning ground " +
                 "(Design/Resources/Fire Field.prefab), copied and laid out over each one's own shape in the fire colours of the UiTheme.")]
        public ParticleSystem firebobFlames;
        [Tooltip("How thick the flames of Firebob's wall stand, as a multiple of Flame Pillar Flames Per Second: higher reads as a solid " +
                 "wall, and costs more flames.")]
        [Min(0.1f)] public float flameWallFlameDensity = 7f;
        [Tooltip("How thick the flames of Firebob's trail stand, as a multiple of the Rocket's burning ground.")]
        [Min(0.1f)] public float fireTrailFlameDensity = 1.2f;
        [Tooltip("Heard where Firebob's flame wall lights: a whoosh of fire catching along it.")]
        public AudioClip flameWallSound;
        [Tooltip("Heard round Firebob when his fire trail starts: a rush of flame as he speeds off.")]
        public AudioClip fireTrailSound;
        [Tooltip("Heard round Firebob through the whole Fuse, by everyone: a tone that rises until he blows.")]
        public AudioClip fuseToneSound;
        [Tooltip("Heard where Firebob's Fuse goes off: a heavy blast.")]
        public AudioClip fuseBlastSound;
        [Tooltip("How wide the line of the Fuse's growing ring is on the floor, in metres.")]
        [Min(0.01f)] public float fuseRingWidth = 0.16f;
        [Tooltip("How much the Fuse's ring glows in Firebob's fire: 1 is the plain colour, more blooms. It grows brighter as it closes on the blast.")]
        [Min(0f)] public float fuseRingGlow = 2.5f;
        [Tooltip("How long the flash of the Fuse's blast stays on the floor, in seconds.")]
        [Min(0.05f)] public float fuseBlastSeconds = 0.45f;
        [Tooltip("How wide the flames on a player burning from Firebob stand round their feet, in metres.")]
        [Min(0.05f)] public float burnBodyRadius = 0.35f;
        [Tooltip("How big the flames on a player burning from Firebob are at one stack, as a share of the Rocket's burning ground's flames.")]
        [Min(0.05f)] public float burnBodyFlameScale = 0.4f;
        [Tooltip("How many flames a second rise from a burning player for each of Firebob's burn stacks: more stacks, more fire.")]
        [Min(0f)] public float burnBodyFlamesPerStack = 6f;
        [Tooltip("How much bigger each burn stack makes the flames on a burning player, as a share of the first stack's size.")]
        [Min(0f)] public float burnBodyGrowthPerStack = 0.35f;
        [Tooltip("How big each burn-stack pip at a burning player's feet is, in metres across. One lights per stack.")]
        [Min(0.01f)] public float burnPipSize = 0.2f;
        [Tooltip("How far apart the burn-stack pips are, in metres.")]
        [Min(0.01f)] public float burnPipSpacing = 0.32f;
        [Tooltip("How far in front of a burning player's feet the burn-stack pips lie on the floor, toward the camera, in metres: clear of the " +
                 "name and health bars over their head.")]
        public float burnPipOffset = 0.85f;
        [Tooltip("How much the lit burn-stack pips glow: 1 is the plain fire colour, more blooms.")]
        [Min(0f)] public float burnPipGlow = 2f;

        [Header("Bruno Bounce")]
        [Tooltip("How wide the line on the floor between Bruno's two portal pads is, in metres: everyone sees which pads are a pair.")]
        [Min(0.01f)] public float padLinkWidth = 0.12f;
        [Tooltip("How see-through the line between the pads is at its faintest: it pulses a little brighter from there. 1 is solid.")]
        [Range(0f, 1f)] public float padLinkAlpha = 0.45f;
        [Tooltip("For how many seconds at the end of their time the pads and their line blink, so everyone sees the pair is about to go.")]
        [Min(0f)] public float padEndingBlinkSeconds = 3f;
        [Tooltip("How long the flash lasts at both pads when a round or a player goes through, in seconds.")]
        [Min(0.05f)] public float padFlashSeconds = 0.3f;
        [Tooltip("How wide that flash ring grows, as a share of the pad's size: 1 is the pad's own edge.")]
        [Min(0.1f)] public float padFlashScale = 0.8f;
        [Tooltip("How much the flash glows in the colour of whoever went through: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float padFlashGlow = 2.5f;
        [Tooltip("How wide the ring is that fills on a pad under your feet while you wait to travel, in metres.")]
        [Min(0.01f)] public float padChannelRingWidth = 0.14f;
        [Tooltip("Heard where Bruno puts down a portal pad.")]
        public AudioClip padPlaceSound;
        [Tooltip("Heard at both pads when a round or a player goes through: a short warp.")]
        public AudioClip padWarpSound;
        [Tooltip("Heard round Bruno when Full Auto starts, by everyone.")]
        public AudioClip fullAutoSound;
        [Tooltip("How wide the ring round Bruno's feet is while Full Auto runs, in metres. It empties as the time runs out.")]
        [Min(0.01f)] public float fullAutoRingWidth = 0.16f;
        [Tooltip("How far from Bruno's middle that ring sits, in metres.")]
        [Min(0.1f)] public float fullAutoRingRadius = 0.9f;
        [Tooltip("How much the Full Auto ring glows in Bruno's team colour: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float fullAutoRingGlow = 2f;
        [Tooltip("Heard round Bruno when his bouncing ray starts, by everyone near: it hums for the ray's length.")]
        public AudioClip bounceRaySound;

        [Header("Charge Charlie")]
        [Tooltip("How wide the line of a Scout drone's circle on the floor is, in metres. Everyone sees the circle from the moment it is placed.")]
        [Min(0.01f)] public float droneRingWidth = 0.14f;
        [Tooltip("How see-through the drone's circle is while the drone is still on its way: it fills round once over the wait. 1 is solid.")]
        [Range(0f, 1f)] public float droneWaitAlpha = 0.45f;
        [Tooltip("How much the drone's circle glows while it shows the area to his team: 1 is the plain team colour, more blooms.")]
        [Min(0f)] public float droneSeeingGlow = 2f;
        [Tooltip("How high above the floor the drone hovers over its circle, in metres (the little craft everyone sees).")]
        [Min(0.5f)] public float droneHoverHeight = 4f;
        [Tooltip("How big the drone craft is, in metres across.")]
        [Min(0.1f)] public float droneSize = 0.7f;
        [Tooltip("Heard where Charlie's drone arrives over its circle, by everyone near: a soft whirr.")]
        public AudioClip droneDeploySound;
        [Tooltip("Heard by Charlie's team when the drone starts showing its circle: a scan ping.")]
        public AudioClip droneScanSound;

        [Header("Controlled drone (flown with the movement keys; in no kit today)")]
        [Tooltip("How wide the line of the circle round the flown drone is, in metres: the area its team sees through it.")]
        [Min(0.01f)] public float controlledDroneRingWidth = 0.14f;
        [Tooltip("How see-through that circle is on the enemies' screens (they see the drone and where it looks, fainter). 1 is solid.")]
        [Range(0f, 1f)] public float controlledDroneEnemyRingAlpha = 0.35f;
        [Tooltip("How much the circle glows on its own team's screens: 1 is the plain team colour, more blooms.")]
        [Min(0f)] public float controlledDroneSeeingGlow = 2f;
        [Tooltip("How high above the floor the flown drone flies, in metres (the little craft everyone sees). It flies over walls.")]
        [Min(0.5f)] public float controlledDroneHoverHeight = 3.2f;
        [Tooltip("How big the flown drone craft is, in metres across.")]
        [Min(0.1f)] public float controlledDroneSize = 1.1f;
        [Tooltip("How long the flown drone takes to fall to the floor and fade when its pilot's control ends, in seconds.")]
        [Min(0.05f)] public float controlledDroneFallSeconds = 0.6f;
        [Tooltip("How long the pilot's view takes to swing over to the drone when it launches, and back to him when it ends, in seconds.")]
        [Min(0f)] public float controlledDroneCameraSeconds = 0.35f;
        [Tooltip("How long the tag dart's streak is, in metres.")]
        [Min(0.1f)] public float droneDartLength = 1.4f;
        [Tooltip("How wide the tag dart's streak is, in metres.")]
        [Min(0.01f)] public float droneDartWidth = 0.14f;
        [Tooltip("How big the tag mark over a tagged enemy is, in metres across. The pilot's team and the tagged player see it.")]
        [Min(0.1f)] public float droneTagMarkSize = 1.2f;
        [Tooltip("How high over the tagged enemy's feet the mark floats, in metres: above their name tag.")]
        [Min(0f)] public float droneTagMarkHeight = 5.6f;
        [Tooltip("Heard where the flown drone is launched, by everyone near: a whirr going up.")]
        public AudioClip controlledDroneDeploySound;
        [Tooltip("The flown drone's hum while it flies, heard round the drone by everyone near; it loops.")]
        public AudioClip droneFlightSound;
        [Tooltip("Heard where the flown drone fires its tag dart, by everyone near.")]
        public AudioClip droneDartSound;
        [Tooltip("Heard by the tagged enemy and by the pilot's team when the dart tags someone: a scan ping.")]
        public AudioClip controlledDroneScanSound;
        [Header("Charge Charlie: guided missile, weak spot and Sky beam")]
        [Tooltip("How long Charge Charlie's guided missile is drawn, in metres. Drawing only: how easy it is to hit is on the Guided Missile prefab.")]
        [Min(0.2f)] public float missileLength = 1.5f;
        [Tooltip("How much the missile's nose, band and fins glow in his team's colour: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float missileGlow = 2f;
        [Tooltip("How long the trail behind the missile is, in seconds of flight.")]
        [Min(0f)] public float missileTrailSeconds = 0.45f;
        [Tooltip("How wide the trail is where it leaves the missile, in metres.")]
        [Min(0f)] public float missileTrailWidth = 0.28f;
        [Tooltip("How big the flame behind the missile is, in metres across.")]
        [Min(0.05f)] public float missileFlameSize = 0.5f;
        [Tooltip("How wide the flash ring is where the missile is shot down, in metres; hitting a wall or running out draws half of it.")]
        [Min(0.1f)] public float missileBurstRadius = 1.6f;
        [Tooltip("Where the weak spot's zone on the floor starts, in metres from the middle of the marked enemy.")]
        [Min(0f)] public float weakSpotInnerMetres = 1.1f;
        [Tooltip("Where the weak spot's zone on the floor ends, in metres from the middle of the marked enemy. Long enough to " +
                 "show past their own health bar when the missile came from the top of the screen.")]
        [Min(0.1f)] public float weakSpotOuterMetres = 5f;
        [Tooltip("How solid the weak spot's zone is filled: 0 only its edge, 1 fully solid.")]
        [Range(0f, 1f)] public float weakSpotFill = 0.45f;
        [Tooltip("How much the weak spot's zone glows (the fill in Charlie's team colour, the edge in UiTheme's Weak Spot Color): 1 is the plain colour, more blooms.")]
        [Min(0f)] public float weakSpotGlow = 2f;
        [Tooltip("How long the zone flashes when a shot comes in through it, in seconds.")]
        [Min(0f)] public float weakSpotFlashSeconds = 0.18f;
        [Tooltip("Heard where the missile is launched, by everyone near.")]
        public AudioClip missileLaunchSound;
        [Tooltip("The missile's engine while it flies, heard round it by everyone near; it loops.")]
        public AudioClip missileFlightSound;
        [Tooltip("How high the engine sounds: 1 is the clip as it is, more is higher and faster.")]
        [Range(0.5f, 3f)] public float missileFlightPitch = 1.3f;
        [Tooltip("Heard where the missile sticks to an enemy and opens the weak spot.")]
        public AudioClip missileStickSound;
        [Tooltip("Heard where the missile is shot down, by everyone near: a hard crack.")]
        public AudioClip missileShotDownSound;
        [Tooltip("Heard where the missile hits a wall, is blocked by a shield or runs out of time.")]
        public AudioClip missileEndSound;
        [Tooltip("The tick for a shot through the weak spot, heard by the shooter and by the enemy who was hit.")]
        public AudioClip weakSpotHitSound;
        [Tooltip("How high that tick sounds: 1 is the clip as it is, more is higher and shorter.")]
        [Range(0.5f, 3f)] public float weakSpotHitPitch = 1.9f;
        [Tooltip("How wide the line of the Sky beam's circle on the floor is, in metres.")]
        [Min(0.01f)] public float skyBeamRingWidth = 0.18f;
        [Tooltip("How wide the beam from the sky is at its core, as a share of the circle it burns: it swells on every tick.")]
        [Range(0.05f, 1f)] public float skyBeamCoreShare = 0.3f;
        [Tooltip("How high the beam reaches up toward the camera, in metres. Much higher and its top passes close to the camera and " +
                 "floods the screen; it thins toward the top so it reads as coming from far above.")]
        [Min(2f)] public float skyBeamHeight = 10f;
        [Tooltip("How much the Sky beam glows on a tick: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float skyBeamGlow = 3f;
        [Tooltip("How long a tick's flash lasts, in seconds.")]
        [Min(0.05f)] public float skyBeamFlashSeconds = 0.35f;
        [Tooltip("Heard where the Sky beam's circle appears, by everyone near: a rising charge from above.")]
        public AudioClip skyBeamWarnSound;
        [Tooltip("Heard where the Sky beam burns, on each tick.")]
        public AudioClip skyBeamTickSound;

        [Header("Missile Marcel")]
        [Tooltip("How big the flame behind Marcel's guided rocket is at launch, in metres across.")]
        [Min(0.05f)] public float guidedFlameSize = 0.45f;
        [Tooltip("How much the rocket's flame grows by the time it has its full bonus: 1.5 makes it two and a half times its launch size, so a " +
                 "rocket that has flown far (or was turned) reads as the dangerous one.")]
        [Min(0f)] public float guidedFlameGrowth = 1.5f;
        [Tooltip("How much the rocket's flame glows: 1 is the plain fire colour, more blooms.")]
        [Min(0f)] public float guidedFlameGlow = 2.5f;
        [Tooltip("How wide the flash ring is where the rocket turns toward the cursor, in metres.")]
        [Min(0.1f)] public float guidedTurnFlashRadius = 0.9f;
        [Tooltip("How wide the Link's mark ring round a marked player's feet is, in metres (its radius).")]
        [Min(0.2f)] public float linkMarkRadius = 0.85f;
        [Tooltip("How thick the Link's mark ring and its countdown arc are drawn, in metres.")]
        [Min(0.01f)] public float linkMarkWidth = 0.12f;
        [Tooltip("How thick the line joining the two marks is drawn, in metres.")]
        [Min(0.01f)] public float linkLineWidth = 0.14f;
        [Tooltip("How much the Link's marks and line glow: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float linkGlow = 2.2f;
        [Tooltip("How big the countdown number over a marked player is (text size in metres, roughly).")]
        [Min(0.2f)] public float linkCountdownSize = 1.6f;
        [Tooltip("How far beyond the mark ring, on your side of it, the countdown number stands, in metres (over the head it would hide under the nameplate).")]
        [Min(0f)] public float linkCountdownGap = 0.45f;
        [Tooltip("Heard where Marcel fires a Link marker shot.")]
        public AudioClip linkShotSound;
        [Tooltip("Heard where a Link mark lands, on a player or a wall.")]
        public AudioClip linkMarkSound;
        [Tooltip("Heard where the two marked things are yanked together.")]
        public AudioClip linkSnapSound;
        [Tooltip("How thick the thin circle round Marcel is while a rocket of his flies, in metres: it shows how far from him the rocket can still be turned. Only he sees it.")]
        [Min(0.005f)] public float guidedReachRingWidth = 0.06f;
        [Tooltip("How solid that circle is: 0 invisible, 1 fully solid.")]
        [Range(0f, 1f)] public float guidedReachRingAlpha = 0.45f;
        [Tooltip("How see-through Marcel's after-image is where he blinked from: 0 invisible, 1 solid. Everyone who can see the spot sees it.")]
        [Range(0f, 1f)] public float afterImageAlpha = 0.55f;
        [Tooltip("How much the after-image glows in his team colour: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float afterImageGlow = 1.6f;
        [Tooltip("How fast the after-image flickers in its last second, in flickers a second.")]
        [Min(0f)] public float afterImageFlicker = 8f;
        [Tooltip("Heard where Marcel's after-image appears as he blinks away.")]
        public AudioClip afterImageSound;
        [Tooltip("Heard where Marcel lands when he snaps back to his after-image.")]
        public AudioClip afterImageReturnSound;

        [Header("Totem Tommy")]
        [Tooltip("Fire's colour wherever Tommy shows an element: the Fire totem, the glyph on his gun, its HUD icon's family. Fire is a triangle.")]
        public Color totemFireColor = new Color(1f, 0.36f, 0.1f, 1f);
        [Tooltip("Earth's colour: the Earth totem, the glyph on his gun. Earth is a square.")]
        public Color totemEarthColor = new Color(0.78f, 0.56f, 0.24f, 1f);
        [Tooltip("Water's colour (the Ice totem in code): the Water totem, the glyph on his gun, the barrier shell on an ally. Ice is a diamond.")]
        public Color totemIceColor = new Color(0.45f, 0.88f, 1f, 1f);
        [Tooltip("The air totem's colour (a ring floating beside him); his team's colour edges it.")]
        public Color airTotemColor = new Color(0.9f, 0.96f, 1f, 1f);
        [Tooltip("How much the totems' shapes, the gun glyph and the barrier shell glow: 1 is the plain colour, more blooms.")]
        [Min(0f)] public float totemGlow = 2.2f;
        [Tooltip("How tall the element totem's pole stands, in metres; its element shape sits on top.")]
        [Min(0.2f)] public float totemHeight = 1.7f;
        [Tooltip("How big the element shape on top of the totem is, in metres across.")]
        [Min(0.1f)] public float totemEmblemSize = 1.1f;
        [Tooltip("How thick the totem's lines are drawn, in metres.")]
        [Min(0.01f)] public float totemLineWidth = 0.15f;
        [Tooltip("How thick the totem's aura ring on the floor is drawn, in metres. The ring is the aura's real reach.")]
        [Min(0.01f)] public float totemRingWidth = 0.09f;
        [Tooltip("How see-through the aura ring is: 1 solid, lower fainter, so it marks the area without covering the floor.")]
        [Range(0f, 1f)] public float totemRingAlpha = 0.55f;
        [Tooltip("How many element shapes circle the aura ring (flames for Fire, stones for Earth, shards for Water).")]
        [Range(0, 12)] public int totemRingShapes = 6;
        [Tooltip("How fast those shapes circle the ring, in degrees a second.")]
        public float totemRingSpin = 40f;
        [Tooltip("How thick the flames on the floor round the Fire totem are: 1 as thick as Firebob's trail, lower thinner, so its shape and ring still read.")]
        [Range(0f, 1f)] public float totemFireDensity = 0.35f;
        [Tooltip("How long the totem flies when tossed beyond Toss Beyond, in seconds (look only: it works from where it lands at once).")]
        [Min(0f)] public float totemTossSeconds = 0.3f;
        [Tooltip("How high the thrown totem arcs on its way to the cursor, in metres.")]
        [Min(0f)] public float totemTossArc = 1.6f;
        [Tooltip("How long the Water totem's pulse ring takes to race out to the aura's edge, in seconds.")]
        [Min(0.05f)] public float totemPulseSeconds = 0.45f;
        [Tooltip("How far the shell of the Water barrier sits from the middle of a body, in metres (radius).")]
        [Min(0.2f)] public float barrierShellRadius = 0.8f;
        [Tooltip("How thick the barrier shell's lines are drawn, in metres.")]
        [Min(0.01f)] public float barrierShellWidth = 0.06f;
        [Tooltip("How big the element glyph over his gun is, in metres across: the element his shot has.")]
        [Min(0.05f)] public float elementGlyphSize = 0.7f;
        [Tooltip("How high above the floor the glyph lies, in metres: it lies flat just ahead of his gun, so the nameplate never covers it.")]
        [Min(0f)] public float elementGlyphHeight = 0.12f;
        [Tooltip("How far ahead of him, the way he faces, the glyph lies, in metres.")]
        [Min(0f)] public float elementGlyphForward = 1.1f;
        [Tooltip("How big the air totem's ring is, in metres across.")]
        [Min(0.1f)] public float airTotemSize = 0.8f;
        [Tooltip("How fast the air totem's ring spins, in degrees a second.")]
        public float airTotemSpin = 220f;
        [Tooltip("How far the air totem bobs up and down as it floats, in metres.")]
        [Min(0f)] public float airTotemBob = 0.1f;
        [Tooltip("Heard by Tommy when Shift opens his element picker.")]
        [UnityEngine.Serialization.FormerlySerializedAs("shuffleTickSound")]
        public AudioClip pickerOpenSound;
        [Tooltip("Heard by everyone near where the element totem lands, set down or thrown.")]
        public AudioClip totemPlaceSound;
        [Tooltip("Heard at the Water totem each time it gives the allies near it a barrier.")]
        public AudioClip barrierPulseSound;
        [Tooltip("Heard on a player whose Water barrier takes a hit.")]
        public AudioClip barrierBreakSound;
        [Tooltip("Heard where the air totem appears beside him.")]
        public AudioClip airTotemSound;
        [Tooltip("How big the element shape spinning round his element shots is, in metres across.")]
        [Min(0.05f)] public float elementShotShapeSize = 0.6f;
        [Tooltip("How thick the element shape round his element shots is drawn, in metres.")]
        [Min(0.01f)] public float elementShotLineWidth = 0.07f;
        [Tooltip("How fast that shape spins, in degrees a second.")]
        public float elementShotSpin = 540f;
        [Tooltip("How thick the glowing line down the middle of each flame pillar (the Fire ultimate) is, in metres.")]
        [Min(0.01f)] public float totemPillarWidth = 0.22f;
        [Tooltip("How high above the floor that line runs, in metres.")]
        [Min(0f)] public float totemPillarHeight = 0.7f;
        [Tooltip("How thick the flames along each pillar are: 1 as thick as Firebob's trail.")]
        [Range(0f, 1f)] public float totemPillarFlames = 0.8f;
        [Tooltip("How high an enemy's body is thrown by the Earth ultimate, in metres (look only: their hitbox stays, so they can still be hit).")]
        [Min(0f)] public float earthThrowHeight = 1.3f;
        [Tooltip("How long the Earth ultimate's shock ring takes to race out to its edge, in seconds.")]
        [Min(0.05f)] public float earthShockSeconds = 0.35f;
        [Tooltip("How many water shapes stand round the edge of the Water ultimate's ward.")]
        [Range(0, 16)] public int iceWardShapes = 8;
        [Tooltip("How tall the water shapes round the ward stand, in metres.")]
        [Min(0.1f)] public float iceWardShapeSize = 1.1f;
        [Tooltip("Heard at the totem when the Fire ultimate lights its pillars.")]
        public AudioClip totemPillarsSound;
        [Tooltip("Heard at the totem when the Earth ultimate throws enemies up.")]
        public AudioClip totemEarthThrowSound;
        [Tooltip("Heard at the totem when the Water ultimate raises its ward.")]
        public AudioClip totemIceWardSound;

        [Header("Sprint")]
        [Tooltip("How many grey speed-lines stream behind a sprinting player's feet.")]
        [Range(1, 6)] public int sprintLineCount = 3;
        [Tooltip("How long each Sprint speed-line is, in metres.")]
        [Min(0.05f)] public float sprintLineLength = 0.75f;
        [Tooltip("How thick each Sprint speed-line is, in metres.")]
        [Min(0.005f)] public float sprintLineWidth = 0.12f;
        [Tooltip("How far apart the Sprint speed-lines are side by side, in metres.")]
        [Min(0f)] public float sprintLineSpread = 0.25f;
        [Tooltip("How far behind the middle of a sprinting player the speed-lines begin, in metres, so they never cover the player or their feet.")]
        [Min(0f)] public float sprintLineBehind = 0.6f;
        [Tooltip("How far back each Sprint speed-line slides before it fades out and starts again, in metres.")]
        [Min(0f)] public float sprintLineTravel = 0.7f;
        [Tooltip("How many times a second each Sprint speed-line slides back and starts again: higher reads as faster.")]
        [Min(0.1f)] public float sprintLineRate = 3f;
        [Tooltip("How fast a sprinting player must actually move before the speed-lines show, in metres per second, so holding Sprint while standing still draws nothing.")]
        [Min(0.01f)] public float sprintLineMinSpeed = 1f;
        [Tooltip("How solid the Sprint speed-lines are at their strongest, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float sprintLineAlpha = 1f;
        [Tooltip("How high above the floor the Sprint speed-lines run, in metres: just above it, so they read as kicked up by the feet.")]
        [Min(0f)] public float sprintLineLift = 0.06f;

        [Header("Teleport")]
        [Tooltip("How thick the flat grey hexagon is that marks a Teleport: on a portal while someone channels in it, and at both ends of a trip on other players' screens, in metres. Keep it clearly thicker than the floor's seam lines, or the mark reads as part of the floor.")]
        [Min(0.01f)] public float teleportRingWidth = 0.2f;
        [Tooltip("How solid the Teleport's hexagon marks are, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float teleportRingAlpha = 1f;

        [Header("Portal")]
        [Tooltip("How thick the portal's hexagon frame on the floor is, in metres. Its corners sit on the portal's real edge, where a player can still use it.")]
        [Min(0.01f)] public float portalFrameWidth = 0.14f;
        [Tooltip("How big the turning hexagon inside a portal is, as a share of the portal's size: 0.5 is half as wide as the frame.")]
        [Range(0.1f, 0.95f)] public float portalInnerScale = 0.55f;
        [Tooltip("How thick the turning hexagon inside a portal is, in metres.")]
        [Min(0.01f)] public float portalInnerWidth = 0.07f;
        [Tooltip("How fast the hexagon inside a portal turns, in degrees each second. Slow, so it reads as a live gate without pulling the eye.")]
        public float portalInnerTurnSpeed = 20f;

        [Header("Mines")]
        [Tooltip("How brightly the light on a mine's cap glows in its team colour while it is on: 1 is the plain team colour, more makes it bloom.")]
        [Min(0f)] public float mineCapGlow = 1.5f;
        [Tooltip("Seconds from one blink of a mine's light to the next. Every player sees the same mine blink at the same moment. 0 keeps the light on steadily.")]
        [Min(0f)] public float mineBlinkPeriod = 1f;
        [Tooltip("How many seconds each blink of a mine's light lasts.")]
        [Min(0f)] public float mineBlinkOnSeconds = 0.2f;
        [Tooltip("How bright a mine's light stays between blinks, as a share of the blink: 0 goes dark, 1 never blinks.")]
        [Range(0f, 1f)] public float mineCapDim = 0.3f;

        [Header("Cover")]
        [Tooltip("How thick the glowing team-colour band along every edge of a placed cover wall is, in metres. It is what tells you whose cover it is.")]
        [Min(0f)] public float coverEdgeWidth = 0.08f;
        [Tooltip("How brightly the edges of a placed cover wall glow in its owner's colour: 1 is the plain team colour, more makes it bloom.")]
        [Min(0f)] public float coverEdgeGlow = 1.2f;

        [Header("Electric Fence")]
        [Tooltip("How many times a second the electric arcs between an Electric Fence's pylons jump into a new shape. Every player sees the same shape at the same moment.")]
        [Min(1f)] public float fenceArcRate = 15f;
        [Tooltip("How many kinks each electric arc has between two neighbouring pylons: more reads as a more jagged spark.")]
        [Range(2, 10)] public int fenceArcPointsPerGap = 5;
        [Tooltip("How far an electric arc between pylons jumps in, out, up and down, in metres.")]
        [Min(0f)] public float fenceArcJitter = 0.15f;
        [Tooltip("How thick each electric arc between the fence's pylons is, in metres.")]
        [Min(0.005f)] public float fenceArcWidth = 0.06f;
        [Tooltip("How brightly the Electric Fence's red arcs glow: 1 is the plain danger red, more makes them bloom.")]
        [Min(0f)] public float fenceArcGlow = 1.2f;
        [Tooltip("How much of the owner's colour an Electric Fence pylon's body takes: 0 is black, 1 the full team colour. The arcs are red for every team, so the pylons are what says whose fence it is: keep them light enough to read in the team colour at play zoom.")]
        [Range(0f, 1f)] public float fencePylonShade = 0.6f;
        [Tooltip("How much a fence pylon glows in its owner's colour on top of its body: 0 not at all, 1 as bright as the team colour; above 1 they start to bloom.")]
        [Min(0f)] public float fencePylonGlow = 1.2f;

        [Header("Heal Zone")]
        [Tooltip("How deep the ring of hexagon cells inside the Heal Zone's edge is, in metres. The middle of the zone stays clear so the players standing in it are easy to see; the edge line still marks the whole area that heals.")]
        [Min(0f)] public float aoeRingBand = 1.6f;
        [Tooltip("How wide one hexagon cell of the Heal Zone's ring is across its flat sides, in metres. Smaller cells make a finer, busier ring.")]
        [Min(0.1f)] public float aoeCellSize = 0.7f;
        [Tooltip("How much dark floor shows between two neighbouring cells of the Heal Zone's ring, in metres, so each cell reads as its own hexagon.")]
        [Min(0f)] public float aoeCellGap = 0.08f;
        [Tooltip("How thick the outline of each hexagon cell in the Heal Zone's ring is, in metres.")]
        [Min(0.005f)] public float aoeCellLineWidth = 0.05f;
        [Tooltip("How thick the hard line round the Heal Zone's edge is, in metres. It wears the caster's team colour and sits on the zone's real radius: inside it the caster's team heals.")]
        [Min(0.01f)] public float aoeEdgeWidth = 0.16f;
        [Tooltip("How solid the line round the Heal Zone's edge is, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float aoeEdgeAlpha = 1f;
        [Tooltip("How many of the Heal Zone's cells are lit at any moment, as a share of them all: 0 leaves every cell dim, 1 lights them all and the ring stops flickering.")]
        [Range(0f, 1f)] public float aoeLitShare = 0.35f;
        [Tooltip("How solid the outline of a lit Heal Zone cell is, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float aoeLitLineAlpha = 0.85f;
        [Tooltip("How solid the outline of a dim Heal Zone cell is, from 0 (invisible) to 1 (solid). Keep it above 0 so the whole ring always shows.")]
        [Range(0f, 1f)] public float aoeDimLineAlpha = 0.3f;
        [Tooltip("How strongly a lit Heal Zone cell fills with green between its lines, from 0 (lines only) to 1 (solid). Keep it low so a player standing on a lit cell stays easy to see.")]
        [Range(0f, 1f)] public float aoeLitFillAlpha = 0.3f;
        [Tooltip("How many times a second the Heal Zone's cells change which ones are lit. The pattern comes from the server clock and the caster, so every player sees the same flicker.")]
        [Min(0.1f)] public float aoeFlickerRate = 8f;
        [Tooltip("How high above the floor the Heal Zone's ring is drawn, in metres: just enough that it never flickers into the floor.")]
        [Min(0f)] public float aoeLift = 0.04f;

        [Header("Raybeam")]
        [Tooltip("How solid the Raybeam's red sheath is, from 0 (invisible) to 1 (solid). The sheath covers exactly what its three lines hit; keep it see-through so a player under the beam stays easy to see, the white core carries the beam.")]
        [Range(0f, 1f)] public float raybeamSheathAlpha = 0.4f;
        [Tooltip("How wide the Raybeam's white-hot core is, as a share of ONE hit line's width (the Raybeam's Beam Width): one core runs down the middle of the beam; 0 draws no core, 1 makes it as wide as one line.")]
        [Range(0f, 1f)] public float raybeamCoreShare = 0.25f;
        [Tooltip("How brightly each Raybeam's white core glows: 1 is plain white, more makes it bloom; much above 2 the glow swallows the red sheath.")]
        [Min(0f)] public float raybeamCoreGlow = 2f;
        [Tooltip("How thick the thin outline in the caster's team colour is that runs just outside the Raybeam's red sheath and round its charging hexagon, in metres. It says whose beam it is; 0 hides it.")]
        [Min(0f)] public float raybeamEdgeWidth = 0.05f;
        [Tooltip("How solid the team-colour outline of the Raybeam and of its charging hexagon is, from 0 (hidden) to 1 (solid).")]
        [Range(0f, 1f)] public float raybeamEdgeAlpha = 0.9f;
        [Tooltip("How much dark floor shows between the Raybeam's red sheath (or its charging hexagon) and the team-colour outline, in metres. The gap keeps an orange outline from melting into the red; 0 lays the outline against it.")]
        [Min(0f)] public float raybeamEdgeGap = 0.04f;
        [Tooltip("How brightly the Raybeam's team-colour outline glows, on the beam and round its charging hexagon: 1 is the plain team colour, more makes it bloom and stand off the red.")]
        [Min(0f)] public float raybeamEdgeGlow = 1.5f;
        [Tooltip("How big the red hexagon at the caster's gun is the moment the Raybeam is pressed, from its middle to a corner, in metres. It shrinks to Raybeam Charge End Radius over the wind-up, so everyone who can see the caster knows the beams are about to fire.")]
        [Min(0f)] public float raybeamChargeStartRadius = 1.2f;
        [Tooltip("How big the Raybeam's charging hexagon is when the beams fire, from its middle to a corner, in metres: the size it shrinks down to at the gun.")]
        [Min(0f)] public float raybeamChargeEndRadius = 0.25f;
        [Tooltip("How thick the red line of the Raybeam's charging hexagon is, in metres.")]
        [Min(0.01f)] public float raybeamChargeWidth = 0.14f;
        [Tooltip("How solid the red line of the Raybeam's charging hexagon is, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float raybeamChargeAlpha = 0.9f;
        [Tooltip("How brightly the Raybeam's charging hexagon glows red: 1 is the plain danger red, a little more makes it bloom. Much above 1.3 the red washes out towards pink and nears an orange team's outline.")]
        [Min(0f)] public float raybeamChargeGlow = 1.2f;

        [Header("Mech team colours")]
        [Tooltip("How much of the team colour the mech's body takes: 0 is a plain pale grey, 1 is the full team colour. Never so dark that the mech reads as black.")]
        [Range(0f, 1f)] public float mechBaseMix = 0.85f;
        [Tooltip("How bright the glow on a mech is: the brightest part of the team colour is shown at this strength, where 1 is as bright as the colour can be shown and more makes the glow bloom. The model only has a few glowing parts (the chin lamp and a strip). Above about 2 the glow turns pale and drifts toward pink or white.")]
        public float mechGlowStrength = 1.8f;
        [Tooltip("The material every team's mech is copied from: the model's own maps, with a greyscale glow-line map so the glow can take any team colour. Each team wears its own copy at runtime, so this file is never changed while playing.")]
        public Material mechTemplate;

        [Header("Hit flash")]
        [Tooltip("How long a mech flashes white when a hit lands on it, in seconds: it stays full white for this time and then the mech's own look comes straight back, and every new hit starts it over. Everyone who can see the mech sees it. 0 switches the flash off. Much above 0.15 a mech under steady fire stays white and its team colour stops reading.")]
        [Min(0f)] public float hitFlashSeconds = 0.1f;
        [Tooltip("How bright the white of a hit flash is at its peak: 1 lights the whole mech plain white, more makes it bloom. The white itself is the UiTheme's Flash White, the same as every gun's impact flash.")]
        [Min(0f)] public float hitFlashGlow = 1.2f;
        [Tooltip("The shortest time between two flashes from damage over time (a burn, the fire field, the Electric Fence, the sudden-death circle), in seconds. The burn status ticks every frame, so this sets how fast a burning mech blinks; the fire field (1 s), the fence (1 s per target) and the sudden-death circle (0.5 s) tick slower and only skip a flash that comes within this time of another one. Bullets, blasts and contact hits always flash. Keep it well above Hit Flash Seconds or a burning mech stays white; below about 0.33 it blinks more than three times a second, which some players find hard to look at. 0 flashes on every tick.")]
        [Min(0f)] public float overTimeFlashGapSeconds = 0.35f;

        [Header("Arena surfaces")]
        [Tooltip("The floor's paint and shine under its hexagon grid.")]
        public SurfaceLook floorSurface = new SurfaceLook(new Color(0.16f, 0.17f, 0.19f, 1f), 0.7f, 0f);
        [Tooltip("The paint and shine of the tall boundary walls under their circuit stripes.")]
        public SurfaceLook wallSurface = new SurfaceLook(new Color(0.12f, 0.13f, 0.15f, 1f), 0.75f, 0.1f);
        [Tooltip("The paint and shine of the blocks (houses, crates and other solid cover) under their circuit stripes.")]
        public SurfaceLook blockSurface = new SurfaceLook(new Color(0.2f, 0.21f, 0.24f, 1f), 0.7f, 0.1f);
        [Tooltip("The paint and shine of the low barriers' sides: dark and glossy like the rest of the arena, a little darker than the floor so a barrier's side reads as the shaded side of something raised. They get no circuit stripes, only the light stripe down their top below, so low cover always reads as cover.")]
        public SurfaceLook barrierSurface = new SurfaceLook(new Color(0.1f, 0.105f, 0.12f, 1f), 0.75f, 0.1f);
        [Tooltip("The colour of the stripe painted down the middle of every low barrier's top: a light grey, matte paint that never glows and is never a team's colour, clearly lighter than the walls' edge lines, so from the camera a low barrier reads as a raised bar of low cover with a dark margin either side of its stripe.")]
        public Color barrierTopStripeColor = new Color(0.86f, 0.87f, 0.9f, 1f);
        [Tooltip("How wide the light stripe down the middle of a low barrier's top is, in metres; it runs the barrier's whole length. Keep it well under the barriers' width (about 0.5 to 0.6 m) so a dark margin shows either side: a stripe as wide as the top reads as a plain grey block instead of low cover.")]
        [Min(0f)] public float barrierTopStripeWidth = 0.22f;
        [Tooltip("How much of the low barriers' top stripe is drawn with its own light, so it reads as clearly in the dim corners as under the lamps: 0 is plain lit paint, higher lights it more. Keep the stripe's colour (taken in linear light) times this below 0.6 so it never glows like an owned line, and above a wall's edge line so it stands out.")]
        [Range(0f, 0.9f)] public float barrierTopStripeSelfLight = 0.6f;
        [Tooltip("How strongly the glossy arena mirrors the sky: 0 shows no sky in the shine, 1 shows all of it. Lower it if the floor turns pale at a shallow view and players get harder to see.")]
        [Range(0f, 1f)] public float reflectionStrength = 0.5f;

        [Header("Floor hexagon grid")]
        [Tooltip("How wide one floor hexagon is across its flat sides, in metres. It is also the size of the tiles that will show who owns the ground.")]
        [Min(0.5f)] public float floorTileSize = 3f;
        [Tooltip("How thick the lines between floor hexagons are, in metres.")]
        [Min(0f)] public float floorLineWidth = 0.05f;
        [Tooltip("How much the floor's hexagon lines glow away from every zone: 0 shows no grid there, about 0.05 is a faint grid that never competes with a player or a shot. Keep it fainter than a neutral zone's lighter lines, or the zone's band will not stand out.")]
        [Min(0f)] public float floorGridGlow = 0.05f;
        [Tooltip("How brightly the hexagon lines glow in the owner's colour on ground a team owns. 1 is the colour at full strength; keep it under about 1.5 so the glow gets only a thin halo.")]
        [Min(0f)] public float ownedEdgeGlow = 1.2f;
        [Tooltip("How much a hexagon on owned ground glows with the owner's colour in its middle, at its strongest near the zone. Keep it low so a player standing on it stays easy to see.")]
        [Min(0f)] public float ownedFillGlow = 0.2f;
        [Tooltip("Keeps a faint team colour on the floor (an owned hexagon's fill, an Electric Fence's floor band) reading as that team. The dark blue-grey floor pulls a faint colour toward its own blue, so a faint orange reads red-brown and a faint purple bluish; this moves the colour's middle channel toward its brightest to push it back. 0 leaves the team colour as it is; about 0.35 keeps orange orange. The hexagon lines and everything bright keep the exact team colour.")]
        [Range(0f, 1f)] public float ownedFillHueLift = 0.35f;

        [Header("Ownership on the floor")]
        [Tooltip("How far past a zone's capture ring the floor and walls still show its owner, in floor hexagons: 1 paints one ring of tiles outside the circle you capture in, 0 paints only the tiles whose middle is inside it.")]
        [Min(0f)] public float ownerBandTiles = 1f;
        [Tooltip("How strongly an owned hexagon fills with the owner's colour at the zone's middle, from 0 (lines only) to 1 (the full Owned Fill Glow).")]
        [Range(0f, 1f)] public float ownerFillInside = 1f;
        [Tooltip("How strongly an owned hexagon fills at the outer edge of the painted band, from 0 to 1. The fill fades from the middle's strength down to this, and never grows outward, so the zone reads as a soft pool of its owner's colour.")]
        [Range(0f, 1f)] public float ownerFillEdge = 0.2f;
        [Tooltip("Ticked: the whole map is split into one section per zone, and every floor hexagon and wall shows the owner of the zone whose tower is nearest, right up to the next section. The colour is strongest at the tower and keeps the edge strength above for the rest of the section. Unticked: only the ground around each capture ring is coloured, as before.")]
        public bool ownerWholeSections = true;
        [Tooltip("Ticked: while a team captures a zone its colour spreads over the section from the tower outward in step with the capture bar, and while a zone is drained its owner's colour pulls back toward the tower, leaving neutral ground behind. Unticked: a section changes colour only at the moment its owner changes. Needs Owner Whole Sections.")]
        public bool ownerCaptureSpreads = true;

        [Header("Ripple when a zone flips")]
        [Tooltip("How long the ring of brightened floor hexagons takes to run from a tower to the edge of its zone's painted ground when the zone changes owner, in seconds. The floor then rests in its new colour.")]
        [Min(0.05f)] public float rippleSeconds = 0.6f;
        [Tooltip("How far the running ring of brightened floor hexagons reaches to either side of its line, in metres, fading out to nothing at that distance. About one floor hexagon lights two rings of tiles at a time; less lights a thinner ring.")]
        [Min(0.1f)] public float rippleRingWidth = 3f;
        [Tooltip("How brightly the running ring lights the floor hexagons in the zone's new colour: 1 is the plain colour, more makes it bloom. It fades out as the ring reaches the edge.")]
        [Min(0f)] public float rippleGlow = 0.8f;

        [Header("Team hexagon under the feet")]
        [Tooltip("Whether every player stands on a flat hexagon in their team's colour, so you can tell teams apart by the ground under them. Untick it to hide every one of these hexagons at once.")]
        public bool feetHexShown = true;
        [Tooltip("How far the hexagon under a player's feet reaches from their middle to one of its corners, in metres. Big enough to show round the mech at the normal camera, small enough to leave most of the floor's own owner tiles in view.")]
        [Min(0.1f)] public float feetHexRadius = 1.1f;
        [Tooltip("How thick the bright edge of the hexagon under a player's feet is, in metres.")]
        [Min(0.005f)] public float feetHexEdgeWidth = 0.08f;
        [Tooltip("How solid the bright edge of the hexagon under a player's feet is, from 0 (invisible) to 1 (solid).")]
        [Range(0f, 1f)] public float feetHexEdgeAlpha = 0.9f;
        [Tooltip("How strongly the inside of the hexagon under a player's feet fills with the team colour, from 0 (edge only) to 1 (solid). Keep it soft so the floor's owner tiles still show through.")]
        [Range(0f, 1f)] public float feetHexFillAlpha = 0.2f;
        [Tooltip("How high above the floor the hexagon under a player's feet is drawn, in metres: just enough that it never flickers into the floor.")]
        [Min(0.001f)] public float feetHexLift = 0.03f;

        [Header("Heal effect")]
        [Tooltip("How many green plus signs rise round a player at once while their health is going up (zone regeneration, the spawn, a health pack, the Heal Zone).")]
        [Min(1)] public int healSparkCount = 7;
        [Tooltip("How long one green plus sign takes to rise from the player's feet to its highest point, in seconds. Shorter rises faster.")]
        [Min(0.1f)] public float healSparkRiseSeconds = 1.1f;
        [Tooltip("How far from the middle of the player the green plus signs rise, in metres. Just outside the mech, so they ring it rather than hide in it.")]
        [Min(0f)] public float healSparkRadius = 1.25f;
        [Tooltip("How high above the player's feet a green plus sign appears, in metres.")]
        [Min(0f)] public float healSparkStartHeight = 0.3f;
        [Tooltip("How far a green plus sign rises before it fades out, in metres.")]
        [Min(0.1f)] public float healSparkRiseMetres = 1.9f;
        [Tooltip("The size of one green plus sign, tip to tip, in metres, at its fullest (they grow in as they appear and shrink as they fade).")]
        [Min(0.02f)] public float healSparkSize = 0.8f;
        [Tooltip("How brightly the green plus signs glow. Above 1 they catch a thin halo from the bloom; keep it low enough that a healing player stays easy to see.")]
        [Min(0f)] public float healSparkGlow = 2f;
        [Tooltip("How long the green plus signs keep rising after a player's health last went up, in seconds. It bridges the gaps between health updates from other players and between the Heal Zone's ticks (keep it above the zone's Tick Seconds, or the signs blink off between ticks), and lets a health pack's one big heal show for a moment.")]
        [Min(0f)] public float healSparkTailSeconds = 1.2f;
        [Tooltip("A rise in health that comes together with the body jumping more than this many metres is a respawn or a new round putting the player back at their spawn, not healing, so it shows no green plus signs. Larger than any normal step between two health updates.")]
        [Min(0.5f)] public float healSpawnJumpMetres = 5f;

        [Header("Wall and block circuit stripes")]
        [Tooltip("The colour the floor grid and the circuit stripes glow in away from every zone. A neutral cool white with no blue cast, kept dim, so it never reads as a team's colour.")]
        public Color outsideLineColor = new Color(0.8f, 0.86f, 0.92f, 1f);
        [Tooltip("How much the circuit stripes on walls and blocks glow away from every zone: 0 turns them off there. Keep it well below the owned glow, so these faint lines never compete with ground a team owns.")]
        [Min(0f)] public float outsideStripeGlow = 0.35f;
        [Tooltip("How brightly the circuit stripes glow in the owner's colour on walls and blocks near ground a team owns. Keep it under about 1.5 so the glow gets only a thin halo.")]
        [Min(0f)] public float stripeGlow = 1.2f;
        [Tooltip("The size of one square of the circuit pattern on walls and blocks, in metres. Each square holds at most one turn or one node, so smaller squares make a busier pattern.")]
        [Min(0.25f)] public float circuitCellSize = 1.5f;
        [Tooltip("How thick the circuit stripes are, in metres.")]
        [Min(0f)] public float stripeWidth = 0.06f;
        [Tooltip("How wide the small square nodes where stripes end or meet are, in metres.")]
        [Min(0f)] public float nodeSize = 0.22f;
        [Tooltip("How thick the glowing line around the top of every wall and block is, in metres. It is what shows a wall's shape when seen from above.")]
        [Min(0f)] public float topEdgeWidth = 0.08f;
        [Tooltip("How often a circuit stripe runs on sideways from one square into the next: 0 never, 1 always. Higher gives long level runs.")]
        [Range(0f, 1f)] public float circuitAcrossChance = 0.55f;
        [Tooltip("How often a circuit stripe runs up or down from one square into the next: 0 never, 1 always. Lower than the sideways chance keeps the pattern mostly level.")]
        [Range(0f, 1f)] public float circuitUpChance = 0.3f;

        [Header("Capture towers")]
        [Tooltip("The material of a capture tower's body and columns: the arena wall's dark glossy look, whose circuit stripes take the zone owner's colour from the ground the tower stands on. Point it at another arena surface material, such as the blocks', to give the towers that tint instead. Dominion spawn towers keep their own solid team colour.")]
        public Material towerBody;
        [Tooltip("How much of a capture tower's lid is dark, as a share of its width: the rest is a glowing rim in the owner's colour. 0 makes the whole lid glow; about 0.75 leaves a rim as wide as the glowing base ring, so from above an owned tower reads as a glowing outline instead of a solid disc of colour.")]
        [Range(0f, 0.95f)] public float towerCrownInset = 0.75f;

        public IReadOnlyList<AbilityLook> AbilityLooks => abilityLooks;
        public AbilityLook RespawnBubbleLook => respawnBubbleLook;

        // Only the saved asset: a look made in memory (tests make literal ones) would repaint the real arena.
        private void OnValidate()
        {
#if UNITY_EDITOR
            if (!UnityEditor.EditorUtility.IsPersistent(this))
                return;
#endif
            ArenaShaderGlobals.Push(this);
        }

        // In a player the asset loads with the first scene that references UiTheme. The Editor pushes the saved asset from
        // ArenaLookEditorGlobals instead: here every CreateInstance (tests make literal looks) would overwrite the real look.
        private void OnEnable()
        {
            if (!Application.isEditor)
                ArenaShaderGlobals.Push(this);
        }

        /// <summary>Finds a row by ability Id, never by position.</summary>
        public bool TryGetLook(int abilityId, out AbilityLook look)
        {
            for (int i = 0; i < abilityLooks.Count; i++)
            {
                if (abilityLooks[i].AbilityId != abilityId)
                    continue;
                look = abilityLooks[i];
                return true;
            }
            look = default;
            return false;
        }
    }
}
