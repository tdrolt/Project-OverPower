using Overpower.Arena;
using Overpower.Combat;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Lazer Larry's Trap: the mine's dark puck with two jaws of glowing teeth in Larry's team colour lying open round it. It flies
    /// from Larry's hand in an arc (look only: the trap is placed at once), blinks while it arms, then TrapRule decides each
    /// viewer's look: a ghost for his team, hidden from an enemy further than Enemy See Radius. On the snap the jaws jump to the
    /// caught body's feet and shut with a snap sound, stay shut for the hold, then fade. Visual only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrapView : MonoBehaviour, IDeployableView
    {
        private const float ClosedDegrees = 55f; // shut at a slant round the legs, so the teeth still read from the top-down camera
        private const float ToothDepth = 0.3f;   // how far each tooth points in, as a share of the jaw's radius

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("Team colours and the Arena Look (the jaws' numbers and the sounds) - Assets/_Project/Design/Settings/UiTheme.asset.")]
        private UiTheme theme;

        [SerializeField, Tooltip("Which row of the Arena Look table colours this trap: the Trap ability's id.")]
        private int abilityId = 32;

        [SerializeField, Tooltip("The dark parts: the puck.")]
        private Renderer[] bodyParts;

        [SerializeField, Tooltip("Colour of the dark parts.")]
        private Color bodyColor = new Color(0.1f, 0.1f, 0.12f, 1f);

        [SerializeField, Tooltip("The parts drawn in the owner's team colour: the light on the cap.")]
        private Renderer[] teamParts;

        [SerializeField, Tooltip("The trap's Visual: the container on the floor that flies in on the toss and blinks while arming.")]
        private Transform visualRoot;

        [SerializeField, Tooltip("The see-through material the puck switches to for Larry's own team once the trap is armed (a ghost).")]
        private Material ghostMaterial;

        [SerializeField, Range(0f, 1f), Tooltip("How see-through the ghost is for Larry's own team once armed: lower is fainter.")]
        private float ghostAlpha = 0.35f;

        private Trap trap;
        private ArenaLook look;
        private Color teamColor = Color.white;
        private MaterialPropertyBlock block;
        private Transform jaws;
        private Transform[] jawHinges;
        private LineRenderer[] jawLines;
        private Vector3 restPosition;
        private Vector3 tossFrom;
        private bool tossing;
        private bool snapShown;
        private MineVisibility lastVisibility = (MineVisibility)(-1);

        public void OnDeployablePlaced(NetworkedDeployable deployable)
        {
            trap = deployable as Trap;
            look = theme != null ? theme.arenaLook : null;
            if (trap == null || look == null || visualRoot == null)
                return;

            teamColor = LookColours.ForAbility(theme, abilityId, deployable.OwnerTeam, LookFamily.Team);
            block = new MaterialPropertyBlock();
            foreach (Renderer part in bodyParts)
                VisualTint.SetMeshColor(part, block, bodyColor);
            foreach (Renderer part in teamParts)
                VisualTint.SetMeshColor(part, block, teamColor);
            BuildJaws();

            // The toss: from the thrower's hand to the floor, only for a trap this client sees placed (never a late joiner's old one).
            restPosition = visualRoot.position;
            PhotonView thrower = PlayerLookup.GetPhotonViewFor(deployable.OwnerActor);
            tossing = thrower != null && trap.SecondsSincePlaced < look.trapTossSeconds;
            if (tossing)
            {
                tossFrom = thrower.transform.position + Vector3.up;
                visualRoot.position = tossFrom;
            }
        }

        private void BuildJaws()
        {
            jaws = new GameObject("Jaws").transform;
            jaws.SetParent(visualRoot, false);
            jaws.localPosition = Vector3.up * 0.02f;
            jawHinges = new Transform[2];
            jawLines = new LineRenderer[2];
            int teeth = Mathf.Max(2, look.trapTeethPerJaw);
            var colourBlock = new MaterialPropertyBlock();
            colourBlock.SetColor(BaseColorId, TowerLookRules.GlowKeepingHue(teamColor, look.trapJawGlow));
            for (int j = 0; j < 2; j++)
            {
                // Each jaw is half a ring of teeth, hinged on the line through the middle: one on each side.
                var hinge = new GameObject(j == 0 ? "Jaw A" : "Jaw B").transform;
                hinge.SetParent(jaws, false);
                hinge.localRotation = Quaternion.Euler(0f, j * 180f, 0f);
                var line = hinge.gameObject.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.sharedMaterial = look.fxAlpha;
                line.alignment = LineAlignment.View;
                line.widthMultiplier = look.trapJawWidth;
                line.numCornerVertices = 0;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                int points = teeth * 2 + 1;
                line.positionCount = points;
                for (int k = 0; k < points; k++)
                {
                    float angle = Mathf.PI * k / (points - 1);
                    float radius = look.trapJawRadius * (k % 2 == 1 ? 1f - ToothDepth : 1f);
                    line.SetPosition(k, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                }
                VisualTint.SetLineColor(line, Color.white);
                line.SetPropertyBlock(colourBlock);
                jawHinges[j] = hinge;
                jawLines[j] = line;
            }
        }

        private void LateUpdate()
        {
            if (trap == null || look == null || visualRoot == null || jaws == null)
                return;

            if (trap.Detonated)
            {
                ShowSnap();
                return;
            }

            Toss();
            ApplyVisibility(TrapRule.VisibilityFor(LocalTeam(), trap.OwnerTeam, trap.SecondsSincePlaced >= trap.ArmDelaySeconds,
                LocalBodyDistance(), trap.EnemySeeRadius));
        }

        private void Toss()
        {
            if (!tossing)
                return;
            float t = look.trapTossSeconds > 0f ? Mathf.Clamp01(trap.SecondsSincePlaced / look.trapTossSeconds) : 1f;
            Vector3 along = Vector3.Lerp(tossFrom, restPosition, t);
            visualRoot.position = along + Vector3.up * (look.trapTossHeight * 4f * t * (1f - t));
            if (t < 1f)
                return;
            tossing = false;
            visualRoot.position = restPosition;
            if (look.trapLandSound != null && AudioManager.Instance != null && lastVisibility != MineVisibility.Hidden)
                AudioManager.Instance.Play3D(look.trapLandSound, restPosition);
        }

        /// <summary>The jaws jump to the caught body's feet, shut, hold, then fade; the puck is gone. Drawn for Larry's team always and
        /// for anyone else who sees the spot (the held player always does: it is at their feet).</summary>
        private void ShowSnap()
        {
            Vector3 at = new Vector3(trap.SnapPoint.x, restPosition.y, trap.SnapPoint.z);
            if (!snapShown)
            {
                snapShown = true;
                tossing = false;
                visualRoot.position = restPosition;
                foreach (Renderer part in bodyParts)
                    if (part != null) part.enabled = false;
                foreach (Renderer part in teamParts)
                    if (part != null) part.enabled = false;
                jaws.position = at + Vector3.up * 0.02f;
                bool seen = TeamSight.ShotShownAt(trap.OwnerTeam, at + Vector3.up);
                if (seen && look.trapSnapSound != null && AudioManager.Instance != null)
                    AudioManager.Instance.Play3D(look.trapSnapSound, at);
            }

            float since = Time.time - trap.SnappedAt;
            float shut = Mathf.Clamp01(since / look.trapSnapSeconds);
            float fade = Mathf.Clamp01((since - trap.HoldSeconds) / look.trapFadeSeconds);
            bool shown = fade < 1f && TeamSight.ShotShownAt(trap.OwnerTeam, at + Vector3.up);
            for (int j = 0; j < 2; j++)
            {
                jawHinges[j].localRotation = Quaternion.Euler(0f, j * 180f, 0f) * Quaternion.Euler(-ClosedDegrees * shut, 0f, 0f);
                jawLines[j].enabled = shown;
                VisualTint.SetLineColor(jawLines[j], VisualTint.WithAlpha(Color.white, 1f - fade));
            }
        }

        /// <summary>Puts the puck and jaws into one of the trap's looks: Visible, a faded Ghost, or Hidden.</summary>
        private void ApplyVisibility(MineVisibility visibility)
        {
            if (visibility == lastVisibility)
                return;
            lastVisibility = visibility;
            bool shown = visibility != MineVisibility.Hidden;
            float alpha = visibility == MineVisibility.Ghost ? ghostAlpha : 1f;
            foreach (Renderer part in bodyParts)
            {
                if (part == null)
                    continue;
                part.enabled = shown;
                if (visibility == MineVisibility.Ghost && ghostMaterial != null)
                    part.sharedMaterial = ghostMaterial;
                VisualTint.SetMeshColor(part, block, VisualTint.WithAlpha(bodyColor, alpha));
            }
            foreach (Renderer part in teamParts)
                if (part != null)
                    part.enabled = shown;
            foreach (LineRenderer line in jawLines)
            {
                line.enabled = shown;
                VisualTint.SetLineColor(line, VisualTint.WithAlpha(Color.white, alpha));
            }
        }

        private static int LocalTeam() =>
            PhotonNetwork.LocalPlayer != null && Teams.TryGetTeam(PhotonNetwork.LocalPlayer, out int team) ? team : -1;

        /// <summary>How far the local player's body is from the trap on the floor; far away when there is no body (a spectator).</summary>
        private float LocalBodyDistance()
        {
            PhotonView local = PhotonNetwork.LocalPlayer != null ? PlayerLookup.GetPhotonViewFor(PhotonNetwork.LocalPlayer.ActorNumber) : null;
            if (local == null)
                return float.MaxValue;
            Vector3 d = local.transform.position - trap.transform.position;
            return new Vector2(d.x, d.z).magnitude;
        }
    }
}
