using System;
using System.Text;

namespace Suits.Core.Tests
{
    /// <summary>
    /// Converts between byte arrays and the lower-case hex text used in the TSS reference.
    /// </summary>
    internal static class Hex
    {
        public static byte[] ToBytes(string hex)
        {
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return bytes;
        }

        public static string ToText(byte[] bytes)
        {
            StringBuilder text = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                text.Append(value.ToString("x2"));
            }
            return text.ToString();
        }
    }
}
