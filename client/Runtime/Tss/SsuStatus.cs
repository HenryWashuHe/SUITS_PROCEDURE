namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 1 of SSU telemetry: the unit's overall status. The value is the wire byte.
    /// The current TSS sends 255 once the unit is complete, because "complete" is missing from
    /// its table; that arrives here as <see cref="Unknown"/>.
    /// </summary>
    public enum SsuStatus : byte
    {
        /// <summary>Powered off.</summary>
        Off = 0,

        /// <summary>Starting up.</summary>
        Booting = 1,

        /// <summary>Ready to operate.</summary>
        Ready = 2,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
