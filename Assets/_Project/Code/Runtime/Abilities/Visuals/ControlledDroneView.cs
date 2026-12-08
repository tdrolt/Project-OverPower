using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The controlled drone on every screen, enemies' included and through the fog: a small quad-rotor in his team's colour that climbs
    /// off his back and flies where he steers it, leaning into its turns, with a thin line down to the circle his team sees round it (fainter
    /// on enemy screens) and its hum following it. Fall drops it to the floor and fades it. The transform sits on the floor under the drone:
    /// ControlledDroneSight looks from there. A missing theme draws nothing, but the transform still flies, so the sight still works.
    /// </summary>
    public sealed class ControlledDroneView : MonoBehaviour
    {
        private const int Segments = 64;       // reads round at the game camera's distance; not a look number
        private const int RotorSegments = 12;
        private const float RiseSeconds = 0.3f;
        private const float RemoteEaseSeconds = 0.08f; // another player's drone eases onto each new steer instead of jumping
        private const float RotorSpinDegrees = 1400f;
        private const float LeanDegreesPerMetrePerSecond = 1.6f;
        private const float MaxLeanDegrees = 22f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color team, glow;
        private float ringAlpha, startedAt, fallStartedAt = -1f, radius;
        private bool smooth;
        private Vector3 goal, launchFrom, lastPosition, velocity;
        private Transform craft;
        private LineRenderer ring, tether;
        private LineRenderer[] craftLines;
        private MaterialPropertyBlock block;
        private GameObject hum;

        /// <summary>A drone launched from `charlie`, its floor point at `from`. Smooth: another player's drone (eased onto each steer).</summary>
        public static ControlledDroneView Begin(UiTheme theme, int abilityId, int casterTeam, Vector3 from, float radius, Transform charlie, bool smooth,
                                           float secondsLate)
        {
            var root = new GameObject("Controlled Drone");
            root.transform.position = from;
            ControlledDroneView view = root.AddComponent<ControlledDroneView>();
            view.goal = from;
            view.lastPosition = from;
            view.smooth = smooth;
            view.radius = radius;
            view.startedAt = Time.time - secondsLate;
            view.launchFrom = charlie != null ? charlie.position : from;

            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return view;
            view.look = look;
            view.team = LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.Team);
            bool shared = TeamSight.Local == null || TeamSight.Local.IsFriendlyTeam(casterTeam);
            view.glow = shared ? TowerLookRules.GlowKeepingHue(view.team, look.controlledDroneSeeingGlow) : view.team;
            view.ringAlpha = shared ? 1f : look.controlledDroneEnemyRingAlpha;
            view.block = new MaterialPropertyBlock();
            view.ring = view.Line("Sight", root.transform, look.controlledDroneRingWidth, true);
            VisualTint.FillFlatCircle(view.ring, radius, Segments);
            view.tether = view.Line("Tether", root.transform, look.controlledDroneRingWidth * 0.35f, false);
            view.tether.useWorldSpace = false;
            view.tether.positionCount = 2;
            view.BuildCraft();

            if (AudioManager.Instance != null)
            {
                if (look.controlledDroneDeploySound != null && secondsLate < 0.5f)
                    AudioManager.Instance.Play3D(look.controlledDroneDeploySound, view.launchFrom);
                if (look.droneFlightSound != null && AudioManager.Instance.AudioPrefab != null)
                {
                    view.hum = Instantiate(AudioManager.Instance.AudioPrefab, root.transform);
                    view.hum.transform.localPosition = Vector3.up * look.controlledDroneHoverHeight;
                    AudioSource source = view.hum.GetComponent<AudioSource>();
                    source.clip = look.droneFlightSound;
                    source.loop = true;
                    source.Play();
                }
            }
            view.LateUpdate();
            return view;
        }

        /// <summary>Where the drone's floor point should be now (every frame while it flies).</summary>
        public void FlyTo(Vector3 floorPoint)
        {
            if (fallStartedAt < 0f)
                goal = floorPoint;
        }

        /// <summary>The flight is over: the drone drops onto the floor at `at` and fades; the hum stops.</summary>
        public void Fall(Vector3 at)
        {
            if (fallStartedAt >= 0f)
                return;
            goal = at;
            transform.position = new Vector3(at.x, transform.position.y, at.z);
            fallStartedAt = Time.time;
            if (hum != null)
                Destroy(hum);
            if (look == null)
                Destroy(gameObject);
        }

        private LineRenderer Line(string name, Transform parent, float width, bool flat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (flat)
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = flat ? LineAlignment.TransformZ : LineAlignment.View;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        // A little quad-rotor seen from above: a solid hub, a body ring, two crossed arms and four spinning rotors.
        private void BuildCraft()
        {
            craft = new GameObject("Craft").transform;
            craft.SetParent(transform, false);
            float size = look.controlledDroneSize;
            float arm = size * 0.42f;
            craftLines = new LineRenderer[7];
            craftLines[0] = Line("Hub", craft, size * 0.16f, true);
            VisualTint.FillFlatCircle(craftLines[0], size * 0.08f, RotorSegments);
            craftLines[1] = Line("Body", craft, look.controlledDroneRingWidth * 0.9f, true);
            VisualTint.FillFlatCircle(craftLines[1], size * 0.2f, RotorSegments);
            craftLines[2] = Line("Arms", craft, look.controlledDroneRingWidth * 0.6f, true);
            craftLines[2].useWorldSpace = false;
            craftLines[2].loop = false;
            craftLines[2].positionCount = 5;
            craftLines[2].SetPositions(new[]
            {
                new Vector3(-arm, -arm, 0f), new Vector3(arm, arm, 0f), Vector3.zero, new Vector3(-arm, arm, 0f), new Vector3(arm, -arm, 0f)
            });
            for (int i = 0; i < 4; i++)
            {
                LineRenderer rotor = Line("Rotor " + i, craft, look.controlledDroneRingWidth * 0.55f, true);
                rotor.transform.localPosition = new Vector3(i < 2 ? -arm : arm, 0f, i % 2 == 0 ? -arm : arm);
                VisualTint.FillFlatCircle(rotor, size * 0.17f, RotorSegments);
                craftLines[3 + i] = rotor;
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
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (fallStartedAt < 0f)
            {
                transform.position = smooth
                    ? Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-dt / RemoteEaseSeconds))
                    : goal;
            }
            velocity = Vector3.Lerp(velocity, (transform.position - lastPosition) / dt, 1f - Mathf.Exp(-dt / 0.1f));
            lastPosition = transform.position;
            if (look == null)
                return;

            float elapsed = Time.time - startedAt;
            float fade = 1f;
            float height = look.controlledDroneHoverHeight;
            if (fallStartedAt >= 0f)
            {
                float share = Mathf.Clamp01((Time.time - fallStartedAt) / look.controlledDroneFallSeconds);
                if (share >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                height = Mathf.Lerp(look.controlledDroneHoverHeight, look.controlledDroneSize * 0.15f, share * share);
                fade = 1f - Mathf.SmoothStep(0.5f, 1f, share);
            }

            // The climb off his back: from his shoulders up to its flying height over the first moments.
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / RiseSeconds));
            Vector3 craftAt = Vector3.up * height;
            if (fallStartedAt < 0f && rise < 1f)
            {
                Vector3 back = launchFrom + Vector3.up * 1.6f - transform.position;
                craftAt = Vector3.Lerp(back, craftAt, rise);
            }
            craft.localPosition = craftAt;

            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float lean = fallStartedAt >= 0f ? 0f : Mathf.Min(MaxLeanDegrees, flat.magnitude * LeanDegreesPerMetrePerSecond);
            Quaternion tilt = flat.sqrMagnitude > 0.01f ? Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, flat.normalized)) : Quaternion.identity;
            craft.rotation = tilt * Quaternion.Euler(0f, elapsed * 40f, 0f);

            for (int i = 0; i < craftLines.Length; i++)
            {
                if (i >= 3)
                    craftLines[i].transform.localRotation = Quaternion.Euler(90f, 0f, elapsed * RotorSpinDegrees);
                Tint(craftLines[i], VisualTint.WithAlpha(i == 0 ? glow : i >= 3 ? Color.white : team, fade));
            }

            bool airborne = fallStartedAt < 0f;
            ring.enabled = airborne;
            tether.enabled = airborne;
            if (airborne)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(elapsed * 5f);
                Tint(ring, VisualTint.WithAlpha(glow, ringAlpha * pulse * rise));
                tether.SetPosition(0, Vector3.up * 0.05f);
                tether.SetPosition(1, craftAt);
                Tint(tether, VisualTint.WithAlpha(team, 0.5f * ringAlpha * rise));
            }
        }

        private void OnDestroy()
        {
            ControlledDroneSight.Stop(transform);
        }
    }
}
