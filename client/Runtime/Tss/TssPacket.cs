using System;

namespace Suits.Core.Tss
{
    /// <summary>
    /// One packet of the TSS stream protocol, without its length field and checksum.
    /// <see cref="PacketCodec"/> adds and checks those.
    /// </summary>
    public sealed class TssPacket
    {
        /// <summary>
        /// Creates a packet.
        /// </summary>
        /// <param name="timestamp">UNIX time in seconds.</param>
        /// <param name="deviceId">Device ID as sent on the wire, see <see cref="TssDevice"/>.</param>
        /// <param name="messageCode">Message code as sent on the wire, see <see cref="TssMessage"/>.</param>
        /// <param name="data">Message data. Null means no data. The array is kept, not copied.</param>
        public TssPacket(uint timestamp, ushort deviceId, ushort messageCode, byte[] data)
        {
            Timestamp = timestamp;
            DeviceId = deviceId;
            MessageCode = messageCode;
            Data = data ?? Array.Empty<byte>();
        }

        /// <summary>UNIX time in seconds, as set by the sender. TSS does not check it.</summary>
        public uint Timestamp { get; }

        /// <summary>
        /// The device the packet is from or about. Kept as the raw number so that a value
        /// outside <see cref="TssDevice"/> survives decoding.
        /// </summary>
        public ushort DeviceId { get; }

        /// <summary>
        /// What the packet is for. Kept as the raw number so that a value outside
        /// <see cref="TssMessage"/> survives decoding.
        /// </summary>
        public ushort MessageCode { get; }

        /// <summary>The message data. Never null; empty when the message has no data.</summary>
        public byte[] Data { get; }
    }
}
