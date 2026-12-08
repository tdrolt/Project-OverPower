using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Firebob's burn on a player, on every client's copy (built by PlayerStatusEffects): flames that climb their body from round their
    /// feet, bigger, thicker and with a wider glow on the floor at each stack, and one glowing pip on the floor at their feet per stack (1 to 3), read from PlayerStatusEffects.ShownBurnStacks. Shown while the
    /// player is shown, like the stun's arcs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurnStacksView : MonoBehaviour
    {
        public const int MostPips = 3; // the pips drawn; stacks past this still light all three. Not a look number.
        private const int PipSegments = 12;
        private const float PipLift = 0.06f; // just over the floor, so it never flickers into it
        private const float GlowFadeSeconds = 0.4f; // not a look number: the burn's light dies with its last flames

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PlayerStatusEffects source;
        private PhotonView body;
        private ArenaLook look;
        private UiTheme theme;
        private ParticleSystem flames;
        private FireGlow glow;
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

            FireGlow light = FireGlow.Attach(root.transform, look);
            if (light != null)
                light.gameObject.SetActive(false);

            BurnStacksView view = root.AddComponent<BurnStacksView>();
            view.glow = light;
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
                // In front of the body, where the camera sees them, not behind it or under the bars over the head.
                flames.transform.SetPositionAndRotation(transform.position + toCamera * look.burnBodyFront, Quaternion.LookRotation(-toCamera, Vector3.up));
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
                if (glow != null)
                    glow.Douse(GlowFadeSeconds);
                return;
            }

            if (!flames.gameObject.activeSelf)
                flames.gameObject.SetActive(true);
            // The wall's pillars of flame across the front of the body, scaled as a whole (Hierarchy) so the hearts shrink too and
            // grown with each stack; the numbers below are in that scaled fire's own units.
            float growth = 1f + look.burnBodyGrowthPerStack * (stacks - 1);
            float scale = look.burnBodyFlameScale * growth;
            flames.transform.localScale = Vector3.one * scale;
            float across = 2f * look.burnBodyRadius / scale + look.flamePillarWidth * FlameLook.FireFrameWidth;
            int pillars = FlameLook.PillarCount(across, look.flameWallPillarSpacing);
            float rate = look.burnBodyFlamesPerStack * stacks;
            ParticleSystem core = FlameLook.CoreOf(flames);
            if (was <= 0)
            {
                FlameLook.ApplyPillars(flames, across, FlameLook.Colours(theme, LookColours.For(LookFamily.Fire, -1, theme), -1), look,
                                       rate / Mathf.Max(0.01f, pillars * look.flamePillarFlamesPerSecond));
                foreach (ParticleSystem system in flames.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.MainModule main = system.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
            // Another stack: the same fire, wider and thicker, without putting out the flames already burning.
            float span = 0.5f * (across - look.flamePillarWidth * FlameLook.FireFrameWidth);
            foreach (ParticleSystem system in flames.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.ShapeModule shape = system.shape;
                shape.radius = span;
                if (system != flames && system != core)
                    continue;
                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTime = rate;
                FlameLook.Rise(system, look.burnBodyRise / scale, system.main.startLifetime.constantMax);
            }
            if (was <= 0 || !flames.isPlaying)
                flames.Play(true);
            if (glow != null)
                glow.Light(Vector2.one * (2f * look.burnBodyRadius * look.fireGlowReach * growth), LookColours.For(LookFamily.Fire, -1, theme),
                           look, float.PositiveInfinity, GlowFadeSeconds);
        }
    }
}
