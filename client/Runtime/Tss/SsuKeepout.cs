namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 33 of SSU telemetry: the keep-out zone around the unit (3 m radius). The value is the wire byte.
    /// </summary>
    public enum SsuKeepout : byte
    {
        /// <summary>No keep-out zone.</summary>
        Inactive = 0,

        /// <summary>The launch lock was released; the zone engages after 5 s.</summary>
        Arming = 1,

        /// <summary>The zone is in force. Stay out.</summary>
        Active = 2,

        /// <summary>Someone is inside the active zone.</summary>
        Breached = 3,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
