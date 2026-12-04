namespace Suits.Core.Mission
{
    /// <summary>
    /// Position of an ON/OFF switch (UIA EMU PWR, DEPRESS PUMP).
    /// </summary>
    public enum OnOff
    {
        /// <summary>The position cannot be told. Never treat it as a match.</summary>
        Unknown = 0,

        /// <summary>OFF.</summary>
        Off = 1,

        /// <summary>ON.</summary>
        On = 2
    }
}
