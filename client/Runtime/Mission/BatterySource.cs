namespace Suits.Core.Mission
{
    /// <summary>
    /// Position of the DCU BATT switch: where the suit takes its power from.
    /// </summary>
    public enum BatterySource
    {
        /// <summary>The position cannot be told. Never treat it as a match. This is what TSS allows today.</summary>
        Unknown = 0,

        /// <summary>LOCAL: the suit's own battery.</summary>
        Local = 1,

        /// <summary>UMB: power through the umbilical.</summary>
        Umb = 2
    }
}
