using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Tobias's Ice barrier on a player, on every client's copy (built by PlayerStatusEffects): three tilted rings of pale ice round the
    /// body with small diamonds on them, turning slowly, while PlayerStatusEffects.ShowsBarrier. When it goes early (a hit used it) the
    /// rings burst outward and fade with a crack; when it simply runs out they fade where they are.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BarrierShellView : MonoBehaviour
    {
        private const int Segments = 40;
        private const int Rings = 3;
        private const float TurnDegreesPerSecond = 35f;
        private const float BreakSeconds = 0.3f;
        private const float BreakGrowth = 0.6f;
        private const float FadeInSeconds = 0.15f;

        private PlayerStatusEffects source;
        private PhotonView body;
        private ArenaLook look;
        private MaterialPropertyBlock block;
        private Transform shell;
        private LineRenderer[] lines;
        private VisibleWhenSeen gate;
        private bool wasShown;
        private int lastEndMs;
        private float shownAt;
        private float brokeAt = float.NegativeInfinity;

        public static BarrierShellView TryCreate(Transform parent, PlayerStatusEffects source, PhotonView body, UiTheme theme, float centreHeight)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Barrier Shell");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, centreHeight, 0f);
            BarrierShellView view = root.AddComponent<BarrierShellView>();
            view.source = source;
            view.body = body;
            view.look = look;
            view.block = new MaterialPropertyBlock();
            view.shell = new GameObject("Rings").transform;
            view.shell.SetParent(root.transform, false);
            view.lines = new LineRenderer[Rings * 2];
            for (int i = 0; i < Rings; i++)
            {
                var tilt = new GameObject("Ring " + i).transform;
                tilt.SetParent(view.shell, false);
                tilt.localRotation = Quaternion.Euler(60f, i * 360f / Rings, 0f);
                LineRenderer ring = TotemLook.Line("Band", tilt, look, look.barrierShellWidth, LineAlignment.View);
                VisualTint.FillStandingCircle(ring, look.barrierShellRadius, Segments);
                view.lines[i * 2] = ring;
                LineRenderer shard = TotemLook.Line("Shard", tilt, look, look.barrierShellWidth, LineAlignment.View);
                shard.transform.localPosition = new Vector3(look.barrierShellRadius, 0f, 0f);
                TotemLook.Shape(shard, Combat.TotemElement.Ice, look.barrierShellRadius * 0.4f);
                view.lines[i * 2 + 1] = shard;
            }
            view.shell.gameObject.SetActive(false);
            view.gate = VisibleWhenSeen.AttachToCaster(root, body);
            return view;
        }

        private void LateUpdate()
        {
            if (source == null)
                return;

            float now = Time.time;
            bool shows = source.ShowsBarrier;
            if (shows && !wasShown)
            {
                shownAt = now;
                brokeAt = float.NegativeInfinity;
            }
            else if (!shows && wasShown && Combat.BarrierShellRule.EndedEarly(lastEndMs, PhotonNetwork.ServerTimestamp))
            {
                brokeAt = now;
                if (look.barrierBreakSound != null && AudioManager.Instance != null && (gate == null || gate.Shown))
                    AudioManager.Instance.Play3D(look.barrierBreakSound, transform.position);
            }
            wasShown = shows;
            if (shows)
                lastEndMs = source.BarrierEndServerMs;

            float breaking = (now - brokeAt) / BreakSeconds;
            bool visible = shows || (breaking >= 0f && breaking < 1f);
            if (shell.gameObject.activeSelf != visible)
            {
                shell.gameObject.SetActive(visible);
                if (gate == null)
                    gate = VisibleWhenSeen.AttachToCaster(gameObject, body);
                gate?.RefreshRenderers();
            }
            if (!visible)
                return;

            float alpha = shows ? Mathf.Clamp01((now - shownAt) / FadeInSeconds) : 1f - breaking;
            float scale = shows ? 1f : 1f + BreakGrowth * breaking;
            shell.localScale = Vector3.one * scale;
            shell.localRotation = Quaternion.Euler(0f, now * TurnDegreesPerSecond, 0f);
            Color ice = VisualTint.WithAlpha(look.totemIceColor, alpha * 0.85f);
            for (int i = 0; i < lines.Length; i++)
                TotemLook.Tint(lines[i], block, ice, look.totemGlow);
        }
    }
}
