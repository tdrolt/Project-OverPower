using Overpower.Arena;
using Overpower.Combat;
using Overpower.Net;
using Overpower.UI;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Lets every player use Bouncey Bruno's portal pads (card B5), whoever's they are. On the machine that runs the body (a bot's on the
    /// host): stand on a pad of a complete pair for its Channel Seconds and you travel to the other (PlayerDisplacement.TeleportTo), with the
    /// same channel, arrival latch, exit check and gates as today's portal; travelling is movement, so Grounded or a trap's hold stops it.
    /// The local human sees a ring fill on the pad while they wait. On every copy: a body that jumps from one pad of a pair to the other
    /// between two frames made a trip, and both pads flash (no message needed; a remote body snaps on such a jump).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortalPadTraveller : MonoBehaviourPun
    {
        private const int RingSides = 6;
        private const float RingLift = 0.06f; // above the pad's own floor; not a look number
        private const float TripSlack = 0.5f; // metres of reach added round each pad when spotting a trip; not a look number

        private PlayerLifecycle lifecycle;
        private PlayerStatusEffects status;
        private PlayerOverheat overheat;
        private PlayerDisplacement displacement;
        private PlayerHealth health;
        private CapsuleCollider capsule;
        private Rigidbody body;

        private readonly PortalChannelState channelState = new PortalChannelState(1f);
        private PortalPad channelling;
        private LineRenderer channelRing;
        private Vector3 lastSeen;
        private bool seenBefore;

        private void Awake()
        {
            lifecycle = GetComponent<PlayerLifecycle>();
            status = GetComponent<PlayerStatusEffects>();
            overheat = GetComponent<PlayerOverheat>();
            displacement = GetComponent<PlayerDisplacement>();
            health = GetComponent<PlayerHealth>();
            capsule = GetComponent<CapsuleCollider>();
            body = GetComponent<Rigidbody>();
        }

        private void OnDisable()
        {
            channelState.Reset();
            channelling = null;
            seenBefore = false;
            ShowChannel(null, 0f);
        }

        private void Update()
        {
            Vector3 position = body != null ? body.position : transform.position;
            SpotTrip(position);

            if (!photonView.IsMine || capsule == null || displacement == null || PortalPad.All.Count == 0)
            {
                if (channelling != null)
                    OnDisable();
                return;
            }

            bool alive = lifecycle == null || lifecycle.IsAlive;
            bool stunned = status != null && status.IsStunned;
            bool silenced = overheat != null && overheat.IsSilenced;
            bool grounded = status != null && status.IsGrounded;
            bool held = status != null && status.IsHeld;
            bool canAct = CastGate.ForMovement(CastGate.ForActor(alive, stunned, silenced), grounded, movesUser: true, held) == CastBlock.None;

            PortalPad standing = StandingPad(position);
            PortalPad exit = standing != null ? standing.Partner : null;
            Vector3 arrival = exit != null ? PlayerSpaceProbe.RootOnGround(capsule, exit.transform.position) : default;
            bool canChannel = canAct && exit != null && standing.ChannelSeconds > 0f && TeleportAbility.IsRootClear(capsule, arrival, transform);
            if (standing != null)
                channelState.SetChannelSeconds(standing.ChannelSeconds);

            PortalChannelState.Result result = channelState.Tick(Time.deltaTime, standing, canChannel);
            channelling = channelState.IsChanneling ? standing : null;
            if (result == PortalChannelState.Result.Completed && displacement.TeleportTo(arrival))
                channelState.LatchArrival(exit);

            if (BodyRole.IsLocalHuman(photonView))
                ShowChannel(channelling, channelling != null ? channelState.Elapsed / Mathf.Max(0.01f, channelling.ChannelSeconds) : 0f);
        }

        /// <summary>The nearest pad of a complete pair this body touches, or null.</summary>
        private PortalPad StandingPad(Vector3 position)
        {
            PortalPad best = null;
            float bestSqr = float.MaxValue;
            foreach (PortalPad pad in PortalPad.All)
            {
                if (pad == null || pad.Partner == null || !PortalUseRules.IsOnPortal(pad.transform.position, position, pad.Radius, capsule.radius))
                    continue;
                Vector3 delta = pad.transform.position - position;
                delta.y = 0f;
                if (delta.sqrMagnitude < bestSqr)
                {
                    best = pad;
                    bestSqr = delta.sqrMagnitude;
                }
            }
            return best;
        }

        /// <summary>Every copy: a jump from one pad of a pair to the other since last frame flashes both pads in this body's team colour.</summary>
        private void SpotTrip(Vector3 position)
        {
            if (seenBefore && PortalPad.All.Count > 0)
            {
                float bodyRadius = capsule != null ? capsule.radius : 0.5f;
                foreach (PortalPadField.Pair pair in PortalPadField.Pairs)
                {
                    if (!PortalPadRules.IsTrip(lastSeen, position, pair.A, pair.B, pair.Radius + bodyRadius + TripSlack))
                        continue;
                    UiTheme theme = health != null ? health.Theme : null;
                    if (theme == null || theme.arenaLook == null)
                        break;
                    Teams.TryGetTeam(photonView.Owner, out int team);
                    Color colour = LookColours.For(LookFamily.Movement, team, theme);
                    PadFlash.Play(pair.A, pair.Radius, colour, theme.arenaLook);
                    PadFlash.Play(pair.B, pair.Radius, colour, theme.arenaLook);
                    break;
                }
            }
            lastSeen = position;
            seenBefore = true;
        }

        /// <summary>The local human's wait: a hexagon ring growing from the pad's middle to its edge as the channel fills.</summary>
        private void ShowChannel(PortalPad pad, float share)
        {
            if (pad == null)
            {
                if (channelRing != null)
                    channelRing.gameObject.SetActive(false);
                return;
            }

            UiTheme theme = health != null ? health.Theme : null;
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return;
            if (channelRing == null)
            {
                var go = new GameObject("Pad Channel Ring");
                channelRing = go.AddComponent<LineRenderer>();
                channelRing.sharedMaterial = look.fxAlpha;
                channelRing.alignment = LineAlignment.TransformZ;
                channelRing.numCornerVertices = 0;
                channelRing.shadowCastingMode = ShadowCastingMode.Off;
                channelRing.receiveShadows = false;
                channelRing.widthMultiplier = look.padChannelRingWidth;
            }
            channelRing.gameObject.SetActive(true);
            channelRing.transform.SetPositionAndRotation(pad.transform.position + Vector3.up * RingLift, Quaternion.Euler(90f, 30f, 0f));
            VisualTint.FillFlatCircle(channelRing, Mathf.Max(0.05f, pad.Radius * Mathf.Clamp01(share)), RingSides);
            Teams.TryGetTeam(photonView.Owner, out int team);
            VisualTint.SetLineColor(channelRing, VisualTint.WithAlpha(LookColours.For(LookFamily.Movement, team, theme), 1f));
        }

        private void OnDestroy()
        {
            if (channelRing != null)
                Destroy(channelRing.gameObject);
        }
    }
}
