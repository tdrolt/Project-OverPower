using System.Collections.Generic;
using Overpower.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The flash on a portal pad when a round or a player goes through: a hexagon ring that snaps out to the Arena Look's Pad Flash Scale
    /// and fades over Pad Flash Seconds, with the short warp sound. Pooled: Full Auto through a pad makes many a second. The sound is
    /// heard at most once per Sound Gap at one spot, so a stream of rounds does not stack it.
    /// </summary>
    public sealed class PadFlash : MonoBehaviour
    {
        private const int Sides = 6;
        private const float FloorLift = 0.05f; // above the pad's own lines; not a look number
        private const float SoundGapSeconds = 0.09f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Stack<PadFlash> pool = new Stack<PadFlash>();
        private static float lastSoundAt = -1f;
        private static Vector3 lastSoundSpot;

        private LineRenderer line;
        private MaterialPropertyBlock block;
        private Color colour;
        private float radius;
        private float seconds;
        private float glow;
        private float startedAt;

        /// <summary>One flash at a pad's middle (on its floor), in the colour of whoever went through.</summary>
        public static void Play(Vector3 padCentre, float padRadius, Color colour, ArenaLook look)
        {
            if (look == null || look.fxAlpha == null)
                return;

            // A scene change destroys pooled flashes: skip the dead ones.
            PadFlash flash = null;
            while (flash == null && pool.Count > 0)
                flash = pool.Pop();
            if (flash == null)
                flash = Create(look);
            flash.transform.SetPositionAndRotation(padCentre + Vector3.up * FloorLift, Quaternion.Euler(90f, 30f, 0f));
            flash.colour = colour;
            flash.radius = padRadius * look.padFlashScale;
            flash.seconds = look.padFlashSeconds;
            flash.glow = look.padFlashGlow;
            flash.line.widthMultiplier = look.padChannelRingWidth * 1.5f;
            flash.startedAt = Time.time;
            flash.gameObject.SetActive(true);
            flash.Update();

            bool tooSoon = Time.time - lastSoundAt < SoundGapSeconds && (lastSoundSpot - padCentre).sqrMagnitude < padRadius * padRadius;
            if (!tooSoon && look.padWarpSound != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.Play3D(look.padWarpSound, padCentre);
                lastSoundAt = Time.time;
                lastSoundSpot = padCentre;
            }
        }

        private static PadFlash Create(ArenaLook look)
        {
            var go = new GameObject("Pad Flash");
            PadFlash flash = go.AddComponent<PadFlash>();
            flash.line = go.AddComponent<LineRenderer>();
            flash.line.sharedMaterial = look.fxAlpha;
            flash.line.alignment = LineAlignment.TransformZ;
            flash.line.numCornerVertices = 0;
            flash.line.shadowCastingMode = ShadowCastingMode.Off;
            flash.line.receiveShadows = false;
            VisualTint.SetLineColor(flash.line, Color.white);
            flash.block = new MaterialPropertyBlock();
            return flash;
        }

        private void Update()
        {
            float share = seconds > 0f ? Mathf.Clamp01((Time.time - startedAt) / seconds) : 1f;
            if (share >= 1f)
            {
                gameObject.SetActive(false);
                pool.Push(this);
                return;
            }
            VisualTint.FillFlatCircle(line, Mathf.Max(0.05f, radius * Mathf.Sqrt(share)), Sides);
            Color c = TowerLookRules.GlowKeepingHue(colour, Mathf.Lerp(glow, 1f, share));
            c.a = 1f - share;
            block.SetColor(BaseColorId, c);
            line.SetPropertyBlock(block);
        }
    }
}
