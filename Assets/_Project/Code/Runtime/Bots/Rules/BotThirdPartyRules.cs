using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Bots
{
    /// <summary>One enemy as a three-team fight weighs it.</summary>
    public struct ThirdPartyEnemy
    {
        public int Actor;
        public int Team;
        public Vector3 Position;
        public float Distance;
        public float Health01;
        public bool HitMeLately;
        /// <summary>It hit a teammate of the bot lately: its team is fighting the bot's team, not only the third team.</summary>
        public bool HitMyTeamLately;
    }

    /// <summary>What a bot does about two enemy teams: Hold = stay out of their fight for now; Target = whom to shoot (-1 = the plain rule).</summary>
    public struct ThirdPartyChoice
    {
        public bool Hold;
        public int Target;
    }

    /// <summary>
    /// Three-team fights (Dominion 3v3v3). Two enemy teams fighting each other, neither shooting at the bot or its teammates, and the bot not
    /// standing on its zone: it waits outside their fight until one of them is hurt below pickHealth, then takes the lowest-health one. Otherwise, among enemies about as close as the closest
    /// (switchMetres), the lowest health first, ties toward the team leading the round. A second enemy team turning up at its duel sends
    /// it back to its own zone.
    /// </summary>
    public static class BotThirdPartyRules
    {
        public static ThirdPartyChoice Choose(IReadOnlyList<ThirdPartyEnemy> enemies, float fightMetres, float pickHealth, float switchMetres, int leaderTeam,
            bool onOwnZone = false)
        {
            var choice = new ThirdPartyChoice { Hold = false, Target = -1 };
            if (enemies == null || enemies.Count == 0) return choice;
            if (!onOwnZone && TwoTeamsFighting(enemies, fightMetres, out int a, out int b))
            {
                int hurt = Lowest(enemies, e => (e.Team == a || e.Team == b) && e.Health01 < pickHealth);
                if (hurt >= 0) { choice.Target = enemies[hurt].Actor; return choice; }
                choice.Hold = true;
                return choice;
            }
            float closest = float.MaxValue;
            for (int i = 0; i < enemies.Count; i++) closest = Mathf.Min(closest, enemies[i].Distance);
            int best = -1;
            for (int i = 0; i < enemies.Count; i++)
            {
                ThirdPartyEnemy e = enemies[i];
                if (e.Distance > closest + switchMetres) continue;
                if (best < 0) { best = i; continue; }
                ThirdPartyEnemy c = enemies[best];
                if (e.Health01 < c.Health01 - 1e-3f || (Mathf.Abs(e.Health01 - c.Health01) <= 1e-3f && e.Team == leaderTeam && c.Team != leaderTeam))
                    best = i;
            }
            choice.Target = best >= 0 ? enemies[best].Actor : -1;
            return choice;
        }

        /// <summary>Whether two different enemy teams have players within fightMetres of each other and none of them hit the bot or a teammate lately.</summary>
        public static bool TwoTeamsFighting(IReadOnlyList<ThirdPartyEnemy> enemies, float fightMetres, out int teamA, out int teamB)
        {
            teamA = teamB = -1;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i].HitMeLately || enemies[i].HitMyTeamLately) return false;
            for (int i = 0; i < enemies.Count; i++)
                for (int j = i + 1; j < enemies.Count; j++)
                {
                    if (enemies[i].Team == enemies[j].Team) continue;
                    Vector3 off = enemies[i].Position - enemies[j].Position; off.y = 0f;
                    if (off.magnitude > fightMetres) continue;
                    teamA = enemies[i].Team;
                    teamB = enemies[j].Team;
                    return true;
                }
            return false;
        }

        /// <summary>In a duel with one team, a player of another enemy team within metres of the bot: it backs off to its own zone.</summary>
        public static bool SecondTeamArrived(IReadOnlyList<ThirdPartyEnemy> enemies, int duelTeam, float metres)
        {
            if (duelTeam < 0 || enemies == null) return false;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i].Team != duelTeam && enemies[i].Distance <= metres) return true;
            return false;
        }

        private static int Lowest(IReadOnlyList<ThirdPartyEnemy> enemies, System.Func<ThirdPartyEnemy, bool> wanted)
        {
            int best = -1;
            for (int i = 0; i < enemies.Count; i++)
                if (wanted(enemies[i]) && (best < 0 || enemies[i].Health01 < enemies[best].Health01)) best = i;
            return best;
        }
    }
}
