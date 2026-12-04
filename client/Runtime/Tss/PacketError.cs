namespace Suits.Core.Tss
{
    /// <summary>
    /// Why <see cref="PacketCodec.TryDecode"/> rejected a datagram.
    /// </summary>
    public enum PacketError
    {
        /// <summary>The datagram is a valid packet.</summary>
        None = 0,

        /// <summary>The buffer is null, or the given length is negative or larger than the buffer.</summary>
        BadBuffer = 1,

        /// <summary>Fewer than 11 bytes: a packet is at least a 10-byte header and a checksum.</summary>
        TooShort = 2,

        /// <summary>The length field does not equal the number of bytes received.</summary>
        LengthMismatch = 3,

        /// <summary>The last byte is not the XOR of all bytes before it.</summary>
        BadChecksum = 4
    }
}
