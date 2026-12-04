namespace Suits.Core.Tss
{
    /// <summary>
    /// Message codes of the TSS stream protocol. The value is the number sent on the wire.
    /// </summary>
    public enum TssMessage : ushort
    {
        /// <summary>Team to TSS. Data: the device ID to subscribe to, 2 bytes.</summary>
        Subscribe = 1,

        /// <summary>Team to TSS. No data. Clears the payload (POI) subscription only.</summary>
        Unsubscribe = 2,

        /// <summary>TSS to team. Data: the state of the device named by the header's device ID.</summary>
        Telemetry = 3,

        /// <summary>TSS to team. Data: one <see cref="AckResult"/> byte.</summary>
        Ack = 4
    }
}
