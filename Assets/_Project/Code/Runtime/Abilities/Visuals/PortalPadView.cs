using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// What one of Bruno's portal pads looks like, on every screen (enemies use them too, so everyone sees them): the gate look of today's
    /// portal (see-through hexagon floor, bright frame at the real edge, a turning hexagon inside) in the colour of the Portals row of the
    /// look table, and from the second pad a line on the floor to the first, pulsing gently. Both blink through the Arena Look's Pad Ending
    /// Blink Seconds. Also the one place a round's pass through a pair is shown: a flash at both ends (PadFlash), where my team can see it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortalPadView : MonoBehaviour, IDeployableView
    {
        private const int GateSides = 6;
        private const float LinkLift = 0.04f; // just above the floor; not a look number
        private const float PulseSpeed = 3f; // radians a second; not a look number
        private const float BlinkSpeed = 12f; // radians a second; not a look number

        [SerializeField, Tooltip("Team colours and the Arena Look - Assets/_Project/Design/Settings/UiTheme.asset.")]
        private UiTheme theme;

        [SerializeField, Tooltip("Which row of the Arena Look table colours this pad: the Portals ability's id.")]
        private int abilityId = 37;

        [SerializeField, Tooltip("The see-through hexagon floor of the pad. It is the pad's own Visual, so it is scaled to the pad's size.")]
        private Renderer footprint;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the pad's hexagon floor: low, so whoever stands on it stays visible.")]
        private float footprintOpacity = 0.3f;

        [SerializeField, Tooltip("The bright hexagon frame at the pad's real edge.")]
        private LineRenderer rim;

        [SerializeField, Tooltip("The thinner hexagon inside the frame that turns slowly.")]
        private LineRenderer innerHex;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the frame and the turning hexagon.")]
        private float rimOpacity = 0.95f;

        [SerializeField, Tooltip("Shown only on the screen of the player who placed this pad.")]
        private GameObject ownerBeacon;

        [SerializeField, Tooltip("The floating diamond inside the owner beacon.")]
        private Renderer beacon;

        [SerializeField, Tooltip("The thin stem under the diamond.")]
        private Renderer stem;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the stem.")]
        private float stemOpacity = 0.6f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static UiTheme flashTheme;
        private static bool listening;

        private PortalPad pad;
        private Color team;
        private LineRenderer link;
        private MaterialPropertyBlock linkBlock;
        private MaterialPropertyBlock block;
        private float shownAlpha = -1f;

        public void OnDeployablePlaced(NetworkedDeployable deployable)
        {
            pad = deployable as PortalPad;
            if (pad == null)
                return;

            ListenForRounds(theme);
            team = theme != null ? LookColours.ForAbility(theme, abilityId, deployable.OwnerTeam, LookFamily.Team) : Color.white;
            ArenaLook look = theme != null ? theme.arenaLook : null;
            VisualTint.FillFlatCircle(rim, pad.Radius, GateSides);
            if (rim != null && look != null)
                rim.startWidth = rim.endWidth = look.portalFrameWidth;
            if (innerHex != null && look != null)
            {
                VisualTint.FillFlatCircle(innerHex, pad.Radius * look.portalInnerScale, GateSides);
                innerHex.startWidth = innerHex.endWidth = look.portalInnerWidth;
            }
            block = new MaterialPropertyBlock();
            Paint(1f);

            if (ownerBeacon != null)
                ownerBeacon.SetActive(PhotonNetwork.LocalPlayer != null && PhotonNetwork.LocalPlayer.ActorNumber == deployable.OwnerActor);

            if (pad.Role == 1 && look != null && look.fxAlpha != null)
                link = BuildLink(look);
        }

        private LineRenderer BuildLink(ArenaLook look)
        {
            var go = new GameObject("Pad Link");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = look.padLinkWidth;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            VisualTint.SetLineColor(line, Color.white);
            linkBlock = new MaterialPropertyBlock();
            return line;
        }

        private void LateUpdate()
        {
            if (pad == null || theme == null || theme.arenaLook == null)
                return;
            ArenaLook look = theme.arenaLook;

            if (innerHex != null)
                innerHex.transform.localRotation = Quaternion.Euler(90f, PortalGateLook.InnerYaw(PhotonNetwork.ServerTimestamp, look.portalInnerTurnSpeed), 0f);

            // The last seconds blink so everyone sees the pair is about to go.
            float left = pad.SecondsLeft;
            float alpha = left < look.padEndingBlinkSeconds ? 0.35f + 0.65f * Mathf.Abs(Mathf.Cos(Time.time * BlinkSpeed)) : 1f;
            if (!Mathf.Approximately(alpha, shownAlpha))
                Paint(alpha);

            if (link == null)
                return;
            PortalPad partner = pad.Partner;
            link.enabled = partner != null;
            if (partner == null)
                return;
            Vector3 lift = Vector3.up * LinkLift;
            Vector3 toPartner = partner.transform.position - transform.position;
            toPartner.y = 0f;
            Vector3 edge = toPartner.sqrMagnitude > 0.0001f ? toPartner.normalized * pad.Radius : Vector3.zero;
            link.SetPosition(0, transform.position + edge + lift);
            link.SetPosition(1, partner.transform.position - edge + lift);
            float pulse = look.padLinkAlpha + (1f - look.padLinkAlpha) * 0.5f * (1f + Mathf.Sin(Time.time * PulseSpeed));
            linkBlock.SetColor(BaseColorId, VisualTint.WithAlpha(team, pulse * alpha));
            link.SetPropertyBlock(linkBlock);
        }

        private void Paint(float alpha)
        {
            shownAlpha = alpha;
            VisualTint.SetMeshColor(footprint, block, VisualTint.WithAlpha(team, footprintOpacity * alpha));
            VisualTint.SetMeshColor(beacon, block, VisualTint.WithAlpha(team, alpha));
            VisualTint.SetMeshColor(stem, block, VisualTint.WithAlpha(team, stemOpacity * alpha));
            VisualTint.SetLineColor(rim, VisualTint.WithAlpha(team, rimOpacity * alpha));
            VisualTint.SetLineColor(innerHex, VisualTint.WithAlpha(team, rimOpacity * alpha));
        }

        private static void ListenForRounds(UiTheme theme)
        {
            if (theme != null)
                flashTheme = theme;
            if (listening)
                return;
            listening = true;
            PortalPadField.RoundPassed += ShowRoundPassed;
        }

        /// <summary>Every client, every round through a pair: a flash where it went in and where it came out, in the shooter's shot
        /// colour, each where my team can see it (like an impact flash).</summary>
        private static void ShowRoundPassed(Vector3 entry, Vector3 exit, int shooterTeam)
        {
            if (flashTheme == null || flashTheme.arenaLook == null)
                return;
            Color colour = flashTheme.ShotColorFor(shooterTeam);
            foreach (PortalPad p in PortalPad.All)
            {
                if (p == null)
                    continue;
                bool near = Flat(p.transform.position - entry) <= p.Radius * p.Radius || Flat(p.transform.position - exit) <= p.Radius * p.Radius;
                if (near && TeamSight.ShotShownAt(shooterTeam, p.transform.position))
                    PadFlash.Play(p.transform.position, p.Radius, colour, flashTheme.arenaLook);
            }
        }

        private static float Flat(Vector3 v) => v.x * v.x + v.z * v.z;
    }
}
