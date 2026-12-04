namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 5 of SPM telemetry: the truss that holds the array. It moves through these in order.
    /// The value is the wire byte.
    /// </summary>
    public enum SpmTrussState : byte
    {
        /// <summary>Down and locked in place.</summary>
        Stowed = 0,

        /// <summary>Free to raise.</summary>
        Unlocked = 1,

        /// <summary>Rising on its own. Takes 8 s.</summary>
        Raising = 2,

        /// <summary>Fully up but not locked.</summary>
        Deployed = 3,

        /// <summary>Locked up.</summary>
        Locked = 4,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
