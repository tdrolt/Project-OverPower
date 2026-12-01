using NUnit.Framework;
using Overpower.Telemetry;

namespace Overpower.Tests
{
    /// <summary>The match log's frame rate: each sample carries the average and the slowest frame of its interval, so a playtest on
    /// a slow machine can be told from a bug afterwards.</summary>
    public class FrameRateWindowTests
    {
        [Test]
        public void TheAverageAndTheSlowestFrameOfTheInterval()
        {
            var window = new FrameRateWindow();
            Assert.AreEqual(0, window.Average, "no frames yet");
            Assert.AreEqual(0, window.Low);
            for (int i = 0; i < 59; i++)
                window.Add(1f / 60f);
            window.Add(0.25f); // one stall
            Assert.AreEqual(49, window.Average, "60 frames in 1.2333 s");
            Assert.AreEqual(4, window.Low, "the stall, as a rate");
            window.Reset();
            window.Add(0.02f);
            Assert.AreEqual(50, window.Average, "a fresh interval forgets the stall");
            Assert.AreEqual(50, window.Low);
            window.Add(0f);
            window.Add(-1f);
            Assert.AreEqual(50, window.Average, "a zero or negative frame time (a paused Editor) is not a frame");
        }

        [Test]
        public void EverySampleCarriesTheFrameRate()
        {
            var missing = new System.Collections.Generic.List<string>();
            void Check(bool ok, string what) { if (!ok) missing.Add(what); }
            System.Type telemetry = typeof(PlayerTelemetry);
            Check(IlWiring.Uses(telemetry, "Update", typeof(FrameRateWindow).GetMethod(nameof(FrameRateWindow.Add))), "every frame is counted");
            Check(IlWiring.Uses(telemetry, "WriteSample", typeof(FrameRateWindow).GetProperty(nameof(FrameRateWindow.Average)).GetGetMethod()), "the sample carries the average");
            Check(IlWiring.Uses(telemetry, "WriteSample", typeof(FrameRateWindow).GetProperty(nameof(FrameRateWindow.Low)).GetGetMethod()), "and the slowest frame");
            Check(IlWiring.Uses(telemetry, "WriteSample", typeof(FrameRateWindow).GetMethod(nameof(FrameRateWindow.Reset))), "and starts a fresh interval");
            Assert.IsEmpty(missing, string.Join("; ", missing));
            Assert.AreEqual("fps", TelemetryKeys.FrameRate);
            Assert.AreEqual("fpsLow", TelemetryKeys.FrameRateLow);
        }
    }
}
