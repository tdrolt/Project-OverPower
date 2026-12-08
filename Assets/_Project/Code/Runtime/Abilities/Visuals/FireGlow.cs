using Overpower.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The soft light a fire throws on the floor round itself: one flat quad of the Arena Look's Fire Glow Material (added light) under
    /// the flames, sized to the fire (an ellipse for a wall), in the fire's colour, catching as the fire lights, wavering while it burns
    /// and dying with it. A child of the fire, so it is pooled, moved and hidden (VisibleWhenSeen) with it.
    /// </summary>
    public sealed class FireGlow : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static Mesh quad;

        // Not look numbers: how fast the glow catches and how fast it wavers.
        private const float CatchSeconds = 0.3f;
        private const float WaverPerSecond = 5f;
        private const float Lift = 0.03f; // just over the floor, so it never flickers into it

        private MeshRenderer drawn;
        private MaterialPropertyBlock block;
        private Color colour;
        private float strength;
        private float flicker;
        private float litAt;
        private float dimFrom = float.PositiveInfinity;
        private float outAt = float.PositiveInfinity;
        private float seed;

        /// <summary>A glow under <paramref name="parent"/>, or null without the Arena Look's Fire Glow Material.</summary>
        public static FireGlow Attach(Transform parent, ArenaLook look)
        {
            if (look == null || look.fireGlowMaterial == null)
                return null;
            var go = new GameObject("Fire Glow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            FireGlow glow = go.AddComponent<FireGlow>();
            glow.drawn = go.AddComponent<MeshRenderer>();
            glow.drawn.sharedMaterial = look.fireGlowMaterial;
            glow.drawn.shadowCastingMode = ShadowCastingMode.Off;
            glow.drawn.receiveShadows = false;
            glow.drawn.lightProbeUsage = LightProbeUsage.Off;
            glow.drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            glow.block = new MaterialPropertyBlock();
            glow.seed = Random.value * 100f;
            return glow;
        }

        /// <summary>Lights it <paramref name="size"/> across (x along the fire's local X, y along its Z) in <paramref name="fire"/>'s colour,
        /// burning until <paramref name="dimAt"/> and out <paramref name="fadeSeconds"/> after.</summary>
        public void Light(Vector2 size, Color fire, ArenaLook look, float dimAt, float fadeSeconds)
        {
            Resize(size);
            colour = fire;
            strength = look.fireGlowStrength;
            flicker = look.fireGlowFlicker;
            litAt = Time.time;
            dimFrom = dimAt;
            outAt = dimAt + Mathf.Max(0.05f, fadeSeconds);
            gameObject.SetActive(true);
            Paint();
        }

        public void Resize(Vector2 size) => transform.localScale = new Vector3(Mathf.Max(0.01f, size.x), 1f, Mathf.Max(0.01f, size.y));

        /// <summary>Dims it from now over <paramref name="fadeSeconds"/>.</summary>
        public void Douse(float fadeSeconds)
        {
            if (Time.time >= dimFrom)
                return;
            dimFrom = Time.time;
            outAt = dimFrom + Mathf.Max(0.05f, fadeSeconds);
        }

        private void LateUpdate() => Paint();

        private void Paint()
        {
            float now = Time.time;
            float dying = now > dimFrom ? Mathf.Clamp01((now - dimFrom) / Mathf.Max(0.01f, outAt - dimFrom)) : 0f;
            float shown = Mathf.Clamp01((now - litAt) / CatchSeconds) * (1f - dying);
            float waver = 1f + flicker * 2f * (Mathf.PerlinNoise(now * WaverPerSecond, seed) - 0.5f);
            float light = Mathf.Max(0f, strength * shown * waver);
            block.SetColor(BaseColorId, new Color(colour.r * light, colour.g * light, colour.b * light, 1f));
            drawn.SetPropertyBlock(block);
        }

        // A flat 1 x 1 quad on the floor, facing up, with white vertex colours (the particle shader multiplies by them).
        private static Mesh Quad()
        {
            if (quad != null)
                return quad;
            quad = new Mesh { name = "Fire Glow Quad" };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();
            return quad;
        }
    }
}
