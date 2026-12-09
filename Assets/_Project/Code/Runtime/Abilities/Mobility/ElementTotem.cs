using System.Collections.Generic;
using UnityEngine;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>The element totem's aura numbers, handed over from ElementTotemAbility (their one home) when it is placed.</summary>
    public struct TotemAura
    {
        public float FireDamagePerSecond;
        public float FireRadius;
        public float EarthSlow;
        public float EarthRadius;
        public float IcePulseSeconds;
        public float IceRadius;
        public float IceShare;
        public float IceSeconds;
        public int IceCharges;
        public float IceAfterSeconds;

        public float RadiusOf(TotemElement element) =>
            element == TotemElement.Fire ? FireRadius : element == TotemElement.Earth ? EarthRadius : element == TotemElement.Ice ? IceRadius : 0f;
    }

    /// <summary>
    /// One of Tobias's element totems on this client (card B8). Every client places its own from the cast and runs its aura: Fire burns
    /// enemies near it, Earth slows them, Ice gives allies near it (Tommy too) a barrier charge every few seconds. Damage and statuses are
    /// victim-side like all of them (ApplyDamage and ApplyStatus act only on the victim's own client). It cannot be hit and outlives
    /// his death; placing the next one removes it.
    /// What a later piece reads (his element shot, the ultimate): LiveFor(actor) is the totem that is out for that player on this client,
    /// with its Element, Position, SecondsLeft and Aura, and KeepFor to hold it for longer.
    /// </summary>
    public sealed class ElementTotem : MonoBehaviour
    {
        // Not a design number: how often the aura looks for bodies; the damage a second is spread over these ticks.
        private const float TickSeconds = 0.25f;

        // Not a design number: the slow is renewed every tick and lasts a little longer, so standing in it never flickers.
        private const float SlowHoldTicks = 2f;

        // Not a design number: the aura looks this far above its floor for a body.
        private const float BodyHeight = 2f;

        private const int MaxOverlapColliders = 32;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];
        private static readonly Dictionary<int, ElementTotem> Live = new Dictionary<int, ElementTotem>();

        private readonly HashSet<IDamageable> seen = new HashSet<IDamageable>();
        /// <summary>Ice: the charges this totem has given each ally so far, by actor.</summary>
        private readonly Dictionary<int, int> chargesGiven = new Dictionary<int, int>();

        private TotemAura aura;
        private int abilityId;
        private int ownerActor;
        private int ownerTeam;
        private int placedMs;
        private float endsAt;
        private float nextTickAt;
        private float lastTickAt;
        private float lastPulseAt = float.NegativeInfinity;
        private ElementTotemView view;

        public TotemElement Element { get; private set; } = TotemElement.None;
        public int OwnerActor => ownerActor;
        public int OwnerTeam => ownerTeam;
        public int AbilityId => abilityId;
        public int PlacedMs => placedMs;
        public Vector3 Position => transform.position;
        public float SecondsLeft => Mathf.Max(0f, endsAt - Time.time);
        public TotemAura Aura => aura;

        /// <summary>Raised on this client each time the Ice totem gives its barrier (the view's pulse ring).</summary>
        public event System.Action Pulsed;

        /// <summary>The element totem that is out for this player on this client, or null.</summary>
        public static ElementTotem LiveFor(int actor) => Live.TryGetValue(actor, out ElementTotem totem) && totem != null ? totem : null;

        public static ElementTotem Place(UiTheme theme, int abilityId, int ownerActor, int ownerTeam, TotemElement element, Vector3 at,
                                         Vector3 thrownFrom, bool tossed, float seconds, TotemAura aura, int placedMs)
        {
            LiveFor(ownerActor)?.Remove(); // one element totem at a time
            if (seconds <= 0f || element == TotemElement.None)
                return null;

            var go = new GameObject("Element Totem (" + element + ")");
            go.transform.position = at;
            ElementTotem totem = go.AddComponent<ElementTotem>();
            totem.Element = element;
            totem.abilityId = abilityId;
            totem.ownerActor = ownerActor;
            totem.ownerTeam = ownerTeam;
            totem.aura = aura;
            totem.placedMs = placedMs;
            totem.endsAt = Time.time + seconds;
            totem.nextTickAt = Time.time;
            totem.lastTickAt = Time.time - TickSeconds;
            Live[ownerActor] = totem;
            totem.view = ElementTotemView.Build(totem, theme, thrownFrom, tossed);
            return totem;
        }

        /// <summary>Holds the totem until at least this many seconds from now (an ultimate cast on it).</summary>
        public void KeepFor(float seconds) => endsAt = Mathf.Max(endsAt, Time.time + Mathf.Max(0f, seconds));

        public void Remove()
        {
            if (Live.TryGetValue(ownerActor, out ElementTotem live) && live == this)
                Live.Remove(ownerActor);
            if (this != null)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Live.TryGetValue(ownerActor, out ElementTotem live) && live == this)
                Live.Remove(ownerActor);
        }

        private void Update()
        {
            float now = Time.time;
            if (now >= endsAt)
            {
                Remove();
                return;
            }
            if (now < nextTickAt)
                return;
            nextTickAt = now + TickSeconds;
            // The burn pays for the time since the last tick, so frames that land a little late never cost damage.
            float elapsed = Mathf.Min(now - lastTickAt, TickSeconds * 2f);
            lastTickAt = now;

            bool pulse = Element == TotemElement.Ice && TotemAuraRule.PulseDue(lastPulseAt, now, aura.IcePulseSeconds);
            if (pulse)
            {
                lastPulseAt = now;
                Pulsed?.Invoke();
            }
            if (Element != TotemElement.Ice || pulse)
                TouchBodies(elapsed);
        }

        private void TouchBodies(float elapsed)
        {
            float radius = aura.RadiusOf(Element);
            Vector3 centre = transform.position;
            int count = Physics.OverlapCapsuleNonAlloc(centre, centre + Vector3.up * BodyHeight, radius, OverlapBuffer, ~0,
                                                       QueryTriggerInteraction.Ignore);
            seen.Clear();
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i] != null ? OverlapBuffer[i].GetComponentInParent<IDamageable>() : null;
                if (target == null || target is IStructure || !target.IsAlive || !seen.Add(target))
                    continue;
                Vector3 bodyAt = ((Component)target).transform.position;
                if (!TotemAuraRule.Inside(centre, bodyAt, radius))
                    continue;
                bool ally = FriendlyFire.IsSelfOrTeammate(ownerActor, target.ActorNumber, ownerTeam, target.TeamId);
                Touch(target, ally, bodyAt, elapsed);
            }
        }

        private void Touch(IDamageable target, bool ally, Vector3 bodyAt, float elapsed)
        {
            // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
            IStatusReceiver receiver = ((Component)target).GetComponentInParent<IStatusReceiver>();
            switch (Element)
            {
                case TotemElement.Fire:
                    if (!ally)
                        target.ApplyDamage(PlacedEffects.TotemBurn(aura.FireDamagePerSecond * elapsed, ownerActor, ownerTeam, bodyAt, abilityId, placedMs));
                    break;
                case TotemElement.Earth:
                    if (!ally)
                        receiver?.ApplyStatus(PlacedEffects.TotemSlow(TickSeconds * SlowHoldTicks, aura.EarthSlow, abilityId, placedMs), ownerActor);
                    break;
                case TotemElement.Ice:
                    if (ally)
                    {
                        chargesGiven.TryGetValue(target.ActorNumber, out int given);
                        if (!TotemAuraRule.GivesCharge(given, aura.IceCharges))
                            break;
                        chargesGiven[target.ActorNumber] = given + 1;
                        float seconds = TotemAuraRule.ChargeSeconds(given + 1, aura.IceCharges, SecondsLeft, aura.IcePulseSeconds, aura.IceSeconds, aura.IceAfterSeconds);
                        receiver?.ApplyStatus(PlacedEffects.TotemBarrier(seconds, aura.IceShare, aura.IceCharges, abilityId, placedMs), ownerActor);
                    }
                    break;
            }
        }
    }
}
