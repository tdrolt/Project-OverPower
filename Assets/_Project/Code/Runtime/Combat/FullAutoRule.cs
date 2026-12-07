namespace Overpower.Combat
{
    /// <summary>Bouncey Bruno's Full Auto (card B5): while it runs his gun fires its full-auto form, a round at a time at the pace of
    /// the rounds inside one burst, and it runs for its seconds unless he dies.</summary>
    public static class FullAutoRule
    {
        /// <summary>True when the next shot is the full-auto form: Full Auto is running and the gun has one.</summary>
        public static bool FiresForm(bool running, bool hasForm) => running && hasForm;

        /// <summary>True while Full Auto still runs, elapsed seconds after the cast.</summary>
        public static bool Running(float elapsed, float seconds) => elapsed < seconds;
    }
}
