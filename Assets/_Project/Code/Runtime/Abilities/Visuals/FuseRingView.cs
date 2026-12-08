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
    /// Firebob's Fuse on every screen: a faint ring at the blast's real reach round his feet, a bright ring growing out to it over the fuse
    /// (FuseRule.RingRadius) and glowing hotter as it closes, and the rising tone everyone hears, following him. Blow ends it with the
    /// blast's flash and fire; Fizzle (he died, or swapped it away) just takes it down. Shown while he is shown; the tone is never hidden.
    /// </summary>
    public sealed class FuseRingView : MonoBehaviour
    {
        private const int Segments = 56; // reads round at the game camera's distance; not a look number
        private const float ReachAlpha = 0.35f;
        private const float FlashFireSeconds = 1.6f; // the flames catch for half a second, then burn out
        private const float FlashFireDensity = 2f;
        private const float FlashFireShare = 0.6f; // the fire of the blast covers this share of its radius

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color fire;
        private float radius;
        private float fuseSeconds;
        private float startedAt;
        private LineRenderer reach;
        private LineRenderer growing;
        private MaterialPropertyBlock block;
        private GameObject tone;

        public static FuseRingView Begin(Transform caster, PhotonView casterView, UiTheme theme, int team, float radius, float fuseSeconds,
                                         float secondsLate, float feetBelowRoot)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Fuse Ring");
            root.transform.SetParent(caster, false);
            root.transform.localPosition = new Vector3(0f, -feetBelowRoot + 0.06f, 0f);
            FuseRingView view = root.AddComponent<FuseRingView>();
            view.look = look;
            view.fire = LookColours.For(LookFamily.Fire, team, theme);
            view.radius = radius;
            view.fuseSeconds = fuseSeconds;
            view.startedAt = Time.time - secondsLate;
            view.block = new MaterialPropertyBlock();
            view.reach = view.Line("Reach", look.fuseRingWidth * 0.5f);
            view.growing = view.Line("Growing", look.fuseRingWidth);
            VisualTint.FillFlatCircle(view.reach, radius, Segments);
            view.Tint(view.reach, VisualTint.WithAlpha(view.fire, ReachAlpha));
            VisibleWhenSeen.AttachToCaster(root, casterView);

            if (look.fuseToneSound != null && AudioManager.Instance != null && AudioManager.Instance.AudioPrefab != null)
            {
                view.tone = Instantiate(AudioManager.Instance.AudioPrefab, caster);
                view.tone.transform.localPosition = Vector3.zero;
                AudioSource source = view.tone.GetComponent<AudioSource>();
                source.clip = look.fuseToneSound;
                source.time = Mathf.Min(Mathf.Max(0f, secondsLate), Mathf.Max(0f, look.fuseToneSound.length - 0.01f));
                source.Play();
            }
            view.LateUpdate();
            return view;
        }

        private LineRenderer Line(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.TransformZ;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void Tint(LineRenderer line, Color colour)
        {
            VisualTint.SetLineColor(line, Color.white);
            block.SetColor(BaseColorId, colour);
            line.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            // Flat on the floor whichever way he faces.
            transform.rotation = Quaternion.identity;
            float elapsed = Time.time - startedAt;
            float share = fuseSeconds > 0f ? Mathf.Clamp01(elapsed / fuseSeconds) : 1f;
            VisualTint.FillFlatCircle(growing, Mathf.Max(0.05f, FuseRule.RingRadius(elapsed, fuseSeconds, radius)), Segments);
            Tint(growing, TowerLookRules.GlowKeepingHue(fire, Mathf.Lerp(1f, look.fuseRingGlow, share)));
        }

        /// <summary>The blast: the ring and tone go, a flash ring races out to the reach and a burst of fire stands at its middle.</summary>
        public void Blow(Vector3 at, UiTheme theme, int abilityId, int team)
        {
            Vector3 floor = at;
            if (GroundSnap.TryFindGroundY(at + Vector3.up, out float y))
                floor.y = y;
            FirePatch.Take(theme, abilityId, team, floor, Vector3.right, radius * FlashFireShare, 0f, FlashFireDensity, FlashFireSeconds);
            FuseFlash.Begin(floor, look, fire, radius);
            if (look.fuseBlastSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.fuseBlastSound, floor);
            Fizzle();
        }

        public void Fizzle()
        {
            if (tone != null)
                Destroy(tone);
            Destroy(gameObject);
        }
    }
}
