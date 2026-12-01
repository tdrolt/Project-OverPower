using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// The packs: the three Tier III health packs (where each stands is in ArenaLayout), and the spot packs placed from a list per map
    /// below - ultimate charge packs on every map and the Dominion 2v2 health packs. How much they give, how long they stay gone, how close
    /// you have to stand, and what they look like (a health pack's green is the UI Theme's healing green). One asset, shared by every pack.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Health Pack Config", fileName = "HealthPackConfig")]
    public sealed class HealthPackConfig : ScriptableObject
    {
        [Tooltip("Health a pack gives back when you walk over it hurt. You never go above your maximum health.")]
        [SerializeField, Min(0f)] private float healAmount = 50f;

        [Tooltip("Seconds a pack stays gone after someone takes it, before it comes back for everyone.")]
        [SerializeField, Min(1f)] private float respawnSeconds = 30f;

        [Tooltip("How close, in metres, your centre must be to the middle of the pack to take it.")]
        [SerializeField, Min(0.1f)] private float pickupRadius = 1.2f;

        [Tooltip("Extra metres of leeway the host allows when it checks you were standing on the pack, " +
                 "because it sees your position a moment late.")]
        [SerializeField, Min(0f)] private float hostSlackMetres = 1.5f;

        [Tooltip("If the host has not answered your request after this many seconds, you ask again.")]
        [SerializeField, Min(0.1f)] private float retrySeconds = 0.2f;

        [Tooltip("A player must be missing at least this much health to take a pack, so a sliver of damage does not use it up. " +
                 "0 = any damage at all. Full health never takes it.")]
        [SerializeField, Min(0f)] private float minimumMissingHealth = 10f;

        [Tooltip("How many times you ask again for a pack you are standing on before giving up until you step off it and back on.")]
        [SerializeField, Min(1)] private int maxAttemptsPerVisit = 6;

        [Tooltip("How long, in seconds, the host waits for the room to confirm the pack it just gave out before it trusts its " +
                 "own record again. Only matters if the confirmation never arrives.")]
        [SerializeField, Min(0.1f)] private float pendingWriteSeconds = 1.5f;

        [Tooltip("Colour of a pack's cross on the minimap while the pack is gone and waiting to come back. A ready pack shows there in " +
                 "the healing green of the UI Theme, like the pack itself.")]
        [SerializeField] private Color takenColour = new Color(0.5f, 0.5f, 0.5f, 1f);

        [Tooltip("How brightly the floating cross and the edge of its pad glow while the pack is ready to take. Above 1 they catch a " +
                 "halo from the bloom. The green itself is the healing green of the UI Theme.")]
        [SerializeField, Min(0f)] private float readyGlow = 1.6f;

        [Tooltip("How bright the cross and the edge of its pad stay while the pack is gone and waiting to come back, as a share of the " +
                 "healing green (0 = black, 1 = the full green, unglowing). Low, so a waiting pack reads as off, but high enough that " +
                 "players still see where it will come back on the darkest floor.")]
        [SerializeField, Range(0f, 1f)] private float respawningBrightness = 0.45f;

        [Tooltip("Colour of the flat hexagon pad on the floor under the cross: dark, like the arena's walls, so the green edge round it " +
                 "stands out. The pad reaches exactly as far as the pickup radius, so standing anywhere on it takes the pack.")]
        [SerializeField] private Color padColour = new Color(0.05f, 0.055f, 0.065f, 1f);

        [Tooltip("How thick the pad on the floor is, in metres: a low plate, never something to step up onto (it has no collider).")]
        [SerializeField, Min(0.01f)] private float padThicknessMetres = 0.08f;

        [Tooltip("How wide the glowing green edge round the pad is, in metres.")]
        [SerializeField, Min(0.01f)] private float padEdgeWidthMetres = 0.09f;

        [Tooltip("How strongly the inside of the pad fills with green, from 0 (edge only) to 1 (solid green). Even a few hundredths " +
                 "already turn the dark pad clearly green, so keep it at 0 for a dark pad with a glowing edge.")]
        [SerializeField, Range(0f, 1f)] private float padFillAlpha = 0f;

        [Tooltip("Size of the cross in metres, tip to tip.")]
        [SerializeField, Min(0.2f)] private float crossSizeMetres = 1.2f;

        [Tooltip("How high above the ground the middle of the cross floats, in metres.")]
        [SerializeField, Min(0f)] private float floatHeightMetres = 1.2f;

        [Tooltip("How far, in metres, the cross bobs up and down from its resting height.")]
        [SerializeField, Min(0f)] private float bobHeightMetres = 0.15f;

        [Tooltip("How many full up-and-down bobs the cross makes each second.")]
        [SerializeField, Min(0f)] private float bobCyclesPerSecond = 0.6f;

        [Tooltip("How far the cross leans back from standing straight up, in degrees. 0 = perfectly upright. The game camera " +
                 "looks almost straight down, so a fully upright cross is seen edge-on as a bar; leaning it back lets the plus " +
                 "sign show. The lean turns with the cross, so below about 60 the cross is edge-on to the camera for part of every turn " +
                 "and reads as a green bar.")]
        [SerializeField, Range(0f, 80f)] private float crossLeanDegrees = 65f;

        [Tooltip("How fast the cross turns, in degrees per second.")]
        [SerializeField] private float spinDegreesPerSecond = 60f;

        [Tooltip("How wide the lines along the edges of the floating cross and icosahedron are, in metres. Their faces are one flat colour, " +
                 "so the lines are what shows their shape.")]
        [SerializeField, Min(0.001f)] private float shapeEdgeMetres = 0.05f;

        [Tooltip("The colour of those lines.")]
        [SerializeField] private Color shapeEdgeColour = Color.black;

        [Header("Ultimate pack pickup rings")]
        [Tooltip("How many rings rise round a player who takes an ultimate charge pack. Everyone who can see that player sees them.")]
        [SerializeField, Range(1, 6)] private int pickupRingCount = 3;

        [Tooltip("Seconds each ring takes to rise from the feet and fade out.")]
        [SerializeField, Min(0.05f)] private float pickupRingSeconds = 0.8f;

        [Tooltip("Seconds between one ring starting and the next.")]
        [SerializeField, Min(0f)] private float pickupRingDelaySeconds = 0.15f;

        [Tooltip("A ring's radius at the feet, in metres.")]
        [SerializeField, Min(0.05f)] private float pickupRingStartRadius = 0.7f;

        [Tooltip("A ring's radius at the top, in metres: wider than at the start, so the rings open out as they climb.")]
        [SerializeField, Min(0.05f)] private float pickupRingEndRadius = 1.2f;

        [Tooltip("How high the rings rise above the floor, in metres.")]
        [SerializeField, Min(0f)] private float pickupRingRiseMetres = 2.6f;

        [Tooltip("How thick each ring's line is, in metres.")]
        [SerializeField, Min(0.01f)] private float pickupRingWidthMetres = 0.08f;

        public float ShapeEdgeMetres => shapeEdgeMetres;
        public Color ShapeEdgeColour => shapeEdgeColour;
        public int PickupRingCount => pickupRingCount;
        public float PickupRingSeconds => pickupRingSeconds;
        public float PickupRingDelaySeconds => pickupRingDelaySeconds;
        public float PickupRingStartRadius => pickupRingStartRadius;
        public float PickupRingEndRadius => pickupRingEndRadius;
        public float PickupRingRiseMetres => pickupRingRiseMetres;
        public float PickupRingWidthMetres => pickupRingWidthMetres;

        [Header("Ultimate charge packs")]
        [Tooltip("How much of the ultimate meter a pack gives, as a share of the whole meter: 0.3 = 30%. A pack is never taken with a full meter; it stays for the others.")]
        [SerializeField, Range(0f, 1f)] private float ultimateChargeFraction = 0.3f;

        [Tooltip("Seconds an ultimate charge pack stays gone after someone takes it, before it comes back for everyone.")]
        [SerializeField, Min(1f)] private float ultimateRespawnSeconds = 30f;

        [Tooltip("The colour of an ultimate charge pack's floating icosahedron and pad edge: the ultimate meter's yellow by default.")]
        [SerializeField] private Color ultimatePackColour = new Color(1f, 0.85f, 0.25f, 1f);

        [Header("Ultimate charge packs: the words")]
        [Tooltip("Whether an ultimate charge pack shows a line of words above it when you are near: what it gives, that your meter is full, or when it comes back.")]
        [SerializeField] private bool ultimateLabelShown = true;
        [Tooltip("How close you must be to an ultimate charge pack for its words to show, in metres.")]
        [SerializeField, Min(0f)] private float ultimateLabelWithinMetres = 14f;
        [Tooltip("How high above the ground the words float, in metres. Above the turning shape.")]
        [SerializeField, Min(0f)] private float ultimateLabelHeightMetres = 3.1f;
        [Tooltip("How big the words above the pack are.")]
        [SerializeField, Min(0.5f)] private float ultimateLabelFontSize = 6f;
        [Tooltip("The words on a ready pack. {0} becomes the share of the meter it gives, in percent.")]
        [SerializeField] private string ultimateLabelReadyFormat = "ULTIMATE +{0}%";
        [Tooltip("The words on a ready pack while your own meter is full, so you see why walking over it does nothing.")]
        [SerializeField] private string ultimateLabelFullText = "ULTIMATE FULL";
        [Tooltip("The words on a pack someone took. {0} becomes the seconds until it is back.")]
        [SerializeField] private string ultimateLabelReturningFormat = "BACK IN {0}";
        [Tooltip("Whether words pop up and rise from the pack for the player who takes it.")]
        [SerializeField] private bool ultimatePopShown = true;
        [Tooltip("The words that pop up for the taker. {0} becomes the share of the meter gained, in percent.")]
        [SerializeField] private string ultimatePopFormat = "+{0}% ULTIMATE";
        [Tooltip("How long the popped-up words rise and stay readable before they are gone, in seconds.")]
        [SerializeField, Min(0.1f)] private float ultimatePopSeconds = 1.4f;
        [Tooltip("How far the popped-up words rise, in metres.")]
        [SerializeField, Min(0f)] private float ultimatePopRiseMetres = 2.2f;
        [Tooltip("How big the popped-up words are.")]
        [SerializeField, Min(0.5f)] private float ultimatePopFontSize = 8f;

        [System.Serializable]
        public sealed class PackSpotSet
        {
            [Tooltip("The map these spots belong to: its scene's name (Game Scene is the triangle map of Conquest and Dominion 3v3v3).")]
            public string sceneName = "";
            [Tooltip("Health the health packs of this list give back (the Tier III packs keep Heal Amount above).")]
            public float healAmount = 50f;
            [Tooltip("Where each ultimate charge pack stands on this map: world X and Z, in metres.")]
            public Vector2[] ultimateSpots = new Vector2[0];
            [Tooltip("Where each extra health pack stands on this map: world X and Z, in metres.")]
            public Vector2[] healthSpots = new Vector2[0];
            public string SceneName => sceneName;
            public float HealAmount => healAmount;
            public Vector2[] UltimateSpots => ultimateSpots;
            public Vector2[] HealthSpots => healthSpots;
        }

        [Header("Spot packs, per map")]
        [Tooltip("For each map, where its ultimate charge packs and its extra health packs stand. A map not listed has none.")]
        [SerializeField] private PackSpotSet[] spotSets = new PackSpotSet[0];

        public float UltimateChargeFraction => ultimateChargeFraction;
        public int UltimateRespawnMs => Mathf.RoundToInt(ultimateRespawnSeconds * 1000f);
        public Color UltimatePackColour => ultimatePackColour;
        public bool UltimateLabelShown => ultimateLabelShown;
        public float UltimateLabelWithinMetres => ultimateLabelWithinMetres;
        public float UltimateLabelHeightMetres => ultimateLabelHeightMetres;
        public float UltimateLabelFontSize => ultimateLabelFontSize;
        public string UltimateLabelReadyFormat => ultimateLabelReadyFormat;
        public string UltimateLabelFullText => ultimateLabelFullText;
        public string UltimateLabelReturningFormat => ultimateLabelReturningFormat;
        public bool UltimatePopShown => ultimatePopShown;
        public string UltimatePopFormat => ultimatePopFormat;
        public float UltimatePopSeconds => ultimatePopSeconds;
        public float UltimatePopRiseMetres => ultimatePopRiseMetres;
        public float UltimatePopFontSize => ultimatePopFontSize;
        public string[] SpotSceneNames
        {
            get
            {
                var names = new string[spotSets != null ? spotSets.Length : 0];
                for (int i = 0; i < names.Length; i++)
                    names[i] = spotSets[i] != null ? spotSets[i].sceneName : null;
                return names;
            }
        }
        public PackSpotSet SpotSet(int index) => spotSets[index];

        public float MinimumMissingHealth => minimumMissingHealth;
        public int MaxAttemptsPerVisit => maxAttemptsPerVisit;
        public float PendingWriteSeconds => pendingWriteSeconds;
        public float HealAmount => healAmount;
        public float RespawnSeconds => respawnSeconds;
        public int RespawnMs => Mathf.RoundToInt(respawnSeconds * 1000f);
        public float PickupRadius => pickupRadius;
        public float HostSlackMetres => hostSlackMetres;
        public float RetrySeconds => retrySeconds;
        public Color TakenColour => takenColour;
        public float ReadyGlow => readyGlow;
        public float RespawningBrightness => respawningBrightness;
        public Color PadColour => padColour;
        public float PadThicknessMetres => padThicknessMetres;
        public float PadEdgeWidthMetres => padEdgeWidthMetres;
        public float PadFillAlpha => padFillAlpha;
        public float CrossSizeMetres => crossSizeMetres;
        public float FloatHeightMetres => floatHeightMetres;
        public float BobHeightMetres => bobHeightMetres;
        public float BobCyclesPerSecond => bobCyclesPerSecond;
        public float CrossLeanDegrees => crossLeanDegrees;
        public float SpinDegreesPerSecond => spinDegreesPerSecond;
    }
}
