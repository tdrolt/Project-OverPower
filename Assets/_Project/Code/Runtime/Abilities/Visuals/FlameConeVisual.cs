using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// The flamethrower's cone: flames jetting from the gun (the Flame Tongues child, laid out by FlameLook) and a faint flat fan on the
    /// floor over exactly ConeFilter.IsWithinCone's shape, with an aiming outline. Visual only; Place runs every physics step, allocating nothing.
    /// TRAPS: the fan needs Flame Cone.mat (Particles/Unlit), since URP/Unlit (Glass.mat, shared by mine, portal and fence) ignores vertex
    /// colours; a flat fill in the fire's colour vanishes into the ground, so Core Colour lifts the tip to the fire's paler heart; one outer vertex
    /// ring makes the radial fade a step, so Radial Rings gives it real vertices.
    /// </summary>
    public sealed class FlameConeVisual : MonoBehaviour
    {
        public const string TonguesChildName = "Flame Tongues";

        [SerializeField, Tooltip("The filled fan: a MeshFilter whose mesh and per-vertex colour are generated here, " +
                 "drawn with Flame Cone.mat (Particles/Unlit - plain Unlit never shows a mesh's vertex colours).")]
        private MeshFilter fan;

        [SerializeField, Tooltip("The flames and embers that jet from the gun (a child particle system; the flames draw as flickering " +
                 "fire with the Arena Look's Flame Jet Material, their hearts (the Flame Core child) with its Flame Core Material, the " +
                 "embers with its Fx Additive). They leave from the gun's muzzle every " +
                 "physics step and stream level over the real Cone Range and Cone Angle; how many, how wide, how fast they slow, how far they " +
                 "fly and rise, and their colours come from the Arena Look and the UiTheme. Authored here: one life for every flame (the " +
                 "longest Start Lifetime) and the smallest flame's share of the biggest (Start Size).")]
        private ParticleSystem tongues;
        private FireGlow glow;

        [SerializeField, Tooltip("The faint aiming outline at the true range and angle. Its opacity for the CASTER's " +
                 "own screen is Edge Opacity below; for everyone else it is Non-Caster Edge Opacity.")]
        private LineRenderer edge;

        [SerializeField, Range(0f, 1f), Tooltip("Alpha at the fan's tip, under the caster - the brightest the flame " +
                 "ever gets. About 0.45: low enough that the caster and anyone standing in the flame " +
                 "stay visible. Core Colour and Radial Rings/Hold Fraction below do most of the work of reading " +
                 "against the floor - this is a secondary knob, not the primary fix.")]
        private float tipAlpha = 0.45f;

        [SerializeField, Tooltip("Colour at the very tip, under the caster: the fire's hot yellow-orange heart, paler than the orange " +
                 "team's owned ground (a real flame also reads hottest and palest at its base). Blends toward the orange-red fire colour " +
                 "of the look table across the fan, fading to nothing. Alpha on this field is unused - Tip Alpha above is the " +
                 "only opacity control.")]
        private Color coreColor = new Color(1f, 0.7f, 0.33f, 1f);

        [SerializeField, Range(1, 12), Tooltip("Concentric rings beyond the tip the fan's radial fade is built from: with only 1 (the tip and a " +
                 "single outer arc, no vertex between them), Radial Hold Fraction had no vertex to hold ANY value at " +
                 "- the fade collapsed to one bright point under the caster's feet and zero everywhere else. More " +
                 "rings make the hold-then-fall-off below read as a real curve instead of a straight line to zero, " +
                 "and let the side fade finally have an effect.")]
        private int radialRings = 6;

        [SerializeField, Range(0f, 1f), Tooltip("Fraction of Cone Range, measured from the tip, that keeps the fan " +
                 "at full Tip Alpha before the fade even starts. The remaining stretch (this fraction to the full " +
                 "range) fades linearly to 0, so the flame holds a readable brightness through the near and middle " +
                 "of the cone and only tapers off near the true edge, rather than fading in a straight line from the " +
                 "tip (A3: 'fades toward the far edge', not from it).")]
        private float radialHoldFraction = 0.55f;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the aiming outline on the CASTER's own screen.")]
        private float edgeOpacity = 0.9f;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the SAME aiming outline on everyone ELSE's screen. It started at 0 (casters only) and is " +
                 "now 0.35 - clearly under Edge Opacity's 0.9 above, so the caster's own line still reads as THEIR " +
                 "aid, but enough for an enemy to read the cone's true boundary instead of only the soft fill.")]
        private float nonCasterEdgeOpacity = 0.35f;

        [SerializeField, Tooltip("Straight pieces the arc is made of. 24 keeps the drawn edge within 1 cm of the real " +
                 "arc at 7 m.")]
        private int arcSegments = 24;

        [SerializeField, Tooltip("Metres above the floor, so the fan doesn't flicker into the ground.")]
        private float heightAboveGround = 0.05f;

        [SerializeField, Range(0f, 1f), Tooltip("How far the flicker dips below Tip Alpha at its darkest point - 0 " +
                 "turns the flicker off, 1 lets it fade all the way to invisible. Kept small so it reads as a live " +
                 "flame, never a strobe.")]
        private float flickerDepth = 0.25f;

        [SerializeField, Tooltip("How many times a second the flicker recomputes the fan's vertex colours (about 15 at most), clamped " +
                 "to at least 1 - the throttle exists specifically so several simultaneous sprays stay cheap, and " +
                 "letting this reach 0 would flip that into recolouring every single frame instead of turning the " +
                 "flicker off. Set Flicker Depth to 0 to turn the flicker off instead; the mesh shape never changes " +
                 "for this update - only alpha - and the same arrays are reused every time, so a spray never " +
                 "allocates.")]
        private float flickerUpdatesPerSecond = 15f;

        private Mesh mesh;
        private Vector3[] vertices;
        private int[] triangles;
        private Color32[] colors;
        private Color32[] baseRgb;
        private float[] baseAlpha;
        private float builtRange = -1f;
        private float builtAngle = -1f;
        private Color builtColor = Color.clear;
        private float nextFlickerTime;
        private MaterialPropertyBlock block;
        private float fanStrength = 1f;
        private ArenaLook look;
        private ParticleSystem[] jetSystems;

        private void OnValidate()
        {
            // See Flicker Updates Per Second's own tooltip: 0 here would mean "recolour every frame", not "off".
            flickerUpdatesPerSecond = Mathf.Max(1f, flickerUpdatesPerSecond);
            radialRings = Mathf.Max(1, radialRings);
        }

        /// <summary>Sizes the cone to the ability's real numbers and colours it. Cheap when nothing changed.
        /// <paramref name="outline"/> colours the aiming outline (the caster's team accent); <paramref name="isCasterView"/> picks Edge Opacity vs.
        /// Non-Caster Edge Opacity for it.</summary>
        public void Configure(float range, float fullAngleDegrees, Color color, Color outline, bool isCasterView)
        {
            if (range != builtRange || fullAngleDegrees != builtAngle || color != builtColor)
                Rebuild(range, fullAngleDegrees, color);

            if (block == null)
                block = new MaterialPropertyBlock();
            // Opaque white on purpose: Core Colour-to-Colour and every fade live entirely in the mesh's vertex colours
            // (the channel Particles/Unlit multiplies per vertex); _BaseColor would re-tint the hue and wash out the pale tip.
            VisualTint.SetMeshColor(fan != null ? fan.GetComponent<Renderer>() : null, block, Color.white);
            ApplyFlicker(); // immediate recolour for this cast, rather than waiting up to 1 / Flicker Updates Per Second

            if (edge != null)
            {
                float outlineOpacity = isCasterView ? edgeOpacity : nonCasterEdgeOpacity;
                edge.enabled = outlineOpacity > 0f;
                VisualTint.SetLineColor(edge, VisualTint.WithAlpha(outline, outlineOpacity));
            }
        }

        /// <summary>Spreads the flames, their hearts and the embers over the real cone in the theme's fire colours in the hue of
        /// <paramref name="team"/>, the caster's (FlameLook.Colours, the embers' cool end from the Flamethrower's row of the look table), and
        /// dims the fan to the Arena Look's faint marker.</summary>
        public void ConfigureFire(float range, float fullAngleDegrees, UiTheme theme, int abilityId, int team)
        {
            if (theme == null || theme.arenaLook == null)
                return;
            look = theme.arenaLook;
            fanStrength = look.flameFanStrength;
            ApplyFlicker();
            if (tongues == null)
                return;
            jetSystems ??= tongues.GetComponentsInChildren<ParticleSystem>(true);
            FlameLook.FireColours colours = FlameLook.Colours(theme, FlameLook.Edge(theme, abilityId), team);
            FlameLook.Apply(tongues, range, fullAngleDegrees, colours, look);
            LightFloor(range, fullAngleDegrees, colours.Body.Evaluate(0.25f));
        }

        // The light the spray throws on the floor it burns: an oval from the gun to the end of its reach, as wide as the cone gets there.
        private void LightFloor(float range, float fullAngleDegrees, Color fire)
        {
            if (glow == null)
                glow = FireGlow.Attach(transform, look);
            if (glow == null)
                return;
            float across = 2f * range * Mathf.Tan(Mathf.Clamp(fullAngleDegrees * 0.5f, 0f, 80f) * Mathf.Deg2Rad);
            glow.transform.localPosition = new Vector3(0f, glow.transform.localPosition.y, range * 0.5f);
            glow.Light(new Vector2(across * SprayGlowWidth, range * look.fireGlowReach * SprayGlowLength), fire, look, float.PositiveInfinity, 0.2f);
        }

        // Not look numbers: the oval's share of the cone's far width and of its reach, so it stays under the flames.
        private const float SprayGlowWidth = 0.7f;
        private const float SprayGlowLength = 0.6f;

        /// <summary>Tip on the floor under <paramref name="apex"/>, opening along <paramref name="forward"/>'s flat direction; the flames
        /// leave from <paramref name="muzzle"/>, the gun's muzzle.</summary>
        public void Place(Vector3 apex, Vector3 forward, Vector3 muzzle)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return;

            float floor = GroundSnap.TryFindGroundY(apex, out float groundY) ? groundY : apex.y;
            transform.SetPositionAndRotation(new Vector3(apex.x, floor + heightAboveGround, apex.z), Quaternion.LookRotation(forward));
            if (jetSystems != null && builtRange > 0f)
                FlameLook.AimJet(jetSystems, tongues.transform.InverseTransformPoint(muzzle), builtRange, builtAngle, look);
        }

        private void Update()
        {
            // Gated to Flicker Updates Per Second, not every frame - several simultaneous sprays must stay cheap,
            // and Configure already applied one immediate recolour for this cast.
            if (mesh == null || Time.time < nextFlickerTime)
                return;

            ApplyFlicker();
        }

        /// <summary>Recolours the SAME cached Color32[] (never a new array) and pushes it to the mesh. Only alpha flickers;
        /// RGB is the gradient baked in Rebuild, so the hue never strobes. PerlinNoise, not Random.value: deterministic,
        /// allocation-free, and its smooth curve reads as a living flame rather than a strobe.</summary>
        private void ApplyFlicker()
        {
            if (mesh == null || colors == null)
                return;

            // Clamped here too, not just in OnValidate (which never runs in a built Player): 0 must never reach this division.
            float interval = 1f / Mathf.Max(1f, flickerUpdatesPerSecond);
            nextFlickerTime = Time.time + interval;

            float flicker = 1f - flickerDepth * Mathf.PerlinNoise(Time.time * 3f, 0.5f);
            for (int i = 0; i < colors.Length; i++)
            {
                byte a = (byte)Mathf.Clamp(baseAlpha[i] * flicker * fanStrength * 255f, 0f, 255f);
                Color32 rgb = baseRgb[i];
                colors[i] = new Color32(rgb.r, rgb.g, rgb.b, a);
            }
            mesh.colors32 = colors;
        }

        private void Rebuild(float range, float fullAngleDegrees, Color color)
        {
            int slices = Mathf.Max(1, arcSegments);
            int rings = Mathf.Max(1, radialRings);
            int count = AbilityVisualGeometry.FanVertexCount(slices, rings);
            int triCount = slices * (2 * rings - 1);
            if (vertices == null || vertices.Length != count)
            {
                vertices = new Vector3[count];
                triangles = new int[triCount * 3];
                colors = new Color32[count];
                baseRgb = new Color32[count];
                baseAlpha = new float[count];
            }

            for (int i = 0; i < count; i++)
            {
                vertices[i] = AbilityVisualGeometry.FanVertex(i, range, fullAngleDegrees, slices, rings);

                // Full-strength through Radial Hold Fraction of the range, then fading to clear by the far edge, and also
                // fading toward the side edges - all readings of the SAME fan-vertex index AbilityVisualGeometry exposes.
                float radial = AbilityVisualGeometry.FanVertexRangeFraction(i, slices, rings); // 0 at the tip, 1 on the outer arc
                float holdT = Mathf.InverseLerp(radialHoldFraction, 1f, radial); // 0 while radial <= Radial Hold Fraction, ramps to 1 by the outer arc
                float rangeFade = 1f - Mathf.Clamp01(holdT);
                float sideFade = 1f - AbilityVisualGeometry.FanVertexSideFraction(i, slices);
                baseAlpha[i] = tipAlpha * rangeFade * sideFade;

                // Fades from the hot, pale Core Colour at the tip to the ability's Colour on the outer arc - radial only,
                // as a real flame's base runs hottest.
                Color rgb = Color.Lerp(coreColor, color, radial);
                baseRgb[i] = new Color32((byte)(rgb.r * 255f), (byte)(rgb.g * 255f), (byte)(rgb.b * 255f), 255);
            }
            AbilityVisualGeometry.FillFanTriangles(slices, triangles, rings);

            if (mesh == null)
            {
                mesh = new Mesh { name = "Flame Cone (generated)" };
                if (fan != null)
                    fan.sharedMesh = mesh;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (edge != null)
            {
                // The true boundary regardless of how many fill rings exist: the tip plus the OUTERMOST ring, picked back
                // out of the vertex array above.
                int edgeCount = slices + 2;
                int outerStart = 1 + (rings - 1) * (slices + 1);
                edge.useWorldSpace = false;
                edge.loop = true;
                edge.positionCount = edgeCount;
                edge.SetPosition(0, new Vector3(vertices[0].x, vertices[0].z, 0f));
                for (int s = 0; s <= slices; s++)
                {
                    Vector3 v = vertices[outerStart + s];
                    edge.SetPosition(1 + s, new Vector3(v.x, v.z, 0f)); // the flat child's local XY is the floor
                }
            }

            builtRange = range;
            builtAngle = fullAngleDegrees;
            builtColor = color;
            nextFlickerTime = 0f; // force an immediate recolour on the next ApplyFlicker after any rebuild
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
