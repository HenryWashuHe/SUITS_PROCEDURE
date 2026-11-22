namespace Suits.Core.Tss
{
    /// <summary>
    /// What <see cref="TssLink"/> knows about its connection to TSS.
    /// </summary>
    public enum LinkState
    {
        /// <summary>No valid Ack or telemetry has arrived from TSS yet.</summary>
        Unregistered = 0,

        /// <summary>
        /// The last Ack said this device is not assigned to a team. Staff must assign it on
        /// the TSS web page; nothing the client sends can change it.
        /// </summary>
        Unassigned = 1,

        /// <summary>
        /// TSS accepted a request, but there is no telemetry yet, or the newest telemetry is
        /// older than <see cref="TssLink.StaleAfter"/>. This is also the state after a working
        /// TSS goes silent, so it does not prove that TSS is still reachable.
        /// </summary>
        Subscribed = 2,

        /// <summary>Telemetry arrived within <see cref="TssLink.StaleAfter"/>.</summary>
        Streaming = 3
    }
}
