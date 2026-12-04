namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 2 of SSU telemetry: which sensor's drill is selected. Only the selected drill runs or cools.
    /// The value is the wire byte.
    /// </summary>
    public enum SsuMode : byte
    {
        /// <summary>The short period (SP) sensor.</summary>
        ShortPeriod = 0,

        /// <summary>The broadband (BB) sensor.</summary>
        Broadband = 1,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
