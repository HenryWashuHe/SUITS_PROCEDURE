namespace Suits.Core.Tss
{
    /// <summary>
    /// Thermal level of one SSU drill. The value is the wire byte. It drops back before an overheated
    /// drill unlocks, so key a lockout display on <see cref="SsuDrillState.Overheated"/> instead.
    /// </summary>
    public enum SsuThermalState : byte
    {
        /// <summary>Below 15 °C.</summary>
        Nominal = 0,

        /// <summary>15 °C to 35 °C.</summary>
        Warning = 1,

        /// <summary>35 °C and above.</summary>
        Critical = 2,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
