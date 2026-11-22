namespace Suits.Core.Tss
{
    /// <summary>
    /// What <see cref="TssLink"/> knows about its connection to TSS. The values match the
    /// tss.link values of the headset-backend contract, section 4.2. Where two apply,
    /// Streaming wins over Unassigned, and Unassigned over Subscribed.
    /// </summary>
    public enum LinkState
    {
        /// <summary>No Ack that accepts or refuses this device, and no telemetry, has arrived from TSS yet.</summary>
        Unregistered = 0,

        /// <summary>
        /// The last Ack said this device is not assigned to a team, and there is no UIA or
        /// DCU telemetry within <see cref="TssLink.StaleAfter"/>. Staff must assign it on the
        /// TSS web page; nothing the client sends can change it.
        /// </summary>
        Unassigned = 1,

        /// <summary>
        /// TSS accepted a request or has sent telemetry, but there is no UIA or DCU telemetry
        /// within <see cref="TssLink.StaleAfter"/>. This is also the state after a working
        /// TSS goes silent, so it does not prove that TSS is still reachable; see
        /// <see cref="TssLink.IsAnswering"/>.
        /// </summary>
        Subscribed = 2,

        /// <summary>
        /// UIA or DCU telemetry arrived within <see cref="TssLink.StaleAfter"/>. Payload
        /// (SSU, SPM) telemetry alone does not count: it carries no switch data.
        /// </summary>
        Streaming = 3
    }
}
