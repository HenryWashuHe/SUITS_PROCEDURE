namespace Suits.Core.Tss
{
    /// <summary>
    /// Telemetry of the Seismometer Sensing Unit (device 4): 34 bytes. Layout: power, status,
    /// mode, the SP drill block (15 bytes from byte 3), the BB drill block (15 bytes from
    /// byte 18), keep-out (byte 33).
    /// </summary>
    public sealed class SsuTelemetry
    {
        /// <summary>Size of the SSU telemetry data in bytes.</summary>
        public const int Size = 34;

        private const int ShortPeriodOffset = 3;
        private const int BroadbandOffset = ShortPeriodOffset + SsuDrill.Size;
        private const int KeepoutOffset = BroadbandOffset + SsuDrill.Size;

        private SsuTelemetry(bool power, SsuStatus status, SsuMode mode, SsuDrill shortPeriod, SsuDrill broadband,
            SsuKeepout keepout)
        {
            Power = power;
            Status = status;
            Mode = mode;
            ShortPeriod = shortPeriod;
            Broadband = broadband;
            Keepout = keepout;
        }

        /// <summary>Byte 0: true when the unit is powered. Switching power off wipes all progress.</summary>
        public bool Power { get; }

        /// <summary>Byte 1: overall status.</summary>
        public SsuStatus Status { get; }

        /// <summary>Byte 2: which drill is selected.</summary>
        public SsuMode Mode { get; }

        /// <summary>Bytes 3 to 17: the short period (SP) drill and sensor. Never null.</summary>
        public SsuDrill ShortPeriod { get; }

        /// <summary>Bytes 18 to 32: the broadband (BB) drill and sensor. Never null.</summary>
        public SsuDrill Broadband { get; }

        /// <summary>Byte 33: the keep-out zone.</summary>
        public SsuKeepout Keepout { get; }

        /// <summary>
        /// Reads SSU telemetry data. Never throws.
        /// </summary>
        /// <param name="data">The data of a Telemetry packet for device 4.</param>
        /// <param name="ssu">The sample, or null when the data is null or not exactly 34 bytes.</param>
        /// <returns>True when the data was read.</returns>
        public static bool TryParse(byte[] data, out SsuTelemetry ssu)
        {
            if (data == null || data.Length != Size)
            {
                ssu = null;
                return false;
            }
            ssu = new SsuTelemetry(
                data[0] != 0,
                ToStatus(data[1]),
                ToMode(data[2]),
                SsuDrill.Read(data, ShortPeriodOffset),
                SsuDrill.Read(data, BroadbandOffset),
                ToKeepout(data[KeepoutOffset]));
            return true;
        }

        private static SsuStatus ToStatus(byte value)
        {
            return value <= (byte)SsuStatus.Complete ? (SsuStatus)value : SsuStatus.Unknown;
        }

        private static SsuMode ToMode(byte value)
        {
            return value <= (byte)SsuMode.Broadband ? (SsuMode)value : SsuMode.Unknown;
        }

        private static SsuKeepout ToKeepout(byte value)
        {
            return value <= (byte)SsuKeepout.Breached ? (SsuKeepout)value : SsuKeepout.Unknown;
        }
    }
}
