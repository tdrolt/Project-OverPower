using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// What Heal Herbert's Dome looks like: a clear hologram half-bubble (the respawn bubble's glass, more see-through) with a
    /// bright ring on the floor along its wall, both in the owner's team colour. On landing it grows out of its centre while the
    /// shove runs, with a shockwave ring and a thump; a moment before its life ends it swells, fades and pops. Every client times
    /// the pop from the dome's own age, so it never waits for the network destroy. Visual only; the wall and the slow are DomeShell's.
    /// Never hidden in the fog: like Cover it is a wall everyone has to see to walk round.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DomeView : MonoBehaviour, IDeployableView
    {
        public const string BubbleName = "Dome Bubble VFX (cosmetic only)";
        public const string RingName = "Dome Floor Ring VFX (cosmetic only)";

        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int RimId = Shader.PropertyToID("_Rim");
        private static readonly int ScanDensityId = Shader.PropertyToID("_ScanDensity");

        // Not look numbers: a half-sphere smooth at any zoom, the ring as round, and a lift off the floor's own surface.
        private const int Segments = 48;
        private const int Rings = 12;
        private const float FloorLift = 0.04f;

        [SerializeField, Tooltip("Team colours and the Arena Look (its Dome numbers and sounds) - Assets/_Project/Design/Settings/UiTheme.asset.")]
        private UiTheme theme;

        [SerializeField, Tooltip("Which row of the Arena Look table colours this dome: the Dome ability's id.")]
        private int abilityId = 31;

        [SerializeField, Tooltip("The shockwave ring that snaps out where the dome lands: Assets/_Project/Design/Weapons/Projectiles/Splash Shell.prefab, the rocket blast's own.")]
        private SplashShell landingShell;

        private static Mesh halfSphere;

        private DomeShell dome;
        private ArenaLook look;
        private Transform bubble;
        private Material glass;
        private LineRenderer ring;
        private Color ringColour;
        private float age;
        private float growSeconds;
        private float popAt;
        private bool popped;

        public void OnDeployablePlaced(NetworkedDeployable deployable)
        {
            dome = deployable as DomeShell;
            look = theme != null ? theme.arenaLook : null;
            if (dome == null || look == null || look.hologram == null || look.fxAlpha == null)
            {
                Debug.LogError($"[DomeView] {name}: needs a DomeShell, the UiTheme with its Arena Look, hologram and Fx Alpha - nothing drawn.");
                return;
            }

            Color team = LookColours.ForAbility(theme, abilityId, deployable.OwnerTeam, LookFamily.Team);
            BuildBubble(team, deployable.OwnerActor);
            BuildRing(team);

            growSeconds = dome.LandedHere ? dome.WallUpSeconds : 0f;
            age = dome.LandedHere ? 0f : growSeconds;
            popAt = dome.LifetimeSeconds > 0f ? Mathf.Max(0f, dome.LifetimeSeconds - (float)dome.Age - look.domePopSeconds) : float.PositiveInfinity;

            if (dome.LandedHere)
            {
                SplashShell.Spawn(landingShell, transform.position + Vector3.up * FloorLift, dome.Radius, team, look.domeLandRingWidth);
                if (look.domeLandSound != null && AudioManager.Instance != null)
                    AudioManager.Instance.Play3D(look.domeLandSound, transform.position);
            }
            Apply();
        }

        private void OnDestroy()
        {
            if (glass != null)
                Destroy(glass);
        }

        private void Update()
        {
            if (dome == null || bubble == null)
                return;
            age += Time.deltaTime;
            popAt -= Time.deltaTime;
            if (popAt <= 0f && !popped)
            {
                popped = true;
                if (look.domePopSound != null && AudioManager.Instance != null)
                    AudioManager.Instance.Play3D(look.domePopSound, transform.position);
            }
            Apply();
        }

        /// <summary>Size and brightness for this moment: growing out of the centre while the shove runs, full while it stands,
        /// swelling and fading while it pops.</summary>
        private void Apply()
        {
            float grow = growSeconds > 0f ? Mathf.Clamp01(age / growSeconds) : 1f;
            float scale = 1f - (1f - grow) * (1f - grow); // eases out: fast at first, settling on the wall
            float brightness = DomeRule.BlinkBrightness(popAt + look.domePopSeconds, dome.LifetimeSeconds, look.domeBlinkShare, age,
                                                        look.domeBlinkPerSecond, look.domeBlinkLow);
            if (popped || popAt <= 0f)
            {
                float t = Mathf.Clamp01(-popAt / Mathf.Max(0.01f, look.domePopSeconds));
                scale *= 1f + look.domePopGrowth * t;
                brightness = 1f - t * t;
            }

            bubble.localScale = Vector3.one * (dome.Radius * scale);
            glass.SetFloat(IntensityId, look.domeIntensity * brightness);
            ring.transform.localScale = Vector3.one * scale;
            VisualTint.SetLineColor(ring, VisualTint.WithAlpha(ringColour, look.domeRingAlpha * brightness));
        }

        private void BuildBubble(Color team, int seed)
        {
            var go = new GameObject(BubbleName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = HalfSphere();
            var renderer = go.AddComponent<MeshRenderer>();
            glass = new Material(look.hologram) { name = "Dome Glass (instance)" };
            RespawnBubbleLook.Dress(glass, look, team, seed);
            glass.SetFloat(RimId, look.domeRim);
            glass.SetFloat(ScanDensityId, look.domeScanDensity);
            renderer.sharedMaterial = glass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            bubble = go.transform;
        }

        private void BuildRing(Color team)
        {
            var go = new GameObject(RingName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * FloorLift;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring = go.AddComponent<LineRenderer>();
            ring.sharedMaterial = look.fxAlpha;
            ring.alignment = LineAlignment.TransformZ; // turned 90 degrees on X, the band lies flat (VisualTint.FillFlatCircle)
            ring.numCornerVertices = 0;
            ring.numCapVertices = 0;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.widthMultiplier = look.domeRingWidth;
            VisualTint.FillFlatCircle(ring, dome.Radius, Segments); // on the wall line itself
            ringColour = team;
        }

        /// <summary>A unit half-sphere, open at the floor, normals outward; shared by every dome.</summary>
        private static Mesh HalfSphere()
        {
            if (halfSphere != null)
                return halfSphere;
            var vertices = new Vector3[(Rings + 1) * (Segments + 1)];
            var triangles = new int[Rings * Segments * 6];
            for (int r = 0; r <= Rings; r++)
            {
                float lat = r * 0.5f * Mathf.PI / Rings; // 0 at the floor, up to the top
                for (int s = 0; s <= Segments; s++)
                {
                    float lon = s * 2f * Mathf.PI / Segments;
                    vertices[r * (Segments + 1) + s] = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                }
            }
            int t = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Segments; s++)
                {
                    int a = r * (Segments + 1) + s, b = a + 1, c = a + Segments + 1, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            halfSphere = new Mesh { name = "Dome Half Sphere", hideFlags = HideFlags.DontSave, vertices = vertices, triangles = triangles };
            halfSphere.normals = vertices; // a unit sphere's normal is its own position
            halfSphere.RecalculateBounds();
            return halfSphere;
        }
    }
}
