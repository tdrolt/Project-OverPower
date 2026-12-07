using Overpower.Arena;
using Overpower.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>The flash ring of the blast: out to the reach over the Arena Look's Fuse Blast Seconds, fading as it goes.</summary>
    public sealed class FuseFlash : MonoBehaviour
    {
        private LineRenderer line;
        private MaterialPropertyBlock flashBlock;
        private Color colour;
        private float radius;
        private float seconds;
        private float startedAt;
        private float glow;

        public static void Begin(Vector3 at, ArenaLook look, Color colour, float radius)
        {
            var go = new GameObject("Fuse Blast");
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.08f, Quaternion.Euler(90f, 0f, 0f));
            FuseFlash flash = go.AddComponent<FuseFlash>();
            flash.line = go.AddComponent<LineRenderer>();
            flash.line.sharedMaterial = look.fxAlpha;
            flash.line.alignment = LineAlignment.TransformZ;
            flash.line.widthMultiplier = look.fuseRingWidth * 3f;
            flash.line.shadowCastingMode = ShadowCastingMode.Off;
            flash.line.receiveShadows = false;
            VisualTint.SetLineColor(flash.line, Color.white);
            flash.flashBlock = new MaterialPropertyBlock();
            flash.colour = colour;
            flash.radius = radius;
            flash.seconds = look.fuseBlastSeconds;
            flash.glow = look.fuseRingGlow * 1.5f;
            flash.startedAt = Time.time;
            VisibleWhenSeen gate = go.AddComponent<VisibleWhenSeen>();
            gate.SetSeenRadius(radius, true);
            flash.Update();
        }

        private void Update()
        {
            float share = Mathf.Clamp01((Time.time - startedAt) / seconds);
            if (share >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            VisualTint.FillFlatCircle(line, Mathf.Max(0.05f, radius * Mathf.Sqrt(share)), FuseRingSegments);
            Color c = TowerLookRules.GlowKeepingHue(colour, Mathf.Lerp(glow, 1f, share));
            c.a = 1f - share;
            flashBlock.SetColor(BaseColorId, c);
            line.SetPropertyBlock(flashBlock);
        }

        private const int FuseRingSegments = 56;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    }
}
