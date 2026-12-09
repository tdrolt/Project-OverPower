using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Bouncey Bruno's Portals (card B5) as pure decisions: where a pad may go, which rounds pass, where along a step a round crosses a
    /// pad and where it comes out of the other, and how every screen tells a trip from a walk. All flat (XZ): pads lie on the floor and
    /// rounds fly above them.
    /// </summary>
    public static class PortalPadRules
    {
        // Float slack on the reach checks; not a design number.
        private const float Slack = 0.001f;

        /// <summary>Where the next pad goes: the cursor point pulled to within Max From Caster of him and, for the second pad, to within Max
        /// Apart of the first. False (nothing placed) when the first pad lies so far behind him that no point satisfies both, or when the
        /// second would overlap the first (closer than minApart).</summary>
        public static bool TryPlace(Vector3 caster, Vector3 cursor, bool hasFirst, Vector3 first, float maxFromCaster, float maxApart,
                                    float minApart, out Vector3 point)
        {
            point = PullWithin(cursor, caster, maxFromCaster);
            if (!hasFirst)
                return true;

            point = PullWithin(point, first, maxApart);
            float apart = Flat(point - first).magnitude;
            return Flat(point - caster).magnitude <= maxFromCaster + Slack && apart >= minApart;
        }

        /// <summary>Only bullets pass a pair: a weapon's round that does not explode. Rockets, the hook and every ability shot stop or fly on.</summary>
        public static bool RoundPasses(bool isWeaponShot, bool explodes) => isWeaponShot && !explodes;

        /// <summary>Only the pads' owner's own rounds come out with one more bounce; everyone else's just pass through.</summary>
        public static bool GainsBounce(int shooterActor, int padOwnerActor) => padOwnerActor >= 0 && shooterActor == padOwnerActor;

        /// <summary>
        /// How far along this step (metres from its start) the round reaches its nearest approach to a pad's centre while inside the pad's
        /// circle; -1 when it does not this step. A round is "through" a pad at the middle of its chord, so every frame rate cuts at the same
        /// point. startsThisStep: the round's first step, where a nearest approach behind the muzzle (fired from inside the pad) counts at 0.
        /// </summary>
        public static float CrossingDistance(Vector3 from, Vector3 direction, float step, Vector3 padCentre, float padRadius, bool startsThisStep)
        {
            Vector3 flatDirection = Flat(direction);
            float flatLength = flatDirection.magnitude;
            if (flatLength < 0.0001f || step <= 0f)
                return -1f;

            // Metres along the 3D path per metre along the floor: a round climbing or dropping covers the same ground in more path.
            float pathPerFlat = direction.magnitude / flatLength;
            Vector3 heading = flatDirection / flatLength;
            Vector3 toCentre = Flat(padCentre - from);
            float along = Vector3.Dot(toCentre, heading) * pathPerFlat;
            if (along < 0f && startsThisStep)
                along = 0f;
            if (along < 0f || along >= step)
                return -1f;

            Vector3 nearest = Flat(from) + heading * (along / pathPerFlat);
            return Flat(padCentre - nearest).sqrMagnitude <= padRadius * padRadius ? along : -1f;
        }

        /// <summary>Where a round crossing the entry pad at <paramref name="at"/> comes out: at the same place on the exit pad (the same side
        /// and distance from its centre) and at the round's own height above the floor.</summary>
        public static Vector3 ExitPoint(Vector3 at, Vector3 entryCentre, Vector3 exitCentre) => exitCentre + (at - entryCentre);

        /// <summary>True when a body seen at <paramref name="before"/> one frame and <paramref name="after"/> the next went through the pair:
        /// it stood on one pad and now stands on the other. reach: pad radius plus the body's own radius.</summary>
        public static bool IsTrip(Vector3 before, Vector3 after, Vector3 padA, Vector3 padB, float reach)
        {
            return (On(before, padA, reach) && On(after, padB, reach) && !On(after, padA, reach))
                || (On(before, padB, reach) && On(after, padA, reach) && !On(after, padB, reach));
        }

        /// <summary>True once a pad (or a lone first pad) has stood its whole time.</summary>
        public static bool Expired(float age, float lifetimeSeconds) => age >= lifetimeSeconds;

        private static bool On(Vector3 body, Vector3 pad, float reach) => Flat(body - pad).sqrMagnitude <= reach * reach;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static Vector3 PullWithin(Vector3 point, Vector3 centre, float reach)
        {
            Vector3 offset = Flat(point - centre);
            float distance = offset.magnitude;
            if (distance <= reach || distance < 0.0001f)
                return point;
            Vector3 pulled = centre + offset / distance * reach;
            return new Vector3(pulled.x, point.y, pulled.z);
        }
    }
}
