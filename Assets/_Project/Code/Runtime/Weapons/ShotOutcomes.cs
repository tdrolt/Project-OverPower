namespace Overpower.Weapons
{
    /// <summary>How a weapon shot ended: it hurt an enemy (directly or with its blast), it stopped on a wall or Cover having hurt nobody, or it
    /// ran out of range or time having hurt nobody.</summary>
    public enum ShotOutcome { Hurt, Wall, Missed }

    /// <summary>
    /// Where each weapon shot ended, on the machine that ran it (projectiles, beams and flame pulses all run on every client; a bot's on the
    /// host). Only for counting (the kit bots' wall-shot figure): nothing in play reads it.
    /// </summary>
    public static class ShotOutcomes
    {
        /// <summary>Shooter's actor number, the outcome, whether it had bounced off a wall first (a bank shot), how far from where it left
        /// it ended, in metres on the ground (0 for a flame pulse stopped by a wall), and its trigger pull (ProjectileContext.ShotNumber).</summary>
        public static event System.Action<int, ShotOutcome, bool, float, int> Ended;

        public static ShotOutcome Of(bool hurtSomeone, bool stoppedOnWall) =>
            hurtSomeone ? ShotOutcome.Hurt : stoppedOnWall ? ShotOutcome.Wall : ShotOutcome.Missed;

        public static void Report(int shooterActor, ShotOutcome outcome, bool bounced, float metres, int shotNumber) =>
            Ended?.Invoke(shooterActor, outcome, bounced, metres, shotNumber);

        /// <summary>A wall shot that stopped short of where its target stood when it was fired (a wall in front, not one behind a target it
        /// missed). A bounced round is judged by its bounce, not here.</summary>
        public static bool StoppedShort(ShotOutcome outcome, bool bounced, float endMetres, float targetMetres, float marginMetres) =>
            outcome == ShotOutcome.Wall && !bounced && endMetres < targetMetres - marginMetres;
    }
}
