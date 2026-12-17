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
        /// <summary>Shooter's actor number, the outcome, and whether it had bounced off a wall first (a bank shot).</summary>
        public static event System.Action<int, ShotOutcome, bool> Ended;

        public static ShotOutcome Of(bool hurtSomeone, bool stoppedOnWall) =>
            hurtSomeone ? ShotOutcome.Hurt : stoppedOnWall ? ShotOutcome.Wall : ShotOutcome.Missed;

        public static void Report(int shooterActor, ShotOutcome outcome, bool bounced) => Ended?.Invoke(shooterActor, outcome, bounced);
    }
}
