using UnityEngine;

namespace Overpower.Telemetry
{
    /// <summary>The frame rate over one telemetry sample interval: the average, and the slowest single frame as a rate (a stall
    /// shows in the low number even when the average looks fine). Plain C#, fed one frame time at a time.</summary>
    public sealed class FrameRateWindow
    {
        private int frames;
        private float seconds;
        private float slowest;

        public void Add(float frameSeconds)
        {
            if (frameSeconds <= 0f)
                return; // a paused Editor reports no time: not a frame
            frames++;
            seconds += frameSeconds;
            slowest = Mathf.Max(slowest, frameSeconds);
        }

        /// <summary>Frames per second over the frames added since the last Reset; 0 with none.</summary>
        public int Average => seconds > 0f ? Mathf.RoundToInt(frames / seconds) : 0;

        /// <summary>The slowest frame since the last Reset, as frames per second; 0 with none.</summary>
        public int Low => slowest > 0f ? Mathf.RoundToInt(1f / slowest) : 0;

        public void Reset()
        {
            frames = 0;
            seconds = 0f;
            slowest = 0f;
        }
    }
}
