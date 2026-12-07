using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// A Scout drone on every screen, enemies' included and through the fog (they see the circle from the click, card B6): the circle on
    /// the floor in his team's colour, filling round once over the wait while the little craft drops in above it; then a ping races out
    /// to the edge and the circle glows while it shows the area to his team; at the end it fades and the craft climbs away.
    /// </summary>
    public sealed class ScoutDroneView : MonoBehaviour
    {
        private const int Segments = 64;       // reads round at the game camera's distance; not a look number
        private const int RotorSegments = 12;
        private const float FadeSeconds = 0.35f;
        private const float PingSeconds = 0.35f;
        private const float DropHeight = 6f;   // how far above its hover height the craft appears
        private const float RotorSpinDegrees = 900f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color team;
        private float radius, waitSeconds, visionSeconds, startedAt;
        private bool shared, pinged;
        private LineRenderer circle, fill, ping;
        private Transform craft;
        private LineRenderer[] craftLines;
        private MaterialPropertyBlock block;

        public static ScoutDroneView Begin(Vector3 centre, UiTheme theme, int abilityId, int casterTeam, float radius, float waitSeconds,
                                           float visionSeconds, float secondsLate)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Scout Drone");
            root.transform.position = centre + Vector3.up * 0.07f;
            ScoutDroneView view = root.AddComponent<ScoutDroneView>();
            view.look = look;
            view.team = LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.Team);
            view.radius = radius;
            view.waitSeconds = waitSeconds;
            view.visionSeconds = visionSeconds;
            view.startedAt = Time.time - secondsLate;
            view.shared = TeamSight.Local != null && TeamSight.Local.IsFriendlyTeam(casterTeam);
            view.block = new MaterialPropertyBlock();
            view.circle = view.Line("Circle", root.transform, look.droneRingWidth);
            view.fill = view.Line("Wait", root.transform, look.droneRingWidth * 1.6f);
            view.ping = view.Line("Ping", root.transform, look.droneRingWidth * 2f);
            VisualTint.FillFlatCircle(view.circle, radius, Segments);
            view.BuildCraft();

            if (look.droneDeploySound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.droneDeploySound, centre);
            view.LateUpdate();
            return view;
        }

        private LineRenderer Line(string name, Transform parent, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.TransformZ;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        // A flat little quad-rotor seen from above: a body ring and four rotor rings on short arms.
        private void BuildCraft()
        {
            craft = new GameObject("Craft").transform;
            craft.SetParent(transform, false);
            float size = look.droneSize;
            craftLines = new LineRenderer[6];
            craftLines[0] = Line("Body", craft, look.droneRingWidth * 0.8f);
            VisualTint.FillFlatCircle(craftLines[0], size * 0.22f, RotorSegments);
            craftLines[1] = Line("Arms", craft, look.droneRingWidth * 0.5f);
            craftLines[1].useWorldSpace = false;
            craftLines[1].loop = false;
            craftLines[1].positionCount = 5;
            float arm = size * 0.5f;
            craftLines[1].SetPositions(new[]
            {
                new Vector3(-arm, -arm, 0f), new Vector3(arm, arm, 0f), Vector3.zero, new Vector3(-arm, arm, 0f), new Vector3(arm, -arm, 0f)
            });
            for (int i = 0; i < 4; i++)
            {
                LineRenderer rotor = Line("Rotor " + i, craft, look.droneRingWidth * 0.5f);
                rotor.transform.localPosition = new Vector3(i < 2 ? -arm : arm, 0f, i % 2 == 0 ? -arm : arm);
                VisualTint.FillFlatCircle(rotor, size * 0.2f, RotorSegments);
                craftLines[2 + i] = rotor;
            }
        }

        private void Tint(LineRenderer line, Color colour)
        {
            VisualTint.SetLineColor(line, Color.white);
            block.SetColor(BaseColorId, colour);
            line.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            float elapsed = Time.time - startedAt;
            DronePhase phase = ScoutDroneRule.Phase(elapsed, waitSeconds, visionSeconds);
            if (phase == DronePhase.Over && elapsed >= waitSeconds + visionSeconds + FadeSeconds)
            {
                Destroy(gameObject);
                return;
            }

            float fade = phase == DronePhase.Over ? 1f - Mathf.Clamp01((elapsed - waitSeconds - visionSeconds) / FadeSeconds) : 1f;

            if (phase == DronePhase.Waiting)
            {
                float share = waitSeconds > 0f ? Mathf.Clamp01(elapsed / waitSeconds) : 1f;
                Tint(circle, VisualTint.WithAlpha(team, look.droneWaitAlpha));
                FillArc(fill, radius, share);
                Tint(fill, team);
            }
            else
            {
                fill.positionCount = 0;
                Color seeing = shared ? TowerLookRules.GlowKeepingHue(team, look.droneSeeingGlow) : team;
                Tint(circle, VisualTint.WithAlpha(seeing, fade));
            }

            // The ping: once, when the circle starts showing, racing from the middle to the edge.
            float sinceSeeing = elapsed - waitSeconds;
            if (sinceSeeing >= 0f && !pinged)
            {
                pinged = true;
                if (shared && look.droneScanSound != null && AudioManager.Instance != null)
                    AudioManager.Instance.Play3D(look.droneScanSound, transform.position);
            }
            if (sinceSeeing >= 0f && sinceSeeing < PingSeconds)
            {
                float share = sinceSeeing / PingSeconds;
                VisualTint.FillFlatCircle(ping, Mathf.Max(0.1f, radius * share), Segments);
                Tint(ping, VisualTint.WithAlpha(TowerLookRules.GlowKeepingHue(team, look.droneSeeingGlow), 1f - share));
            }
            else
            {
                ping.positionCount = 0;
            }

            // The craft: drops in over the wait, hovers while it looks, climbs away at the end; rotors spin.
            float height = look.droneHoverHeight;
            if (phase == DronePhase.Waiting)
                height += DropHeight * (1f - Mathf.SmoothStep(0f, 1f, waitSeconds > 0f ? elapsed / waitSeconds : 1f));
            else if (phase == DronePhase.Over)
                height += DropHeight * (1f - fade);
            craft.localPosition = new Vector3(0f, height, 0f);
            craft.localRotation = Quaternion.Euler(0f, elapsed * RotorSpinDegrees * 0.1f, 0f);
            for (int i = 0; i < craftLines.Length; i++)
            {
                if (i >= 2)
                    craftLines[i].transform.localRotation = Quaternion.Euler(90f, 0f, elapsed * RotorSpinDegrees);
                Tint(craftLines[i], VisualTint.WithAlpha(i < 2 ? team : Color.white, fade));
            }
        }

        // A part of the circle from 12 o'clock clockwise (seen from above), share 0..1 of the way round.
        private static void FillArc(LineRenderer line, float radius, float share)
        {
            int count = Mathf.Max(2, Mathf.CeilToInt(Segments * share) + 1);
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float degrees = 360f * share * i / (count - 1);
                float radians = degrees * Mathf.Deg2Rad;
                line.SetPosition(i, new Vector3(Mathf.Sin(radians) * radius, Mathf.Cos(radians) * radius, 0f));
            }
        }
    }
}
