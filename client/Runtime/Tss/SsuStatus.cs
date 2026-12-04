namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 1 of SSU telemetry: the unit's overall status. The value is the wire byte.
    /// </summary>
    public enum SsuStatus : byte
    {
        /// <summary>Powered off.</summary>
        Off = 0,

        /// <summary>Starting up.</summary>
        Booting = 1,

        /// <summary>Ready to operate.</summary>
        Ready = 2,

        /// <summary>
        /// Both sensors are deployed and the launch lock is released. The current TSS never
        /// sends 3: "complete" is missing from its table, so a complete unit arrives as
        /// <see cref="Unknown"/>. 3 is where a corrected table would put it.
        /// </summary>
        Complete = 3,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
