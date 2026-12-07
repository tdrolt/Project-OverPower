using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Short electric sparks on the floor round a Grounded player's feet, on every client's copy (built by PlayerStatusEffects),
    /// shown while PlayerStatusEffects.ShowsGrounded; a clamp sound when they start. Low and flat on purpose, apart from the stun's
    /// arcs round the body. The shape comes from the server clock (StunArcsRule), so everyone sees the same sparks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundedSparksView : MonoBehaviour
    {
        public const string SparksChildName = "Sparks";
        private const int PointsPerSpark = 6; // enough for a zig-zag; not a look number
        // The sparks' shape: jagged, each a short run round the feet (degrees). Shape, not size: size and glow are in the Arena Look.
        private const float SparkJitter = 0.35f;
        private const float ShortestSparkDegrees = 55f;
        private const float LongestSparkDegrees = 100f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PlayerStatusEffects source;
        private PhotonView body;
        private ArenaLook look;
        private GameObject sparks;
        private LineRenderer[] lines;
        private VisibleWhenSeen gate;
        private int shapedSeed;
        private bool shaped;

        /// <summary>Builds the hidden sparks under <paramref name="parent"/> at its feet (<paramref name="feetBelowRoot"/> under the
        /// root), or returns null (with a warning) when the theme has no Arena Look with FX Alpha.</summary>
        public static GroundedSparksView TryCreate(Transform parent, PlayerStatusEffects source, PhotonView body, UiTheme theme, float feetBelowRoot)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
            {
                Debug.LogWarning($"[GroundedSparksView] {parent.name}: no UiTheme Arena Look with FX Alpha - this player shows no Grounded sparks.");
                return null;
            }

            var root = new GameObject("Grounded Sparks");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -feetBelowRoot + look.groundedSparkHeight, 0f);
            var sparks = new GameObject(SparksChildName);
            sparks.transform.SetParent(root.transform, false);
            sparks.SetActive(false);

            Color colour = LookColours.For(LookFamily.ElectricBlue, -1, theme);
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, TowerLookRules.GlowKeepingHue(colour, look.groundedSparkGlow));
            var lines = new LineRenderer[look.groundedSparkCount];
            for (int i = 0; i < lines.Length; i++)
            {
                var spark = new GameObject("Spark " + i);
                spark.transform.SetParent(sparks.transform, false);
                LineRenderer line = spark.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.sharedMaterial = look.fxAlpha;
                line.positionCount = PointsPerSpark;
                line.widthMultiplier = look.groundedSparkWidth;
                line.alignment = LineAlignment.View;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                VisualTint.SetLineColor(line, Color.white);
                line.SetPropertyBlock(block);
                lines[i] = line;
            }

            GroundedSparksView view = root.AddComponent<GroundedSparksView>();
            view.source = source;
            view.body = body;
            view.look = look;
            view.sparks = sparks;
            view.lines = lines;
            view.gate = VisibleWhenSeen.AttachToCaster(root, body);
            return view;
        }

        private void LateUpdate()
        {
            if (source == null)
                return;

            if (source.ShowsGrounded)
            {
                // Null when this player was built before the local sight existed (a late join); asked again so it never shows ungated.
                if (gate == null)
                    gate = VisibleWhenSeen.AttachToCaster(gameObject, body);
                if (!sparks.activeSelf)
                {
                    sparks.SetActive(true);
                    bool seen = gate == null || gate.Shown;
                    if (seen && look.groundedSound != null && AudioManager.Instance != null)
                        AudioManager.Instance.Play3D(look.groundedSound, transform.position);
                }
                Reshape();
            }
            else if (sparks.activeSelf)
            {
                sparks.SetActive(false);
                shaped = false;
            }
        }

        private void Reshape()
        {
            int actor = body != null ? body.OwnerActorNr : 0;
            int seed = StunArcsRule.Seed(PhotonNetwork.ServerTimestamp, actor + 7919, look.groundedSparkRate);
            if (shaped && seed == shapedSeed)
                return;
            shaped = true;
            shapedSeed = seed;
            for (int i = 0; i < lines.Length; i++)
                for (int k = 0; k < PointsPerSpark; k++)
                    lines[i].SetPosition(k, StunArcsRule.ArcPoint(seed, i, k, PointsPerSpark, look.groundedSparkRadius,
                        look.groundedSparkHeight, SparkJitter, ShortestSparkDegrees, LongestSparkDegrees));
        }
    }
}
