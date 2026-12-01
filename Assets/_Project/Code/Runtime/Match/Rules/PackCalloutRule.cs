using UnityEngine;

namespace Overpower.Match
{
    public enum PackLabelState
    {
        Hidden,
        /// <summary>Ready to take: says what it gives.</summary>
        Ready,
        /// <summary>Ready, but this player's meter is full, so walking over it does nothing.</summary>
        MeterFull,
        /// <summary>Taken: counts down to its return.</summary>
        Returning
    }

    /// <summary>The words on an ultimate charge pack, so a player who has never seen one knows what the yellow shape is, why it did
    /// nothing (a full meter) and when it comes back; and the words that pop up for the player who takes it.</summary>
    public static class PackCalloutRule
    {
        public static PackLabelState LabelFor(bool ultimatePack, bool labelsShown, bool inPlay, bool available, bool meterFull,
                                              float distance, float showWithinMetres)
        {
            if (!ultimatePack || !labelsShown || !inPlay || distance > showWithinMetres)
                return PackLabelState.Hidden;
            if (!available)
                return PackLabelState.Returning;
            return meterFull ? PackLabelState.MeterFull : PackLabelState.Ready;
        }

        /// <summary>Whole seconds until the pack is back, rounded up so it never reads 0 while still gone. The subtraction wraps
        /// with the server clock, as HealthPackRules' own does.</summary>
        public static int SecondsLeft(int takenUntilMs, int nowMs)
        {
            int left = unchecked(takenUntilMs - nowMs);
            return left <= 0 ? 0 : (left + 999) / 1000;
        }

        public static string LabelText(PackLabelState state, float chargeFraction, int secondsLeft,
                                       string readyFormat, string fullText, string returningFormat)
        {
            switch (state)
            {
                case PackLabelState.Ready: return string.Format(readyFormat, Percent(chargeFraction));
                case PackLabelState.MeterFull: return fullText;
                case PackLabelState.Returning: return string.Format(returningFormat, secondsLeft);
                default: return "";
            }
        }

        /// <summary>Only the player who took the pack sees the words; everyone sees the rings round the taker already.</summary>
        public static bool ShowsPop(bool popShown, bool takerIsThisPlayer) => popShown && takerIsThisPlayer;

        public static string PopText(float chargeFraction, string format) => string.Format(format, Percent(chargeFraction));

        /// <summary>Out fast, easing into the top of its rise.</summary>
        public static float PopHeight(float elapsed, float seconds, float riseMetres)
        {
            if (seconds <= 0f)
                return riseMetres;
            float p = Mathf.Clamp01(elapsed / seconds);
            return riseMetres * (1f - (1f - p) * (1f - p));
        }

        /// <summary>Fully readable for the first half of its time, then fading to nothing.</summary>
        public static float PopAlpha(float elapsed, float seconds)
        {
            if (seconds <= 0f || elapsed < 0f)
                return 0f;
            float p = elapsed / seconds;
            return p <= 0.5f ? 1f : Mathf.Clamp01(2f * (1f - p));
        }

        private static int Percent(float fraction) => Mathf.RoundToInt(fraction * 100f);
    }
}
