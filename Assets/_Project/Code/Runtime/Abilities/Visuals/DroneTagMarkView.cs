using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The tag mark over an enemy the controlled drone's dart hit, on his team's screens and the tagged player's own: a bobbing diamond in the pilot's team
    /// colour over their head and a ring at their feet, following them for the tag's seconds, with the scan ping when it lands. Not hidden
    /// by the fog: the tag itself shows them to his team.
    /// </summary>
    public sealed class DroneTagMarkView : MonoBehaviour
    {
        private const int RingSegments = 40;
        private const float FadeInSeconds = 0.15f;
        private const float FadeOutSeconds = 0.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Transform body;
        private Color colour;
        private float startedAt, seconds;
        private LineRenderer diamond, ring;
        private MaterialPropertyBlock block;

        public static DroneTagMarkView Begin(UiTheme theme, int abilityId, int casterTeam, Transform body, float seconds)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || body == null || seconds <= 0f)
                return null;

            var root = new GameObject("Drone Tag Mark");
            root.transform.position = body.position;
            DroneTagMarkView view = root.AddComponent<DroneTagMarkView>();
            view.look = look;
            view.body = body;
            view.seconds = seconds;
            view.startedAt = Time.time;
            view.colour = TowerLookRules.GlowKeepingHue(LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.Team), 2.5f);
            view.block = new MaterialPropertyBlock();

            view.diamond = view.Line("Diamond", look.controlledDroneRingWidth * 0.9f);
            view.diamond.alignment = LineAlignment.View;
            view.diamond.useWorldSpace = false;
            view.diamond.loop = true;
            float half = look.droneTagMarkSize * 0.5f;
            view.diamond.positionCount = 4;
            view.diamond.SetPositions(new[] { new Vector3(0f, half, 0f), new Vector3(half * 0.6f, 0f, 0f), new Vector3(0f, -half, 0f), new Vector3(-half * 0.6f, 0f, 0f) });

            view.ring = view.Line("Ring", look.controlledDroneRingWidth);
            view.ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            view.ring.alignment = LineAlignment.TransformZ;
            VisualTint.FillFlatCircle(view.ring, look.droneTagMarkSize * 0.75f, RingSegments);

            if (look.controlledDroneScanSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.controlledDroneScanSound, body.position);
            view.LateUpdate();
            return view;
        }

        private LineRenderer Line(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void Tint(LineRenderer line, Color tint)
        {
            VisualTint.SetLineColor(line, Color.white);
            block.SetColor(BaseColorId, tint);
            line.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            float elapsed = Time.time - startedAt;
            if (body == null || elapsed >= seconds)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = body.position + Vector3.up * 0.06f;
            float fade = Mathf.Clamp01(elapsed / FadeInSeconds) * Mathf.Clamp01((seconds - elapsed) / FadeOutSeconds);
            float bob = Mathf.Sin(elapsed * 4f) * 0.08f;
            diamond.transform.localPosition = Vector3.up * (look.droneTagMarkHeight + bob);
            Camera view = Camera.main;
            if (view != null)
                diamond.transform.rotation = view.transform.rotation; // faces the camera, or the tilted view squashes it to a sliver
            Tint(diamond, VisualTint.WithAlpha(colour, fade));
            float pop = 1f + 0.35f * (1f - Mathf.Clamp01(elapsed / 0.3f));
            ring.transform.localScale = Vector3.one * pop;
            Tint(ring, VisualTint.WithAlpha(colour, 0.8f * fade));
        }
    }
}
