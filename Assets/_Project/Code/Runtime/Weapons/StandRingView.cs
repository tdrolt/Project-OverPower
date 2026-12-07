using Overpower.Abilities;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Weapons
{
    /// <summary>
    /// The ring at Lazer Larry's feet that fills while he stands still (WeaponFiring.StandFraction) and pulses once full: his next
    /// shot goes through walls. On every copy, so enemies read it too, and hidden with him in the fog. Drawn like the charge ring
    /// (a dark track, a band filling clockwise from the top of the screen) in his team colour. His own screen hears a click when
    /// it fills. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StandRingView : MonoBehaviour
    {
        private const float TrackBelowBand = 0.01f; // the track a hair under the band, so the two never z-fight

        private WeaponFiring firing;
        private PhotonView body;
        private PlayerLifecycle lifecycle;
        private UiTheme theme;
        private LineRenderer track;
        private LineRenderer band;
        private Vector3[] trackPoints;
        private Vector3[] bandPoints;
        private int segments;
        private bool wasFull;

        /// <summary>Builds the hidden ring under the player, or returns null (with a warning) when the theme has no ring material.</summary>
        public static StandRingView TryCreate(WeaponFiring firing, UiTheme theme)
        {
            if (theme == null || theme.chargeRingMaterial == null)
            {
                Debug.LogWarning($"[StandRingView] {firing.name}: no UiTheme with a Charge Ring Material - no stand-still ring is drawn.");
                return null;
            }

            var root = new GameObject("Stand Ring");
            root.transform.SetParent(firing.transform, false);
            StandRingView view = root.AddComponent<StandRingView>();
            view.firing = firing;
            view.body = firing.GetComponent<PhotonView>();
            view.lifecycle = firing.GetComponent<PlayerLifecycle>();
            view.theme = theme;
            view.segments = Mathf.Max(16, theme.chargeRingSegments);
            view.trackPoints = new Vector3[view.segments];
            view.bandPoints = new Vector3[view.segments + 1];
            view.track = view.CreateLine("Track", true);
            view.band = view.CreateLine("Band", false);
            return view;
        }

        private LineRenderer CreateLine(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            // Flat on the floor in world space: the body turns as it aims, and a local ring would spin with it.
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = theme.chargeRingMaterial;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.loop = loop;
            line.positionCount = loop ? segments : 0;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.startWidth = line.endWidth = theme.standRingWidth;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.allowOcclusionWhenDynamic = false;
            line.enabled = false;
            return line;
        }

        private void LateUpdate()
        {
            bool alive = lifecycle == null || lifecycle.IsAlive;
            bool seen = TeamSight.Local == null || TeamSight.Local.CanSeePlayer(body);
            if (firing == null || !firing.HasStandRing || !alive || !seen)
            {
                track.enabled = band.enabled = false;
                wasFull = false;
                return;
            }

            float fill = firing.StandFraction;
            Vector3 root = firing.transform.position;
            GroundSnap.TryFindGroundY(root, out float groundY);
            Vector3 centre = new Vector3(root.x, groundY + theme.chargeRingHeightOffset, root.z);
            float startYaw = CameraTracking.Instance != null ? CameraTracking.Instance.Yaw : 0f;
            float radius = Mathf.Max(0.01f, theme.standRingRadius);
            float step = CaptureRingGeometry.ArcStepDegrees(segments);

            Vector3 trackCentre = new Vector3(centre.x, centre.y - TrackBelowBand, centre.z);
            for (int i = 0; i < segments; i++)
                trackPoints[i] = CaptureRingGeometry.PointOnRing(trackCentre, radius, startYaw, step * i);
            track.SetPositions(trackPoints);
            track.startColor = track.endColor = theme.standRingTrackColor;
            track.enabled = true;

            int count = CaptureRingGeometry.ArcPointCount(fill, segments);
            if (count > 0)
            {
                for (int i = 0; i < count; i++)
                    bandPoints[i] = CaptureRingGeometry.PointOnRing(centre, radius, startYaw, step * i);
                band.positionCount = count;
                band.SetPositions(bandPoints);
                Color team = Teams.TryGetTeam(body != null ? body.Owner : null, out int teamId) ? theme.ShotColorFor(teamId) : Color.white;
                Color colour = VisualTint.WithAlpha(Color.Lerp(team, Color.white, theme.standRingFillWhiten), theme.standRingFillAlpha);
                bool full = fill >= 1f;
                if (full)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * theme.standRingReadyPulse * Mathf.PI * 2f);
                    colour = Color.Lerp(VisualTint.WithAlpha(team, 1f), theme.standRingReadyColor, pulse);
                }
                band.startColor = band.endColor = colour;
                band.enabled = true;
                PlayReadyClick(full);
            }
            else
            {
                band.enabled = false;
                wasFull = false;
            }
        }

        /// <summary>Larry's own screen only (never a bot's on the host): one click the moment the ring closes.</summary>
        private void PlayReadyClick(bool full)
        {
            if (full && !wasFull && BodyRole.IsLocalHuman(body))
            {
                AudioClip click = theme.arenaLook != null ? theme.arenaLook.standReadySound : null;
                if (click != null && AudioManager.Instance != null)
                    AudioManager.Instance.Play3D(click, firing.transform.position);
            }
            wasFull = full;
        }
    }
}
