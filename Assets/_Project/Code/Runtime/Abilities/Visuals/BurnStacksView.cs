using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Firebob's burn on a player, on every client's copy (built by PlayerStatusEffects): flames round their feet that grow with each
    /// stack, and one glowing pip on the floor at their feet per stack (1 to 3), read from PlayerStatusEffects.ShownBurnStacks. Shown while the
    /// player is shown, like the stun's arcs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurnStacksView : MonoBehaviour
    {
        public const int MostPips = 3; // the pips drawn; stacks past this still light all three. Not a look number.
        private const int PipSegments = 12;
        private const float PipLift = 0.06f; // just over the floor, so it never flickers into it

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PlayerStatusEffects source;
        private PhotonView body;
        private ArenaLook look;
        private UiTheme theme;
        private ParticleSystem flames;
        private Transform pipRow;
        private LineRenderer[] pips;
        private VisibleWhenSeen gate;
        private int shownStacks = -1;

        public static BurnStacksView TryCreate(Transform parent, PlayerStatusEffects source, PhotonView body, UiTheme theme,
                                               float feetBelowRoot)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.firebobFlames == null || look.fxAlpha == null)
                return null; // an old scene without Firebob's look: nobody can burn from him there

            var root = new GameObject("Burn Stacks");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -feetBelowRoot, 0f);

            ParticleSystem flames = Instantiate(look.firebobFlames, root.transform, false);
            flames.name = "Burning";
            flames.transform.localPosition = Vector3.zero;
            flames.gameObject.SetActive(false);

            var row = new GameObject("Pips").transform;
            row.SetParent(root.transform, false);
            row.localPosition = new Vector3(0f, PipLift, 0f);
            Color glow = TowerLookRules.GlowKeepingHue(LookColours.For(LookFamily.Fire, -1, theme), look.burnPipGlow);
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, glow);
            var pips = new LineRenderer[MostPips];
            for (int i = 0; i < MostPips; i++)
            {
                var pip = new GameObject("Pip " + i);
                pip.transform.SetParent(row, false);
                pip.transform.localPosition = new Vector3((i - (MostPips - 1) * 0.5f) * look.burnPipSpacing, 0f, 0f);
                pip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                LineRenderer line = pip.AddComponent<LineRenderer>();
                line.sharedMaterial = look.fxAlpha;
                line.alignment = LineAlignment.TransformZ;
                // A ring as thick as half its width reads as a filled dot from above.
                line.widthMultiplier = look.burnPipSize * 0.5f;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                VisualTint.FillFlatCircle(line, look.burnPipSize * 0.25f, PipSegments);
                VisualTint.SetLineColor(line, Color.white);
                line.SetPropertyBlock(block);
                pip.SetActive(false);
                pips[i] = line;
            }

            BurnStacksView view = root.AddComponent<BurnStacksView>();
            view.source = source;
            view.body = body;
            view.look = look;
            view.theme = theme;
            view.flames = flames;
            view.pipRow = row;
            view.pips = pips;
            view.gate = VisibleWhenSeen.AttachToCaster(root, body);
            return view;
        }

        private void LateUpdate()
        {
            if (source == null)
                return;

            int stacks = source.ShownBurnStacks;
            if (stacks != shownStacks)
                Show(stacks);
            if (stacks > 0)
            {
                // Null when this player was built before the local sight existed (a late join); asked again so it never shows ungated.
                if (gate == null)
                    gate = VisibleWhenSeen.AttachToCaster(gameObject, body);
                // The pips lie on the floor in front of the feet toward the camera, in a row across the screen, whichever way the
                // player faces: clear of the name and bars over the head.
                Camera view = Camera.main;
                Vector3 toCamera = view != null ? -view.transform.forward : Vector3.back;
                toCamera.y = 0f;
                toCamera = toCamera.sqrMagnitude > 0.0001f ? toCamera.normalized : Vector3.back;
                pipRow.SetPositionAndRotation(transform.position + toCamera * look.burnPipOffset + Vector3.up * PipLift,
                                              Quaternion.LookRotation(-toCamera, Vector3.up));
            }
        }

        private void Show(int stacks)
        {
            int was = shownStacks;
            shownStacks = stacks;
            for (int i = 0; i < pips.Length; i++)
                pips[i].gameObject.SetActive(i < stacks);

            if (stacks <= 0)
            {
                flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }

            if (!flames.gameObject.activeSelf)
                flames.gameObject.SetActive(true);
            FlameLook.ApplyPatch(flames, look.burnBodyRadius, FlameLook.Colours(theme, LookColours.For(LookFamily.Fire, -1, theme), -1), look, 1f);
            // The burning ground's flames, shrunk to a body and grown with each stack: scaled as a whole (Hierarchy) so the hearts shrink too.
            float scale = look.burnBodyFlameScale * (1f + look.burnBodyGrowthPerStack * (stacks - 1));
            flames.transform.localScale = Vector3.one * scale;
            ParticleSystem core = FlameLook.CoreOf(flames);
            foreach (ParticleSystem system in flames.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                if (system != flames && system != core)
                    continue; // the embers keep the burning ground's own rate
                ParticleSystem.ShapeModule shape = system.shape;
                shape.radius = look.burnBodyRadius / scale;
                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTime = look.burnBodyFlamesPerStack * stacks;
            }
            if (was <= 0 || !flames.isPlaying)
                flames.Play(true);
        }
    }
}
