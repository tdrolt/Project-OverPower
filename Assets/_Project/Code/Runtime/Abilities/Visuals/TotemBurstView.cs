using System.Collections.Generic;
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
    /// Tobias's ultimate on every screen, in the element's colour and shape (TotemLook). Fire: four pillars of Firebob's flames with a
    /// glowing line down each, spinning round the totem, a triangle at each tip and the reach as a faint ring. Earth: a shock ring races
    /// out to the edge, a square of stone rises under each enemy thrown and their body is lifted (ThrownUpLift). Ice: the ward's edge as a
    /// ring with ice diamonds standing round it, and a turning ring of ice round each ally inside it. Shown like a placed field: my team's
    /// always, an enemy's while any of it is seen or it reaches my team. Numbers: Arena Look, Totem Tobias.
    /// </summary>
    public sealed class TotemBurstView : MonoBehaviour
    {
        private const int RingSegments = 64;   // reads round at the game camera's distance; not a look number
        private const float FadeSeconds = 0.3f;
        private const float WardTurnDegreesPerSecond = 25f;

        private TotemBurst burst;
        private UiTheme theme;
        private ArenaLook look;
        private Color colour;
        private MaterialPropertyBlock block;
        private VisibleWhenSeen gate;
        private float radius;

        private LineRenderer edge;
        private LineRenderer shock;
        private LineRenderer[] pillarLines;
        private LineRenderer[] pillarTips;
        private FirePatch[] flames;
        private Transform wardShapes;
        private readonly Dictionary<Transform, GameObject> shells = new Dictionary<Transform, GameObject>();

        public static TotemBurstView Build(TotemBurst burst, UiTheme theme)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (burst == null || look == null || look.fxAlpha == null)
                return null;
            TotemBurstView view = burst.gameObject.AddComponent<TotemBurstView>();
            view.burst = burst;
            view.theme = theme;
            view.look = look;
            view.colour = TotemLook.ColourOf(look, burst.Element);
            view.block = new MaterialPropertyBlock();
            TotemBurstNumbers n = burst.Numbers;
            view.radius = burst.Element == TotemElement.Fire ? n.PillarLength : burst.Element == TotemElement.Earth ? n.EarthRadius : n.IceRadius;
            view.BuildParts();

            view.gate = VisibleWhenSeen.Attach(burst.gameObject, burst.CasterTeam);
            if (view.gate != null)
            {
                view.gate.SetSeenRadius(view.radius, burst.Element != TotemElement.Ice);
                view.gate.RefreshRenderers();
                view.gate.Apply();
            }
            if (burst.Element == TotemElement.Ice)
                burst.WardChanged += view.HandleWard;
            AudioClip sound = burst.Element == TotemElement.Fire ? look.totemPillarsSound
                            : burst.Element == TotemElement.Earth ? look.totemEarthThrowSound : look.totemIceWardSound;
            if (sound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(sound, burst.Centre);
            view.LateUpdate();
            return view;
        }

        private void BuildParts()
        {
            edge = Flat("Edge", transform, look.totemRingWidth * 1.4f);
            edge.transform.localPosition = Vector3.up * 0.08f;
            VisualTint.FillFlatCircle(edge, radius, RingSegments);

            switch (burst.Element)
            {
                case TotemElement.Fire:
                    int count = Mathf.Max(0, burst.Numbers.PillarCount);
                    pillarLines = new LineRenderer[count];
                    pillarTips = new LineRenderer[count];
                    flames = new FirePatch[count];
                    for (int i = 0; i < count; i++)
                    {
                        pillarLines[i] = TotemLook.Line("Pillar " + i, transform, look, look.totemPillarWidth, LineAlignment.View);
                        pillarLines[i].positionCount = 2;
                        pillarTips[i] = TotemLook.Line("Tip " + i, transform, look, look.totemLineWidth, LineAlignment.View);
                        TotemLook.Shape(pillarTips[i], TotemElement.Fire, look.totemEmblemSize * 0.7f);
                        flames[i] = FirePatch.Take(theme, -1, burst.CasterTeam, transform.position, Vector3.forward, burst.Numbers.PillarHalfWidth,
                                                   burst.Numbers.PillarLength, look.totemPillarFlames, burst.SecondsLeft);
                    }
                    break;
                case TotemElement.Earth:
                    shock = Flat("Shock", transform, look.totemRingWidth * 2.5f);
                    shock.transform.localPosition = Vector3.up * 0.1f;
                    break;
                case TotemElement.Ice:
                    wardShapes = new GameObject("Ward Shapes").transform;
                    wardShapes.SetParent(transform, false);
                    for (int i = 0; i < look.iceWardShapes; i++)
                    {
                        float degrees = i * 360f / look.iceWardShapes;
                        LineRenderer piece = TotemLook.Line("Ice " + i, wardShapes, look, look.totemLineWidth, LineAlignment.TransformZ);
                        Vector3 at = AbilityVisualGeometry.CirclePoint(radius, degrees);
                        piece.transform.localPosition = at + Vector3.up * look.iceWardShapeSize * 0.6f;
                        piece.transform.localRotation = Quaternion.Euler(0f, -degrees, 0f);
                        TotemLook.Shape(piece, TotemElement.Ice, look.iceWardShapeSize);
                    }
                    break;
            }
        }

        private LineRenderer Flat(string name, Transform parent, float width)
        {
            LineRenderer line = TotemLook.Line(name, parent, look, width, LineAlignment.TransformZ);
            line.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return line;
        }

        /// <summary>The ultimate is over: its flames go out and the shells come off.</summary>
        public void End()
        {
            if (flames != null)
                foreach (FirePatch patch in flames)
                    if (patch != null)
                        patch.Douse();
            flames = null;
            foreach (GameObject shell in shells.Values)
                if (shell != null)
                    Destroy(shell);
            shells.Clear();
        }

        private void OnDestroy()
        {
            if (burst != null)
                burst.WardChanged -= HandleWard;
            End();
        }

        /// <summary>An enemy thrown up by the Earth ultimate: their body rises and falls (look only) over a square of stone.</summary>
        public void Thrown(Transform body, float seconds)
        {
            ThrownUpLift.Lift(body, look.earthThrowHeight, seconds);
            var stone = new GameObject("Thrown Stone");
            stone.transform.position = new Vector3(body.position.x, transform.position.y + 0.06f, body.position.z);
            LineRenderer square = TotemLook.Line("Square", stone.transform, look, look.totemLineWidth * 1.5f, LineAlignment.TransformZ);
            square.transform.localRotation = Quaternion.Euler(90f, 45f, 0f);
            TotemLook.Shape(square, TotemElement.Earth, 1.4f);
            TotemLook.Tint(square, new MaterialPropertyBlock(), colour, look.totemGlow);
            VisibleWhenSeen.Attach(stone, burst.CasterTeam)?.SetSeenRadius(0.7f, true);
            Destroy(stone, seconds);
        }

        private void HandleWard(Transform body, bool inside)
        {
            if (!inside)
            {
                if (shells.TryGetValue(body, out GameObject old) && old != null)
                    Destroy(old);
                shells.Remove(body);
                return;
            }
            if (shells.ContainsKey(body) || body == null)
                return;
            var shell = new GameObject("Ice Ward Shell");
            shell.transform.SetParent(body, false);
            var capsule = body.GetComponent<CapsuleCollider>();
            shell.transform.localPosition = Vector3.up * (capsule != null ? capsule.center.y : 1f);
            LineRenderer ring = TotemLook.Line("Ring", shell.transform, look, look.barrierShellWidth * 1.6f, LineAlignment.TransformZ);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            VisualTint.FillFlatCircle(ring, look.barrierShellRadius * 1.2f, 40);
            TotemLook.Tint(ring, new MaterialPropertyBlock(), colour, look.totemGlow);
            for (int i = 0; i < 4; i++)
            {
                LineRenderer shard = TotemLook.Line("Shard " + i, shell.transform, look, look.barrierShellWidth, LineAlignment.View);
                shard.transform.localPosition = AbilityVisualGeometry.CirclePoint(look.barrierShellRadius * 1.2f, i * 90f);
                TotemLook.Shape(shard, TotemElement.Ice, look.barrierShellRadius * 0.5f);
                TotemLook.Tint(shard, new MaterialPropertyBlock(), colour, look.totemGlow);
            }
            VisibleWhenSeen.AttachToCaster(shell, body.GetComponent<PhotonView>());
            shells[body] = shell;
        }

        private void LateUpdate()
        {
            if (burst == null)
                return;
            float elapsed = burst.Elapsed;
            float fade = Mathf.Clamp01(burst.SecondsLeft / FadeSeconds) * Mathf.Clamp01(elapsed / FadeSeconds + 0.2f);
            TotemLook.Tint(edge, block, VisualTint.WithAlpha(colour, look.totemRingAlpha * fade), look.totemGlow);

            if (pillarLines != null)
                DrawPillars(elapsed, fade);
            if (shock != null)
            {
                float t = Mathf.Clamp01(elapsed / look.earthShockSeconds);
                VisualTint.FillFlatCircle(shock, Mathf.Lerp(0.4f, radius, t), RingSegments);
                TotemLook.Tint(shock, block, VisualTint.WithAlpha(colour, 1f - t), look.totemGlow * 1.3f);
            }
            if (wardShapes != null)
            {
                wardShapes.localRotation = Quaternion.Euler(0f, elapsed * WardTurnDegreesPerSecond, 0f);
                foreach (Transform piece in wardShapes)
                    TotemLook.Tint(piece.GetComponent<LineRenderer>(), block, VisualTint.WithAlpha(colour, 0.85f * fade), look.totemGlow);
                foreach (GameObject shell in shells.Values)
                    if (shell != null)
                        shell.transform.rotation = Quaternion.Euler(0f, elapsed * WardTurnDegreesPerSecond * 3f, 0f);
            }
        }

        private void DrawPillars(float elapsed, float fade)
        {
            TotemBurstNumbers n = burst.Numbers;
            Vector3 centre = transform.position;
            Camera cam = Camera.main;
            for (int i = 0; i < pillarLines.Length; i++)
            {
                float degrees = TotemUltimateRule.PillarDegrees(i, n.PillarCount, elapsed, n.PillarDegreesPerSecond);
                Vector3 heading = Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;
                Vector3 up = Vector3.up * look.totemPillarHeight;
                pillarLines[i].SetPosition(0, up);
                pillarLines[i].SetPosition(1, up + heading * n.PillarLength);
                TotemLook.Tint(pillarLines[i], block, VisualTint.WithAlpha(colour, 0.9f * fade), look.totemGlow * 1.2f);

                Transform tip = pillarTips[i].transform;
                tip.localPosition = up + heading * n.PillarLength + Vector3.up * 0.4f;
                if (cam != null)
                    tip.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                TotemLook.Tint(pillarTips[i], block, VisualTint.WithAlpha(colour, fade), look.totemGlow);

                if (flames != null && flames[i] != null)
                    flames[i].transform.SetPositionAndRotation(centre + heading * (n.PillarLength * 0.5f),
                                                               Quaternion.LookRotation(Vector3.Cross(heading, Vector3.up), Vector3.up));
            }
        }
    }
}
