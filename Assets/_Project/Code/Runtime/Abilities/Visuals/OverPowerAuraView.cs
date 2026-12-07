using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The OverPower window on a player, on every client's copy (built by PlayerItems): a bright ring at the feet, two rings rising up a column
    /// of light beams round the body, for the whole window, so an enemy across a zone sees it and can back off. Lines only (WebGL-safe), in the
    /// Item Catalogue's aura colour, shown while the player is shown, like the stun's arcs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverPowerAuraView : MonoBehaviour
    {
        private const int RingSegments = 40;
        private const int Beams = 8;
        private const int RisingRings = 2;
        private const float FloorLift = 0.05f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PlayerItems source;
        private ItemCatalogue catalogue;
        private PhotonView body;
        private VisibleWhenSeen gate;
        private LineRenderer floorRing;
        private LineRenderer[] rising;
        private LineRenderer[] beams;
        private GameObject visuals;
        private bool shown;

        public static OverPowerAuraView TryCreate(Transform parent, PlayerItems source, PhotonView body, UiTheme theme, ItemCatalogue catalogue,
                                                  float feetBelowRoot)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || catalogue == null)
                return null;

            var root = new GameObject("OverPower Aura");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -feetBelowRoot, 0f);
            var visuals = new GameObject("Lines");
            visuals.transform.SetParent(root.transform, false);

            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, catalogue.AuraColour);

            LineRenderer floor = NewLine(visuals.transform, "Floor Ring", look.fxAlpha, block, catalogue.AuraLineWidth * 1.6f, flat: true);
            floor.transform.localPosition = new Vector3(0f, FloorLift, 0f);
            VisualTint.FillFlatCircle(floor, catalogue.AuraRadius, RingSegments);

            var rising = new LineRenderer[RisingRings];
            for (int i = 0; i < RisingRings; i++)
            {
                rising[i] = NewLine(visuals.transform, "Rising Ring " + i, look.fxAlpha, block, catalogue.AuraLineWidth, flat: false);
                VisualTint.FillStandingCircle(rising[i], catalogue.AuraRadius * 0.85f, RingSegments);
            }

            var beams = new LineRenderer[Beams];
            for (int i = 0; i < Beams; i++)
            {
                LineRenderer beam = NewLine(visuals.transform, "Beam " + i, look.fxAlpha, block, catalogue.AuraLineWidth * 0.7f, flat: false);
                beam.useWorldSpace = false;
                beam.positionCount = 2;
                Vector3 foot = AbilityVisualGeometry.CirclePoint(catalogue.AuraRadius * 0.8f, i * 360f / Beams);
                beam.SetPosition(0, foot);
                beam.SetPosition(1, foot + Vector3.up * catalogue.AuraHeight);
                beam.startColor = new Color(1f, 1f, 1f, 0.85f);
                beam.endColor = new Color(1f, 1f, 1f, 0f);
                beams[i] = beam;
            }
            visuals.SetActive(false);

            OverPowerAuraView view = root.AddComponent<OverPowerAuraView>();
            view.source = source;
            view.catalogue = catalogue;
            view.body = body;
            view.visuals = visuals;
            view.floorRing = floor;
            view.rising = rising;
            view.beams = beams;
            view.gate = VisibleWhenSeen.AttachToCaster(root, body);
            return view;
        }

        private static LineRenderer NewLine(Transform parent, string name, Material material, MaterialPropertyBlock block, float width, bool flat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (flat)
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.alignment = flat ? LineAlignment.TransformZ : LineAlignment.View;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            VisualTint.SetLineColor(line, Color.white);
            line.SetPropertyBlock(block);
            return line;
        }

        /// <summary>True while the aura is drawn (the window is open on this copy), for checks.</summary>
        public bool Shown => shown;

        private void LateUpdate()
        {
            if (source == null)
                return;

            bool open = source.WindowShown;
            if (open != shown)
            {
                shown = open;
                visuals.SetActive(open);
                // Null when this player was built before the local sight existed (a late join); asked again so it never shows ungated.
                if (open && gate == null)
                    gate = VisibleWhenSeen.AttachToCaster(gameObject, body);
            }
            if (!open)
                return;

            float t = Time.time * catalogue.AuraPulsesPerSecond;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f);
            floorRing.transform.localScale = Vector3.one * (1f + 0.12f * pulse);
            VisualTint.SetLineColor(floorRing, new Color(1f, 1f, 1f, 0.7f + 0.3f * pulse));
            for (int i = 0; i < rising.Length; i++)
            {
                float phase = Mathf.Repeat(t * 0.6f + i / (float)rising.Length, 1f);
                rising[i].transform.localPosition = Vector3.up * (FloorLift + phase * catalogue.AuraHeight);
                VisualTint.SetLineColor(rising[i], new Color(1f, 1f, 1f, 1f - phase));
            }
            transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
