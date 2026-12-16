using System.Collections.Generic;

namespace Overpower.Bots
{
    /// <summary>What a bot does in a team: hold one of the lanes, or roam the centre and help the lanes.</summary>
    public enum BotRole { None, Laner, Roamer }

    /// <summary>
    /// The kit version's bots: their role in the team, the kit that role takes, when a bot may claim it (humans first), and how a bot
    /// handles a gun that charges or a rocket that turns on a second click.
    /// </summary>
    public static class BotKitRules
    {
        public const int NoKit = -1;

        /// <summary>The role of the team's bot at index (its place among the team's bots by actor number): the first laneCount bots
        /// hold a lane each, the next ones roam when the mode has a centre, else they hold the lanes again in turn.</summary>
        public static BotRole RoleFor(int indexAmongTeamBots, int laneCount, bool modeHasCentre)
        {
            if (indexAmongTeamBots < 0) return BotRole.None;
            if (laneCount <= 0) return modeHasCentre ? BotRole.Roamer : BotRole.None;
            if (indexAmongTeamBots < laneCount) return BotRole.Laner;
            return modeHasCentre ? BotRole.Roamer : BotRole.Laner;
        }

        /// <summary>Which lane (0-based) a laner at index holds; -1 for a bot that holds none.</summary>
        public static int LaneFor(int indexAmongTeamBots, int laneCount, bool modeHasCentre) =>
            RoleFor(indexAmongTeamBots, laneCount, modeHasCentre) == BotRole.Laner && laneCount > 0 ? indexAmongTeamBots % laneCount : -1;

        /// <summary>The kit a bot takes: one of the first `among` free kits of its role's list, chosen by roll (0..1); with none of them
        /// free, the first free playable kit in catalogue order; NoKit when every kit is taken.</summary>
        public static int PickKit(IReadOnlyList<int> preference, IReadOnlyList<int> catalogueOrder, IReadOnlyList<bool> playable,
            ICollection<int> takenOnTeam, int among, float roll)
        {
            var free = new List<int>();
            if (preference != null)
                foreach (int kit in preference)
                    if (kit != NoKit && Playable(kit, catalogueOrder, playable) && (takenOnTeam == null || !takenOnTeam.Contains(kit)) && !free.Contains(kit))
                        free.Add(kit);
            if (free.Count > 0)
            {
                int window = System.Math.Max(1, System.Math.Min(among, free.Count));
                int index = (int)(roll * window);
                return free[System.Math.Max(0, System.Math.Min(window - 1, index))];
            }
            if (catalogueOrder != null)
                for (int i = 0; i < catalogueOrder.Count; i++)
                    if (playable != null && i < playable.Count && playable[i] && (takenOnTeam == null || !takenOnTeam.Contains(catalogueOrder[i])))
                        return catalogueOrder[i];
            return NoKit;
        }

        private static bool Playable(int kit, IReadOnlyList<int> catalogueOrder, IReadOnlyList<bool> playable)
        {
            if (catalogueOrder == null) return false;
            for (int i = 0; i < catalogueOrder.Count; i++)
                if (catalogueOrder[i] == kit) return playable != null && i < playable.Count && playable[i];
            return false;
        }

        /// <summary>Humans pick first: a bot without a kit claims one only once the match is live, and then after delaySeconds or as soon
        /// as every human of its team holds a kit.</summary>
        public static bool MayClaim(bool kitVersion, bool live, bool hasKit, float secondsLive, float delaySeconds, bool everyHumanOfTeamHasKit) =>
            kitVersion && live && !hasKit && (secondsLive >= delaySeconds || everyHumanOfTeamHasKit);

        /// <summary>The order bots claim kits in: one bot of each team in turn (team order rotating by round), each team's bots by actor
        /// number, so no team slot always claims first.</summary>
        public static List<int> ClaimOrder(IReadOnlyList<(int Actor, int Team)> bots)
        {
            var byTeam = new SortedDictionary<int, List<int>>();
            foreach (var (actor, team) in bots)
            {
                if (!byTeam.TryGetValue(team, out List<int> list)) byTeam[team] = list = new List<int>();
                list.Add(actor);
            }
            foreach (List<int> list in byTeam.Values) list.Sort();
            var teams = new List<int>(byTeam.Keys);
            var order = new List<int>();
            for (int round = 0; ; round++)
            {
                bool any = false;
                for (int k = 0; k < teams.Count; k++)
                {
                    List<int> list = byTeam[teams[(k + round) % teams.Count]];
                    if (round < list.Count) { order.Add(list[round]); any = true; }
                }
                if (!any) return order;
            }
        }

        /// <summary>In the kit version a bot shops only once it plays its kit: its old build's plan would buy the kit's weapon and abilities away.</summary>
        public static bool Shops(bool kitVersion, bool hasKit) => !kitVersion || hasKit;

        /// <summary>The item a bot buys next from its role's list, or -1. Each entry is one level: an item listed twice is wanted at level 2.
        /// An entry already met is passed over, and a new item while maxCarried are carried, or one at maxLevel, is skipped.</summary>
        public static int NextItem(IReadOnlyList<int> wanted, System.Func<int, int> levelOf, int carried, int maxCarried, int maxLevel)
        {
            if (wanted == null) return -1;
            var seen = new Dictionary<int, int>();
            for (int i = 0; i < wanted.Count; i++)
            {
                int id = wanted[i];
                seen.TryGetValue(id, out int times);
                seen[id] = ++times;
                int level = levelOf(id);
                if (level >= times || level >= maxLevel) continue;
                if (level == 0 && carried >= maxCarried) continue;
                return id;
            }
            return -1;
        }

        /// <summary>A bank shot connects: a round leaving the wall at wallPoint along reflected passes within tolerance of the target, ahead of
        /// the wall and within maxMetres of it (flat).</summary>
        public static bool BankHits(UnityEngine.Vector3 wallPoint, UnityEngine.Vector3 reflected, UnityEngine.Vector3 target, float tolerance, float maxMetres)
        {
            reflected.y = 0f;
            if (reflected.sqrMagnitude < 1e-6f) return false;
            reflected.Normalize();
            UnityEngine.Vector3 toTarget = target - wallPoint;
            toTarget.y = 0f;
            float along = UnityEngine.Vector3.Dot(toTarget, reflected);
            if (along <= 0f || along > maxMetres) return false;
            return (toTarget - reflected * along).magnitude <= tolerance;
        }

        /// <summary>How many turns (positive = right, each `degrees`) to give a wall at wallPoint, facing its default (away from the shooter),
        /// so a round from the shooter bounces off it closest toward the target; at most maxTurns either way.</summary>
        public static int CoverTurns(UnityEngine.Vector3 shooter, UnityEngine.Vector3 wallPoint, UnityEngine.Vector3 target, float degrees, int maxTurns)
        {
            UnityEngine.Vector3 incoming = wallPoint - shooter; incoming.y = 0f;
            UnityEngine.Vector3 wanted = target - wallPoint; wanted.y = 0f;
            if (incoming.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f) return 0;
            int best = 0;
            float bestAngle = float.MaxValue;
            for (int turns = -maxTurns; turns <= maxTurns; turns++)
            {
                UnityEngine.Vector3 normal = UnityEngine.Quaternion.Euler(0f, turns * degrees, 0f) * incoming.normalized;
                UnityEngine.Vector3 bounce = UnityEngine.Vector3.Reflect(incoming.normalized, normal);
                float angle = UnityEngine.Vector3.Angle(bounce, wanted);
                if (angle < bestAngle - 1e-3f) { bestAngle = angle; best = turns; }
            }
            return best;
        }

        /// <summary>A fight point kept within metres of the zone it anchors to (0 = not anchored).</summary>
        public static UnityEngine.Vector3 Anchor(UnityEngine.Vector3 point, UnityEngine.Vector3 zoneCentre, float metres)
        {
            if (metres <= 0f) return point;
            UnityEngine.Vector3 off = point - zoneCentre;
            off.y = 0f;
            return off.magnitude <= metres ? point : zoneCentre + off.normalized * metres + UnityEngine.Vector3.up * (point.y - zoneCentre.y);
        }

        /// <summary>A peeking kit ducks back to cover while hiding after a shot, when it knows a cover spot near enough.</summary>
        public static bool DuckBack(bool peeks, bool hiding, bool hasCover, float coverMetres, float maxMetres) =>
            peeks && hiding && hasCover && coverMetres <= maxMetres;

        /// <summary>The OverPower key (X): pressed in a fight when it carries an item and the key is ready.</summary>
        public static bool PressOverPower(bool carriesItems, bool keyReady, bool fighting) => carriesItems && keyReady && fighting;

        /// <summary>A charging gun (Charge Charlie): held while it wants to shoot, let go (which fires) once held releaseSeconds or when it
        /// no longer wants to shoot.</summary>
        public static bool HoldCharge(bool wantFire, bool holding, float heldSeconds, float releaseSeconds)
        {
            if (!holding) return wantFire;
            return wantFire && heldSeconds < releaseSeconds;
        }

        /// <summary>A guided rocket (Missile Marcel) fires and turns one click at a time: a click is one frame down. With a rocket in flight
        /// still to turn, it clicks once turnSeconds after firing; otherwise it clicks when it wants to shoot.</summary>
        public static bool ClickRocket(bool wantFire, bool wasDown, bool rocketWaiting, float secondsSinceFired, float turnSeconds)
        {
            if (wasDown) return false;
            if (rocketWaiting) return secondsSinceFired >= turnSeconds;
            return wantFire;
        }
    }
}
