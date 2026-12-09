using System.Collections.Generic;
using Overpower.Combat;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// One of Bouncey Bruno's two portal pads (card B5): a networked circle on the floor, usable by every team. Its pair is the other pad
    /// with the same owner and pair number; once both stand, the pair goes into PortalPadField (rounds) and PortalPadTraveller finds it
    /// (players). Pairing is a per-client registry built from the instantiations, like Portal's. Time: a lone first pad stands Lifetime
    /// seconds from its placement, a pair Lifetime from the second pad's; only the owner's copy destroys (RequestDestroy).
    /// Instantiation data: { diameter, pair number * 2 + role (0 first, 1 second), channel seconds, lifetime seconds }.
    /// </summary>
    public sealed class PortalPad : NetworkedDeployable
    {
        // Pair keys are unique in the room: the owner's actor number times this plus the pair number. Not a design number.
        private const int KeysPerActor = 1 << 16;

        [SerializeField, Tooltip("The see-through floor of the pad, scaled sideways to the pad's size when it is placed. The real size travels " +
                 "with the placement (Portals ability, Pad Diameter); this only previews it in the Editor.")]
        private Transform visual;

        private static readonly List<PortalPad> all = new List<PortalPad>();

        /// <summary>Every pad THIS client knows, any owner.</summary>
        public static IReadOnlyList<PortalPad> All => all;

        public float Diameter { get; private set; } = 2f;
        public float Radius => Diameter * 0.5f;
        public int PairNumber { get; private set; }

        /// <summary>0 for the first pad of a pair, 1 for the second.</summary>
        public int Role { get; private set; }

        public float ChannelSeconds { get; private set; }
        public float PadLifetimeSeconds { get; private set; }
        public int PairKey => OwnerActor * KeysPerActor + PairNumber;

        /// <summary>The other pad of this pair on this client, or null while this one stands alone.</summary>
        public PortalPad Partner { get; private set; }

        // Time.time at which this pad was ORIGINALLY placed, from the deployable's Age (a late joiner's copy included).
        private float placedAt;

        /// <summary>Seconds the pair (or this lone pad) has left before it goes.</summary>
        public float SecondsLeft
        {
            get
            {
                float started = Partner != null ? Mathf.Max(placedAt, Partner.placedAt) : placedAt;
                return PadLifetimeSeconds - (Time.time - started);
            }
        }

        protected override void OnPlaced(object[] data, PhotonMessageInfo info)
        {
            if (data != null && data.Length >= 4)
            {
                Diameter = (float)data[0];
                int packed = (int)data[1];
                PairNumber = packed >> 1;
                Role = packed & 1;
                ChannelSeconds = (float)data[2];
                PadLifetimeSeconds = (float)data[3];
            }
            else
            {
                Debug.LogError($"[PortalPad] {name} was placed without its instantiation data; it pairs with nothing.");
                PairNumber = -1;
            }

            placedAt = Time.time - (float)Age;
            if (visual != null)
                visual.localScale = new Vector3(Diameter, visual.localScale.y, Diameter);

            all.Add(this);
            foreach (PortalPad other in all)
            {
                if (other == this || other.OwnerActor != OwnerActor || other.PairNumber != PairNumber || other.Role == Role || PairNumber < 0)
                    continue;
                Partner = other;
                other.Partner = this;
                PortalPad first = Role == 0 ? this : other;
                PortalPad second = Role == 0 ? other : this;
                PortalPadField.Add(new PortalPadField.Pair(PairKey, first.transform.position, second.transform.position, Radius, OwnerActor));
            }
        }

        private void Update()
        {
            if (PortalPadRules.Expired(PadLifetimeSeconds - SecondsLeft, PadLifetimeSeconds))
            {
                if (IsOwnerClient && PairNumber >= 0)
                    RequestDestroy();
            }
        }

        private void OnDestroy()
        {
            all.Remove(this);
            if (Partner != null)
            {
                PortalPadField.Remove(PairKey);
                Partner.Partner = null;
            }
        }

        /// <summary>The owner's pads on this client.</summary>
        public static void CollectOwnedBy(int actor, List<PortalPad> into)
        {
            into.Clear();
            foreach (PortalPad pad in all)
                if (pad != null && pad.OwnerActor == actor)
                    into.Add(pad);
        }
    }
}
