namespace Suits.Core.Tss
{
    /// <summary>
    /// Builds the two datagrams a team device may send to TSS. TSS ignores every other
    /// message code from a team.
    /// </summary>
    public static class TssRequests
    {
        /// <summary>
        /// Builds a Subscribe datagram. DCU and UIA can be subscribed at any time. SPM, SSU,
        /// CTS and XRF share one slot: subscribing to one replaces the other. TSS answers
        /// <see cref="AckResult.BadSubscribe"/> for any other device.
        /// </summary>
        /// <param name="device">The device whose telemetry is wanted.</param>
        /// <param name="unixTime">UNIX time in seconds for the header. TSS does not check it.</param>
        /// <returns>The datagram, ready to send.</returns>
        public static byte[] BuildSubscribe(TssDevice device, uint unixTime)
        {
            ushort target = (ushort)device;
            byte[] data = { (byte)(target >> 8), (byte)target };
            return PacketCodec.Encode(new TssPacket(unixTime, (ushort)TssDevice.Team, (ushort)TssMessage.Subscribe, data));
        }

        /// <summary>
        /// Builds an Unsubscribe datagram. It clears the payload (POI) subscription of the
        /// whole group; DCU and UIA stay subscribed.
        /// </summary>
        /// <param name="unixTime">UNIX time in seconds for the header. TSS does not check it.</param>
        /// <returns>The datagram, ready to send.</returns>
        public static byte[] BuildUnsubscribe(uint unixTime)
        {
            return PacketCodec.Encode(new TssPacket(unixTime, (ushort)TssDevice.Team, (ushort)TssMessage.Unsubscribe, null));
        }
    }
}
