using UnityEngine;

namespace Overpower.UI
{
    public enum VentPromptState
    {
        Hidden,
        /// <summary>Silenced, the window still to come: the key shows with a frame closing in on it.</summary>
        GetReady,
        /// <summary>The window is open: press now.</summary>
        Press,
        Vented,
        Missed
    }

    public readonly struct VentPrompt
    {
        public readonly VentPromptState State;
        /// <summary>0 when the frame starts closing, 1 as the window opens.</summary>
        public readonly float Approach01;

        public VentPrompt(VentPromptState state, float approach01)
        {
            State = state;
            Approach01 = approach01;
        }
    }

    /// <summary>The big "press R" prompt by the player during an overheat lockout, as a pure function of the vent band's look, so
    /// the prompt and the band on the overheat bar can never disagree. The frame's closing is the timing cue: it lands on the key
    /// exactly as the window opens.</summary>
    public static class VentPromptRule
    {
        public static VentPrompt For(bool promptShown, VentBandLook look, float secondsToWindow, float leadSeconds)
        {
            if (!promptShown)
                return new VentPrompt(VentPromptState.Hidden, 0f);
            switch (look)
            {
                case VentBandLook.Dim:
                    float approach = leadSeconds > 0f ? Mathf.Clamp01(1f - secondsToWindow / leadSeconds) : 1f;
                    return new VentPrompt(VentPromptState.GetReady, approach);
                case VentBandLook.Bright: return new VentPrompt(VentPromptState.Press, 1f);
                case VentBandLook.Hit: return new VentPrompt(VentPromptState.Vented, 1f);
                case VentBandLook.Miss: return new VentPrompt(VentPromptState.Missed, 1f);
                default: return new VentPrompt(VentPromptState.Hidden, 0f);
            }
        }

        /// <summary>The closing frame's size as a multiple of the key box: the start scale (never under 1) down to exactly 1.</summary>
        public static float FrameScale(float approach01, float startScale) =>
            Mathf.Lerp(Mathf.Max(1f, startScale), 1f, Mathf.Clamp01(approach01));
    }
}
