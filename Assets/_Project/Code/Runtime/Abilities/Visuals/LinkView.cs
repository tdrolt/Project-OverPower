using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Missile Marcel's Link on every screen: a ring round each marked player's feet (or standing on the wall where a mark hit), a bright
    /// arc on the first mark that drains over the second shot's window with the seconds left floating over it, and, once both marks land,
    /// a glowing line joining them while they are pulled together. A player's mark is shown exactly while that player is shown and goes
    /// when they die. One per Link module, built on first use; marks are reused.
    /// </summary>
    public sealed class LinkView : MonoBehaviour
    {
        private const int Segments = 48;
        private const float RingAlpha = 0.8f;
        private const float FloorLift = 0.06f;
        private const float WallLift = 0.05f;
        private const float LineHeight = 1.1f;
        private const float LingerSeconds = 0.25f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private sealed class Mark
        {
            public GameObject Root;
            public LineRenderer Ring;
            public LineRenderer Arc;
            public TextMeshPro Number;
            public PhotonView Body;
            public bool OnPlayer;
            public PlayerLifecycle Life;
            public Vector3 Point;
            public int EndMs;
            public bool Shown;
        }

        private UiTheme theme;
        private ArenaLook look;
        private Color colour;
        private MaterialPropertyBlock block;
        private readonly Mark[] marks = new Mark[2];
        private LineRenderer line;
        private float lineUntil;
        private float windowSeconds = 1f;

        /// <summary>True while the line joins two marks (the pull is coming or running).</summary>
        public bool Linking => line != null && line.enabled;

        public static LinkView Create(UiTheme theme, int abilityId, int casterTeam)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;
            var go = new GameObject("Link View");
            LinkView view = go.AddComponent<LinkView>();
            view.theme = theme;
            view.look = look;
            view.colour = LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.ElectricBlue);
            view.block = new MaterialPropertyBlock();
            view.line = view.NewLine("Link Line", go.transform, look.linkLineWidth);
            view.line.useWorldSpace = true;
            view.line.alignment = LineAlignment.View;
            view.line.positionCount = 2;
            view.line.enabled = false;
            view.Tint(view.line, TowerLookRules.GlowKeepingHue(view.colour, look.linkGlow));
            VisibleWhenSeen.Attach(view.line.gameObject, casterTeam);
            return view;
        }

        /// <summary>Shows mark <paramref name="slot"/> (0 or 1) on a player, or on a wall point facing <paramref name="normal"/>. An
        /// <paramref name="endMs"/> of 0 shows no countdown.</summary>
        public void ShowMark(int slot, PhotonView body, Vector3 point, Vector3 normal, int endMs)
        {
            Mark mark = marks[slot] ??= BuildMark(slot);
            mark.Body = body;
            mark.OnPlayer = body != null;
            mark.Life = body != null ? body.GetComponent<PlayerLifecycle>() : null;
            mark.Point = point;
            mark.EndMs = endMs;
            mark.Shown = true;
            mark.Root.SetActive(true);
            if (endMs != 0)
                windowSeconds = Mathf.Max(0.1f, unchecked(endMs - NowMs()) / 1000f);

            float radius = look.linkMarkRadius;
            if (body != null)
            {
                mark.Root.transform.SetParent(body.transform, false);
                mark.Root.transform.localPosition = new Vector3(0f, -StandingBody.RootAboveFeet() + FloorLift, 0f);
                mark.Ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                mark.Arc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                VisibleWhenSeen.AttachToCaster(mark.Root, body);
            }
            else
            {
                Vector3 facing = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
                mark.Root.transform.SetParent(transform, false);
                mark.Root.transform.SetPositionAndRotation(point + facing * WallLift, Quaternion.LookRotation(-facing));
                mark.Ring.transform.localRotation = Quaternion.identity;
                mark.Arc.transform.localRotation = Quaternion.identity;
                radius *= 0.7f;
            }
            VisualTint.FillFlatCircle(mark.Ring, radius, Segments);
            Tint(mark.Ring, VisualTint.WithAlpha(TowerLookRules.GlowKeepingHue(colour, 1.4f), RingAlpha));
            mark.Arc.enabled = endMs != 0;
            mark.Number.enabled = endMs != 0;
            LateUpdate();
        }

        /// <summary>The line between the two marks, for this many seconds and a short linger.</summary>
        public void ShowLine(float seconds)
        {
            lineUntil = Time.time + seconds + LingerSeconds;
            line.enabled = true;
            LateUpdate();
        }

        public void Clear()
        {
            for (int i = 0; i < marks.Length; i++)
                Hide(marks[i]);
            if (line != null)
                line.enabled = false;
        }

        private void Hide(Mark mark)
        {
            if (mark == null)
                return;
            mark.Shown = false;
            mark.Body = null;
            mark.OnPlayer = false;
            if (mark.Root != null)
            {
                mark.Root.transform.SetParent(transform, false);
                mark.Root.SetActive(false);
            }
        }

        private Mark BuildMark(int slot)
        {
            var mark = new Mark { Root = new GameObject("Link Mark " + slot) };
            mark.Root.transform.SetParent(transform, false);
            mark.Ring = NewLine("Ring", mark.Root.transform, look.linkMarkWidth);
            mark.Arc = NewLine("Countdown", mark.Root.transform, look.linkMarkWidth * 1.8f);
            mark.Ring.alignment = LineAlignment.TransformZ;
            mark.Arc.alignment = LineAlignment.TransformZ;
            mark.Arc.loop = false;

            var number = new GameObject("Countdown Number");
            number.transform.SetParent(mark.Root.transform, false);
            mark.Number = number.AddComponent<TextMeshPro>();
            if (theme.font != null)
                mark.Number.font = theme.font;
            mark.Number.alignment = TextAlignmentOptions.Center;
            mark.Number.fontSize = look.linkCountdownSize * 10f;
            mark.Number.fontStyle = FontStyles.Bold;
            mark.Number.color = TowerLookRules.GlowKeepingHue(colour, 1f);
            mark.Number.rectTransform.sizeDelta = new Vector2(4f, 2f);
            mark.Number.enableWordWrapping = false;
            mark.Number.raycastTarget = false;
            return mark;
        }

        private LineRenderer NewLine(string name, Transform parent, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer made = go.AddComponent<LineRenderer>();
            made.sharedMaterial = look.fxAlpha;
            made.widthMultiplier = width;
            made.useWorldSpace = false;
            made.shadowCastingMode = ShadowCastingMode.Off;
            made.receiveShadows = false;
            return made;
        }

        private void Tint(LineRenderer target, Color tint)
        {
            VisualTint.SetLineColor(target, Color.white);
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, tint);
            target.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            int now = NowMs();
            Camera cam = Camera.main;
            for (int i = 0; i < marks.Length; i++)
            {
                Mark mark = marks[i];
                if (mark == null || !mark.Shown)
                    continue;
                if (mark.Root == null)
                {
                    marks[i] = null; // went with a player who left
                    continue;
                }
                bool bodyGone = mark.OnPlayer && mark.Body == null;
                bool dead = mark.Life != null && !mark.Life.IsAlive;
                bool runOut = mark.EndMs != 0 && LinkRule.CountdownShown(mark.EndMs, now) <= 0 && !Linking;
                if (bodyGone || dead || runOut)
                {
                    Hide(mark);
                    continue;
                }
                if (mark.EndMs == 0)
                    continue;

                float left = Mathf.Max(0f, unchecked(mark.EndMs - now) / 1000f);
                float share = Mathf.Clamp01(left / windowSeconds);
                FillArc(mark.Arc, look.linkMarkRadius, share);
                Tint(mark.Arc, TowerLookRules.GlowKeepingHue(colour, look.linkGlow));
                mark.Number.text = LinkRule.CountdownShown(mark.EndMs, now).ToString();
                // On the floor just in front of the ring as the camera sees it: over the head it would sit under the nameplate.
                Vector3 feet = mark.Root.transform.position;
                Vector3 toCamera = cam != null ? cam.transform.position - feet : Vector3.back;
                toCamera.y = 0f;
                toCamera = toCamera.sqrMagnitude > 0.0001f ? toCamera.normalized : Vector3.back;
                mark.Number.transform.position = feet + toCamera * (look.linkMarkRadius + look.linkCountdownGap) + Vector3.up * 0.3f;
                if (cam != null)
                    mark.Number.transform.rotation = cam.transform.rotation;
            }

            if (line.enabled)
            {
                if (Time.time >= lineUntil || marks[0] == null || marks[1] == null || !marks[0].Shown || !marks[1].Shown)
                {
                    line.enabled = false;
                    if (Time.time >= lineUntil)
                        Clear();
                    return;
                }
                line.SetPosition(0, CentreOf(marks[0]));
                line.SetPosition(1, CentreOf(marks[1]));
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < marks.Length; i++)
                if (marks[i] != null && marks[i].Root != null)
                    Destroy(marks[i].Root);
        }

        private static Vector3 CentreOf(Mark mark) =>
            mark.Body != null ? mark.Body.transform.position + Vector3.up * (LineHeight - StandingBody.RootAboveFeet()) : mark.Point;

        /// <summary>The countdown: the part of the ring still left, from the top, clockwise.</summary>
        private static void FillArc(LineRenderer arc, float radius, float share)
        {
            int count = Mathf.Max(2, Mathf.CeilToInt(Segments * share) + 1);
            arc.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float degrees = 360f * share * i / (count - 1);
                Vector3 p = AbilityVisualGeometry.CirclePoint(radius, degrees);
                arc.SetPosition(i, new Vector3(p.x, p.z, 0f));
            }
        }

        private static int NowMs() => PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : Mathf.RoundToInt(Time.time * 1000f);
    }
}
