using System;

namespace Suits.Core.Tss
{
    /// <summary>
    /// Reads the 4-byte big-endian IEEE-754 floats that TSS puts in payload telemetry.
    /// </summary>
    internal static class WireFloat
    {
        public static float Read(byte[] data, int offset)
        {
            return FromBytes(data[offset], data[offset + 1], data[offset + 2], data[offset + 3]);
        }

        public static float FromBytes(byte b0, byte b1, byte b2, byte b3)
        {
            return BitConverter.Int32BitsToSingle((b0 << 24) | (b1 << 16) | (b2 << 8) | b3);
        }
    }
}
