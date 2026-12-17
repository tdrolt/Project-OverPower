using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Bots
{
    /// <summary>
    /// Where a Conquest bot goes when no fight holds it: its threatened capital, unless it is finishing a capture it keeps on with (a capital
    /// trade); the centre just before a scan after the shrink; the free zone it stands on (BotCaptureRules), or the enemy capital it stands in
    /// and may take; a zone of its team being taken close by; an enemy capital it pushes anyway (exposed, or next to the Tier II it holds);
    /// the best free zone; an enemy capital it may take with enough of its team near; else the best zone its team may capture. "Best" is the closest, a Tier III or bounty zone counted closer, a zone with enemies known near it counted
    /// further (it pushes where nobody defends), and a zone other bots of its team head for counted further (always for free zones, so
    /// they split over them; for the others only while spreading out). "from" is the bot, or the teammate it sticks with.
    /// </summary>
    public static class ConquestGoalRules
    {
        public struct Settings
        {
            public float TierThreeBonusMetres;
            public float BountyBonusMetres;
            public int PushCapitalTeammates;
            public float EnemyNearPenaltyMetres;
            public float DefendZoneMetres;
            /// <summary>Per other bot of its team heading for a zone, while spreading out; 0 otherwise.</summary>
            public float SpreadMetres;
            /// <summary>Per other bot of its team heading for a free zone, always (the larger of this and SpreadMetres counts).</summary>
            public float FreeZoneSpreadMetres;
            /// <summary>The kit version's role (None: the old bots, no role step).</summary>
            public BotRole Role;
            /// <summary>A roamer holding the centre takes an enemy Tier II with at most this many enemies known near it.</summary>
            public int RoamerPressureMaxDefenders;
            /// <summary>A laner holding its lane takes the enemy Tier II next to it with at most this many enemies known near it.</summary>
            public int LanerPushMaxDefenders;
            /// <summary>A laner whose kit holds its lane (Larry): it takes and holds its lane and never leaves it to push.</summary>
            public bool HoldsLane;
        }

        public static int Choose(IReadOnlyList<ConquestZone> zones, Vector3 from, bool centreUrgent, Settings settings)
        {
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].IsOwnCapital && zones[i].OwnCapitalThreatened) return KeptOn(zones, zones[i].Id);

            if (centreUrgent)
                for (int i = 0; i < zones.Count; i++)
                    if (zones[i].IsCentre) return zones[i].Id;

            for (int i = 0; i < zones.Count; i++)
                if (BotCaptureRules.StayOnZone(zones[i].Standing, Free(zones[i]))) return zones[i].Id;
            // A capital capture under way is finished first: it is how a team ends the game.
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].Standing && zones[i].IsEnemyCapital && zones[i].MayCapture) return zones[i].Id;

            int defend = -1;
            float defendDistance = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                ConquestZone z = zones[i];
                if (!z.OursUnderAttack) continue;
                float d = Flat(from, z.Centre);
                if (d <= settings.DefendZoneMetres && d < defendDistance) { defendDistance = d; defend = z.Id; }
            }
            if (defend >= 0) return defend;

            int forced = ClosestPush(zones, from, settings, true);
            if (forced >= 0) return forced;

            int role = ForRole(zones, from, settings);
            if (role >= 0) return role;

            int free = Best(zones, from, settings, Mathf.Max(settings.SpreadMetres, settings.FreeZoneSpreadMetres), true);
            if (free >= 0) return free;

            int push = ClosestPush(zones, from, settings, false);
            if (push >= 0) return push;

            return Best(zones, from, settings, settings.SpreadMetres, false);
        }

        /// <summary>
        /// The role's own step, after the team's emergencies: a zone in its care being taken, at any distance. Every role joins a push on an
        /// enemy capital its team may take when that team is down a player, a teammate already heads for it, or enough of its team is near it
        /// (a laner also when its lane opened it: its team took that capital's Tier II). A laner takes its lane, and once it holds the lane takes the enemy Tier II
        /// next to it when that team is down a player or leaves it bare; else it holds the lane. A roamer stays on a dead laner's lane it
        /// stands in, takes the centre, and from the centre takes an enemy Tier II when that team is down a player or leaves it bare
        /// (a team down first); else it holds the centre. -1 hands over to the plain rules (e.g. before its team holds its Tier II).
        /// </summary>
        private static int ForRole(IReadOnlyList<ConquestZone> zones, Vector3 from, Settings settings)
        {
            if (settings.Role == BotRole.None) return -1;
            int care = Closest(zones, from, z => z.OursUnderAttack && z.InMyCare);
            if (care >= 0) return care;

            bool laner = settings.Role == BotRole.Laner;
            bool holds = laner && settings.HoldsLane;
            if (!holds)
            {
                int push = Closest(zones, from, z => z.IsEnemyCapital && z.MayCapture
                    && ((laner && z.LanePush) || z.OwnerTeamDown || z.TeammatesHeading >= 1 || z.TeammatesNear >= settings.PushCapitalTeammates));
                if (push >= 0) return push;
            }

            if (laner)
            {
                int lane = IndexOf(zones, z => z.IsMyLane);
                if (lane < 0) return -1;
                if (!zones[lane].Ours) return zones[lane].MayCapture ? zones[lane].Id : -1;
                if (holds) return zones[lane].Id;
                int opening = Closest(zones, from, z => z.EnemyTierTwo && z.MayCapture && z.NextToMyLane
                    && (z.OwnerTeamDown || z.EnemiesNear <= settings.LanerPushMaxDefenders));
                return opening >= 0 ? opening : zones[lane].Id;
            }

            int cover = IndexOf(zones, z => z.CoverForDeadMate && z.Standing);
            if (cover >= 0) return zones[cover].Id;
            int centre = IndexOf(zones, z => z.IsCentre);
            if (centre < 0) return -1;
            if (!zones[centre].Ours) return zones[centre].MayCapture ? zones[centre].Id : -1;
            int down = Closest(zones, from, z => z.EnemyTierTwo && z.MayCapture && z.OwnerTeamDown);
            if (down >= 0) return down;
            int bare = Closest(zones, from, z => z.EnemyTierTwo && z.MayCapture && z.EnemiesNear <= settings.RoamerPressureMaxDefenders);
            return bare >= 0 ? bare : zones[centre].Id;
        }

        private static int IndexOf(IReadOnlyList<ConquestZone> zones, System.Func<ConquestZone, bool> wanted)
        {
            for (int i = 0; i < zones.Count; i++)
                if (wanted(zones[i])) return i;
            return -1;
        }

        private static int Closest(IReadOnlyList<ConquestZone> zones, Vector3 from, System.Func<ConquestZone, bool> wanted)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                if (!wanted(zones[i])) continue;
                float d = Flat(from, zones[i].Centre);
                if (d < bestDistance) { bestDistance = d; best = zones[i].Id; }
            }
            return best;
        }

        /// <summary>The closest enemy capital its team may take that it pushes anyway (anywayOnly) or with enough of its team near; -1 when none.</summary>
        private static int ClosestPush(IReadOnlyList<ConquestZone> zones, Vector3 from, Settings settings, bool anywayOnly)
        {
            int push = -1;
            float pushDistance = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                ConquestZone z = zones[i];
                if (!z.IsEnemyCapital || !z.MayCapture) continue;
                if (anywayOnly ? !z.PushAnyway : z.TeammatesNear < settings.PushCapitalTeammates && !z.PushAnyway) continue;
                float d = Flat(from, z.Centre);
                if (d < pushDistance) { pushDistance = d; push = z.Id; }
            }
            return push;
        }

        private static bool Free(ConquestZone z) => BotCaptureRules.FreeZone(z.MayCapture, z.IsOwnCapital || z.IsEnemyCapital, z.EnemyOnIt);

        /// <summary>The best-scored zone its team may capture (capitals left out), only free ones when freeOnly; -1 when none.</summary>
        private static int Best(IReadOnlyList<ConquestZone> zones, Vector3 from, Settings settings, float headingMetres, bool freeOnly)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                ConquestZone z = zones[i];
                if (!z.MayCapture || z.IsEnemyCapital || z.IsOwnCapital) continue;
                if (freeOnly && !Free(z)) continue;
                float score = Flat(from, z.Centre) + settings.EnemyNearPenaltyMetres * z.EnemiesNear + headingMetres * z.TeammatesHeading;
                if (z.Tier >= 3) score -= settings.TierThreeBonusMetres;
                if (z.Bounty) score -= settings.BountyBonusMetres;
                if (score < bestScore) { bestScore = score; best = z.Id; }
            }
            return best;
        }

        /// <summary>The zone whose capture the bot keeps on with, else otherwise.</summary>
        private static int KeptOn(IReadOnlyList<ConquestZone> zones, int otherwise)
        {
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].KeepTaking) return zones[i].Id;
            return otherwise;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    /// <summary>
    /// Where a Dominion bot goes, for 2v2 and 3v3v3 alike: the free zone it stands on (BotCaptureRules); a zone of its team being taken;
    /// the best-paying free zone; the best-paying zone it does not hold; when it holds them all, its best-paying zone. Of equally paying zones
    /// the closest, each enemy known near a zone counting enemyNearPenaltyMetres further (it takes the undefended one), and each other bot of
    /// its team heading for a zone counting further: freeZoneSpreadMetres for a free zone always (the larger of the two while spreading out),
    /// spreadMetres for the others while spreading out.
    /// Without a role the centre comes first just before its payout and any zone of its team being taken is defended. With a role (the
    /// kit bots, Conquest's roles on Dominion's map): it defends only a zone in its care or within defendMetres; before a payout the roamer
    /// goes for the centre, and a laner joins only when its lane is its team's and quiet and the centre is not held by its team unopposed.
    /// </summary>
    public static class DominionGoalRules
    {
        public static int Choose(IReadOnlyList<DominionZone> zones, Vector3 from, bool centreSoon, float enemyNearPenaltyMetres, float spreadMetres = 0f,
            float freeZoneSpreadMetres = 0f, BotRole role = BotRole.None, int pushMaxDefenders = 0, bool helpFights = false, bool holdsLane = false,
            float defendMetres = float.MaxValue)
        {
            bool roles = role != BotRole.None;
            if (centreSoon && !roles)
                for (int i = 0; i < zones.Count; i++)
                    if (zones[i].IsCentre) return zones[i].Id;

            for (int i = 0; i < zones.Count; i++)
                if (BotCaptureRules.StayOnZone(zones[i].Standing, Free(zones[i]))) return zones[i].Id;

            int defend = roles
                ? Closest(zones, from, z => z.Ours && z.BeingTakenFromUs && (z.InMyCare || Flat(from, z.Centre) <= defendMetres))
                : Closest(zones, from, z => z.Ours && z.BeingTakenFromUs);
            if (defend >= 0) return defend;

            if (centreSoon && roles)
            {
                int centre = CentreBeforePayout(zones, role);
                if (centre >= 0) return centre;
            }

            int forRole = ForRole(zones, from, role, pushMaxDefenders, helpFights, holdsLane);
            if (forRole >= 0) return forRole;

            int free = BestPaying(zones, from, enemyNearPenaltyMetres, Mathf.Max(spreadMetres, freeZoneSpreadMetres), Free);
            if (free >= 0) return free;

            int take = BestPaying(zones, from, enemyNearPenaltyMetres, spreadMetres, z => z.Capturable && !z.Ours && !z.IsCentre);
            if (take >= 0) return take;

            return BestPaying(zones, from, 0f, spreadMetres, z => z.Ours && !z.IsCentre);
        }

        private static bool Free(DominionZone z) => BotCaptureRules.FreeZone(z.Capturable && !z.Ours, z.IsCentre, z.EnemyOnIt);

        /// <summary>The centre before its payout, for a role: never when its team holds it with nobody on it; the roamer goes; a laner only when
        /// its lane is its team's and quiet. -1 = carry on.</summary>
        private static int CentreBeforePayout(IReadOnlyList<DominionZone> zones, BotRole role)
        {
            int centre = -1;
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].IsCentre) { centre = i; break; }
            if (centre < 0) return -1;
            DominionZone c = zones[centre];
            if (c.Ours && !c.EnemyOnIt) return -1;
            if (!c.Ours && !c.Capturable) return -1;
            if (role == BotRole.Roamer) return c.Id;
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].IsMyLane) return zones[i].Ours && zones[i].EnemiesNear == 0 ? c.Id : -1;
            return -1;
        }

        /// <summary>The role's step, Conquest's idea on Dominion's lanes and centre: a laner takes its lane, and once it holds it with no enemy
        /// near or coming goes to a teammate's fight on another zone (helpFights), else helps take another zone whose team is down a player or
        /// leaves it bare, else holds its lane; a roamer takes the centre, then an enemy Tier II whose team is pressed (two down, or busy with
        /// the third team), then a dead laner's lane, then holds the centre. -1 hands over to the plain rules.</summary>
        private static int ForRole(IReadOnlyList<DominionZone> zones, Vector3 from, BotRole role, int pushMaxDefenders, bool helpFights, bool holdsLane)
        {
            if (role == BotRole.Laner)
            {
                int lane = -1;
                for (int i = 0; i < zones.Count; i++)
                    if (zones[i].IsMyLane) { lane = i; break; }
                if (lane < 0) return -1;
                if (!zones[lane].Ours) return zones[lane].Capturable ? zones[lane].Id : -1;
                if (holdsLane) return zones[lane].Id;
                if (helpFights && zones[lane].EnemiesNear == 0 && zones[lane].EnemiesApproaching == 0)
                {
                    int fight = Closest(zones, from, z => z.TeammateFightsThere && !z.IsMyLane);
                    if (fight >= 0) return fight;
                }
                int help = Closest(zones, from, z => z.Capturable && !z.Ours && !z.IsCentre && (z.OwnerTeamDown || z.EnemiesNear <= pushMaxDefenders));
                return help >= 0 ? help : zones[lane].Id;
            }
            if (role == BotRole.Roamer)
            {
                int centre = Closest(zones, from, z => z.IsCentre && z.Capturable && !z.Ours);
                if (centre >= 0) return centre;
                int pressed = Closest(zones, from, z => z.Capturable && !z.Ours && z.EnemyTierTwo && z.OwnerTeamPressed);
                if (pressed >= 0) return pressed;
                int cover = Closest(zones, from, z => z.CoverForDeadMate && (!z.Ours ? z.Capturable : z.EnemiesNear > 0));
                if (cover >= 0) return cover;
                int hold = Closest(zones, from, z => z.IsCentre && z.Ours);
                if (hold >= 0) return hold;
                return Closest(zones, from, z => z.Capturable && !z.Ours && z.OwnerTeamDown);
            }
            return -1;
        }

        public static bool InsideCircle(Vector2 position, Vector2 centre, float radius, float margin) =>
            Vector2.Distance(position, centre) <= Mathf.Max(0f, radius - margin);

        private static int Closest(IReadOnlyList<DominionZone> zones, Vector3 from, System.Func<DominionZone, bool> wanted)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                if (!wanted(zones[i])) continue;
                float d = Flat(from, zones[i].Centre);
                if (d < bestDistance) { bestDistance = d; best = zones[i].Id; }
            }
            return best;
        }

        private static int BestPaying(IReadOnlyList<DominionZone> zones, Vector3 from, float enemyNearPenaltyMetres, float spreadMetres,
            System.Func<DominionZone, bool> wanted)
        {
            int best = -1;
            float bestPoints = float.MinValue, bestDistance = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                DominionZone z = zones[i];
                if (!wanted(z)) continue;
                float d = Flat(from, z.Centre) + enemyNearPenaltyMetres * z.EnemiesNear + spreadMetres * z.TeammatesHeading;
                if (z.PointsPerSecond > bestPoints + 1e-4f || (Mathf.Abs(z.PointsPerSecond - bestPoints) <= 1e-4f && d < bestDistance))
                {
                    bestPoints = z.PointsPerSecond;
                    bestDistance = d;
                    best = z.Id;
                }
            }
            return best;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    /// <summary>
    /// What a bot buys. Conquest: of the build's steps it can take now (the weapon tree one step at a time, armour within the shop's cap),
    /// the dearest it can afford, by list price. Dominion: the loadout each round opens (weapon depth and armour count by round; the three
    /// abilities from the first break, as for players).
    /// </summary>
    public static class BotShopRules
    {
        public static List<ShopStep> Missing(BuildPlan plan, BotLoadout now, int armourCap)
        {
            var steps = new List<ShopStep>();
            if (now.WeaponId == plan.BaselineId && plan.FamilyId != 0) steps.Add(new ShopStep(ShopStepKind.Weapon, plan.FamilyId));
            else if (now.WeaponId == plan.FamilyId && plan.UpgradeId != 0) steps.Add(new ShopStep(ShopStepKind.Weapon, plan.UpgradeId));
            if (plan.AttachmentId != 0 && now.AttachmentId != plan.AttachmentId) steps.Add(new ShopStep(ShopStepKind.Attachment, plan.AttachmentId));
            if (plan.MovementId != 0 && now.MovementId != plan.MovementId) steps.Add(new ShopStep(ShopStepKind.Movement, plan.MovementId));
            if (plan.UltimateId != 0 && now.UltimateId != plan.UltimateId) steps.Add(new ShopStep(ShopStepKind.Ultimate, plan.UltimateId));
            bool armourRoom = now.Absorb + now.Recharge < armourCap;
            if (armourRoom && now.Absorb < plan.Absorb) steps.Add(new ShopStep(ShopStepKind.Absorb, 0));
            if (armourRoom && now.Recharge < plan.Recharge) steps.Add(new ShopStep(ShopStepKind.Recharge, 0));
            return steps;
        }

        /// <summary>The index of the dearest offer (list price) whose price now fits gold; the first of equals; -1 when none.</summary>
        public static int MostExpensiveAffordable(IReadOnlyList<ShopOffer> offers, int gold)
        {
            int best = -1;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Price > gold) continue;
                if (best < 0 || offers[i].ListPrice > offers[best].ListPrice) best = i;
            }
            return best;
        }

        public static BotLoadout DominionTarget(BuildPlan plan, int weaponDepth, int armourCount)
        {
            int absorb = Mathf.Min(plan.Absorb, armourCount);
            int recharge = Mathf.Min(plan.Recharge, Mathf.Max(0, armourCount - absorb));
            return new BotLoadout
            {
                WeaponId = weaponDepth >= 2 ? plan.UpgradeId : weaponDepth == 1 ? plan.FamilyId : plan.BaselineId,
                AttachmentId = plan.AttachmentId,
                MovementId = plan.MovementId,
                UltimateId = plan.UltimateId,
                Absorb = absorb,
                Recharge = recharge,
            };
        }
    }
}
