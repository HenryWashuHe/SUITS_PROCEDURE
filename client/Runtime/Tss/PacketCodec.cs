using System;

namespace Suits.Core.Tss
{
    /// <summary>
    /// Encodes and decodes packets of the TSS stream protocol (UDP port 14141).
    /// Layout, all fields big-endian: timestamp (4 bytes), total length (2), device ID (2),
    /// message code (2), data, checksum (1). The total length counts every byte of the
    /// datagram. The checksum is the XOR of every byte before it, starting from 0.
    /// </summary>
    public static class PacketCodec
    {
        /// <summary>Bytes before the data: timestamp, length, device ID and message code.</summary>
        public const int HeaderSize = 10;

        /// <summary>Size of the smallest packet: a header and a checksum with no data.</summary>
        public const int MinPacketSize = HeaderSize + 1;

        /// <summary>Most data bytes a packet can carry, because the length field is 16 bits.</summary>
        public const int MaxDataSize = ushort.MaxValue - MinPacketSize;

        /// <summary>
        /// Builds the datagram for a packet.
        /// </summary>
        /// <param name="packet">The packet to encode.</param>
        /// <returns>A new array holding the whole datagram.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="packet"/> is null.</exception>
        /// <exception cref="ArgumentException">The data is longer than <see cref="MaxDataSize"/>.</exception>
        public static byte[] Encode(TssPacket packet)
        {
            if (packet == null)
            {
                throw new ArgumentNullException(nameof(packet));
            }
            if (packet.Data.Length > MaxDataSize)
            {
                throw new ArgumentException("Packet data is longer than the length field allows.", nameof(packet));
            }

            int length = MinPacketSize + packet.Data.Length;
            byte[] buffer = new byte[length];
            buffer[0] = (byte)(packet.Timestamp >> 24);
            buffer[1] = (byte)(packet.Timestamp >> 16);
            buffer[2] = (byte)(packet.Timestamp >> 8);
            buffer[3] = (byte)packet.Timestamp;
            buffer[4] = (byte)(length >> 8);
            buffer[5] = (byte)length;
            buffer[6] = (byte)(packet.DeviceId >> 8);
            buffer[7] = (byte)packet.DeviceId;
            buffer[8] = (byte)(packet.MessageCode >> 8);
            buffer[9] = (byte)packet.MessageCode;
            Array.Copy(packet.Data, 0, buffer, HeaderSize, packet.Data.Length);
            buffer[length - 1] = Checksum(buffer, length - 1);
            return buffer;
        }

        /// <summary>
        /// Checks a received datagram and reads its fields. Applies the same checks as TSS:
        /// at least 11 bytes, length field equal to the bytes received, correct checksum.
        /// Never throws, whatever the input.
        /// </summary>
        /// <param name="buffer">Buffer holding the datagram from index 0.</param>
        /// <param name="length">Number of bytes received. May be less than the buffer size.</param>
        /// <param name="packet">The decoded packet with its own copy of the data, or null when rejected.</param>
        /// <param name="error">Why the datagram was rejected, or <see cref="PacketError.None"/>.</param>
        /// <returns>True when the datagram is a valid packet.</returns>
        public static bool TryDecode(byte[] buffer, int length, out TssPacket packet, out PacketError error)
        {
            packet = null;
            if (buffer == null || length < 0 || length > buffer.Length)
            {
                error = PacketError.BadBuffer;
                return false;
            }
            if (length < MinPacketSize)
            {
                error = PacketError.TooShort;
                return false;
            }
            if (((buffer[4] << 8) | buffer[5]) != length)
            {
                error = PacketError.LengthMismatch;
                return false;
            }
            if (Checksum(buffer, length - 1) != buffer[length - 1])
            {
                error = PacketError.BadChecksum;
                return false;
            }

            uint timestamp = ((uint)buffer[0] << 24) | ((uint)buffer[1] << 16) | ((uint)buffer[2] << 8) | buffer[3];
            ushort deviceId = (ushort)((buffer[6] << 8) | buffer[7]);
            ushort messageCode = (ushort)((buffer[8] << 8) | buffer[9]);
            byte[] data = new byte[length - MinPacketSize];
            Array.Copy(buffer, HeaderSize, data, 0, data.Length);

            packet = new TssPacket(timestamp, deviceId, messageCode, data);
            error = PacketError.None;
            return true;
        }

        private static byte Checksum(byte[] buffer, int count)
        {
            byte checksum = 0;
            for (int i = 0; i < count; i++)
            {
                checksum ^= buffer[i];
            }
            return checksum;
        }
    }
}
