namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 1 of SPM telemetry: the unit's overall status. It moves through these in order.
    /// The value is the wire byte.
    /// </summary>
    public enum SpmStatus : byte
    {
        /// <summary>One or more power switches are off.</summary>
        Off = 0,

        /// <summary>Starting up. Takes 5 s.</summary>
        Booting = 1,

        /// <summary>The platform can be tilted and locked once level.</summary>
        Leveling = 2,

        /// <summary>The platform is level. The truss can be unlocked, raised and locked.</summary>
        Deploying = 3,

        /// <summary>The truss is up. The array can be turned, locked and verified.</summary>
        Orienting = 4,

        /// <summary>The array points at the sun. The unit is finished.</summary>
        Complete = 5,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
