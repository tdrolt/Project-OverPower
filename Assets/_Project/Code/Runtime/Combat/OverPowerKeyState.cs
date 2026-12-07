using UnityEngine;

namespace Overpower.Combat
{
    public enum KeyPress { Opened, Dead, Cooling, Stunned, NoItems }

    /// <summary>
    /// The OverPower key (X, card C1): a press opens the window for windowSeconds and starts the cooldown from the press. Plain C#, owner
    /// only; the window's end reaches other clients as a Player Property.
    /// </summary>
    public sealed class OverPowerKeyState
    {
        private float windowSeconds;
        private float cooldownSeconds;

        public float WindowLeft { get; private set; }
        public float CooldownLeft { get; private set; }
        public bool IsOpen => WindowLeft > 0f;
        public bool IsReady => CooldownLeft <= 0f;

        /// <summary>0..1 of the cooldown still to run, for the filling X icon (0 = ready).</summary>
        public float CooldownFraction => cooldownSeconds > 0f ? Mathf.Clamp01(CooldownLeft / cooldownSeconds) : 0f;

        /// <summary>0..1 of the window still open.</summary>
        public float WindowFraction => windowSeconds > 0f ? Mathf.Clamp01(WindowLeft / windowSeconds) : 0f;

        public OverPowerKeyState(float windowSeconds, float cooldownSeconds)
        {
            this.windowSeconds = Mathf.Max(0f, windowSeconds);
            this.cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
        }

        public void Retune(float newWindowSeconds, float newCooldownSeconds)
        {
            windowSeconds = Mathf.Max(0f, newWindowSeconds);
            cooldownSeconds = Mathf.Max(0f, newCooldownSeconds);
        }

        /// <summary>Why a press would be refused, or Opened. Dead, then cooling, then stunned, then no items.</summary>
        public KeyPress Check(bool alive, bool stunned, bool hasItem, bool stunBlocks, bool needsItem)
        {
            if (!alive) return KeyPress.Dead;
            if (!IsReady) return KeyPress.Cooling;
            if (stunned && stunBlocks) return KeyPress.Stunned;
            if (!hasItem && needsItem) return KeyPress.NoItems;
            return KeyPress.Opened;
        }

        public KeyPress TryPress(bool alive, bool stunned, bool hasItem, bool stunBlocks, bool needsItem)
        {
            KeyPress result = Check(alive, stunned, hasItem, stunBlocks, needsItem);
            if (result != KeyPress.Opened)
                return result;
            WindowLeft = windowSeconds;
            CooldownLeft = cooldownSeconds;
            return result;
        }

        /// <summary>Advances both clocks; the cooldown waits while dead unless it runs then. True on the tick the window runs out.</summary>
        public bool Tick(float deltaTime, bool alive, bool cooldownRunsWhileDead)
        {
            bool wasOpen = IsOpen;
            WindowLeft = Mathf.Max(0f, WindowLeft - deltaTime);
            if (alive || cooldownRunsWhileDead)
                CooldownLeft = Mathf.Max(0f, CooldownLeft - deltaTime);
            return wasOpen && !IsOpen;
        }

        /// <summary>Closes the window now (death). True when it was open.</summary>
        public bool EndWindow()
        {
            bool wasOpen = IsOpen;
            WindowLeft = 0f;
            return wasOpen;
        }

        /// <summary>Ready at once with no window (the start of a match or a Dominion round).</summary>
        public void MakeReady()
        {
            WindowLeft = 0f;
            CooldownLeft = 0f;
        }

        /// <summary>True in the window's last warningSeconds (the end warning).</summary>
        public bool InEndWarning(float warningSeconds) => IsOpen && WindowLeft <= warningSeconds;
    }
}
