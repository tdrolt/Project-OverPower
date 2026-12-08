using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The controlled drone's tag dart on every screen: a short bright streak in his team's colour flying from the drone along the dart's line, with its
    /// sound. End stops it where the caster's client found it stopped (a wall, or the enemy it tagged) with a small flash ring; a dart
    /// never ended gives up at its range.
    /// </summary>
    public sealed class DroneDartView : MonoBehaviour
    {
        private const float FlashSeconds = 0.25f;
        private const float FlashRadius = 0.6f;
        private const int FlashSegments = 24;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color colour;
        private Vector3 origin, direction;
        private float speed, range, startedAt, endedAt = -1f;
        private LineRenderer streak, flash;
        private MaterialPropertyBlock block;

        public static DroneDartView Begin(UiTheme theme, int abilityId, int casterTeam, Vector3 origin, Vector3 direction, float speed, float range,
                                          float secondsLate)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Drone Dart");
            root.transform.position = origin;
            DroneDartView view = root.AddComponent<DroneDartView>();
            view.look = look;
            view.colour = TowerLookRules.GlowKeepingHue(LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.Team), 3f);
            view.origin = origin;
            view.direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
            view.speed = speed;
            view.range = range;
            view.startedAt = Time.time - secondsLate;
            view.block = new MaterialPropertyBlock();
            view.streak = view.Line("Streak", look.droneDartWidth);
            view.streak.useWorldSpace = true;
            view.streak.positionCount = 2;
            view.streak.widthCurve = AnimationCurve.Linear(0f, 0.25f, 1f, 1f);
            if (look.droneDartSound != null && AudioManager.Instance != null && secondsLate < 0.5f)
                AudioManager.Instance.Play3D(look.droneDartSound, origin);
            view.LateUpdate();
            return view;
        }

        /// <summary>The dart stopped here: the streak ends on the spot and a flash ring opens.</summary>
        public void End(Vector3 at)
        {
            if (endedAt >= 0f)
                return;
            endedAt = Time.time;
            transform.position = at;
            streak.enabled = false;
            flash = Line("Flash", look.droneDartWidth * 0.6f);
            flash.transform.rotation = Quaternion.LookRotation(-direction);
            flash.alignment = LineAlignment.TransformZ;
        }

        private LineRenderer Line(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.View;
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
            if (endedAt >= 0f)
            {
                float share = (Time.time - endedAt) / FlashSeconds;
                if (share >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                VisualTint.FillFlatCircle(flash, Mathf.Lerp(0.1f, FlashRadius, share), FlashSegments);
                Tint(flash, VisualTint.WithAlpha(colour, 1f - share));
                return;
            }

            float travelled = Mathf.Min(range, Mathf.Max(0f, Time.time - startedAt) * speed);
            Vector3 head = origin + direction * travelled;
            Vector3 tail = origin + direction * Mathf.Max(0f, travelled - look.droneDartLength);
            transform.position = head;
            streak.SetPosition(0, tail);
            streak.SetPosition(1, head);
            Tint(streak, colour);
            if (travelled >= range)
                End(head);
        }
    }
}
