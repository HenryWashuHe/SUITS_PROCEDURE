namespace Suits.Core.Tss
{
    /// <summary>
    /// Telemetry of the Solar Power Module (device 3). The layout is 32 bytes, but the current
    /// TSS sends only 31 and so cuts the last float (the sun azimuth hint) one byte short.
    /// Both sizes are accepted.
    /// </summary>
    public sealed class SpmTelemetry
    {
        /// <summary>Size of the complete SPM telemetry data in bytes.</summary>
        public const int FullSize = 32;

        /// <summary>Size the current TSS sends: the last byte of the sun azimuth hint is missing.</summary>
        public const int TruncatedSize = 31;

        private SpmTelemetry(byte[] data, float sunAzimuthApproxDeg, bool sunAzimuthTruncated)
        {
            Power = data[0] != 0;
            Status = ToStatus(data[1]);
            Mode = ToMode(data[2]);
            Level = data[3] != 0;
            LevelLocked = data[4] != 0;
            Truss = ToTrussState(data[5]);
            AzimuthAligned = data[6] != 0;
            OrientationLocked = data[7] != 0;
            TiltXDeg = WireFloat.Read(data, 8);
            TiltYDeg = WireFloat.Read(data, 12);
            TrussHeight = WireFloat.Read(data, 16);
            AzimuthDeg = WireFloat.Read(data, 20);
            Voltage = WireFloat.Read(data, 24);
            SunAzimuthApproxDeg = sunAzimuthApproxDeg;
            SunAzimuthTruncated = sunAzimuthTruncated;
        }

        /// <summary>Byte 0: true when the unit is powered. Any power switch off resets the unit.</summary>
        public bool Power { get; }

        /// <summary>Byte 1: overall status.</summary>
        public SpmStatus Status { get; }

        /// <summary>Byte 2: what the joystick moves.</summary>
        public SpmMode Mode { get; }

        /// <summary>Byte 3: true while the platform tilt is within 1 degree of level.</summary>
        public bool Level { get; }

        /// <summary>Byte 4: true once the level has been locked.</summary>
        public bool LevelLocked { get; }

        /// <summary>Byte 5: state of the truss.</summary>
        public SpmTrussState Truss { get; }

        /// <summary>Byte 6: true once a verify has found the array within 1 degree of the sun.</summary>
        public bool AzimuthAligned { get; }

        /// <summary>Byte 7: true while the array's orientation is locked.</summary>
        public bool OrientationLocked { get; }

        /// <summary>Bytes 8 to 11: platform tilt about X in degrees. 0 is level.</summary>
        public float TiltXDeg { get; }

        /// <summary>Bytes 12 to 15: platform tilt about Y in degrees. 0 is level.</summary>
        public float TiltYDeg { get; }

        /// <summary>Bytes 16 to 19: truss height as a fraction, 0.0 (stowed) to 1.0 (fully raised).</summary>
        public float TrussHeight { get; }

        /// <summary>Bytes 20 to 23: array azimuth in degrees, 0 to 360.</summary>
        public float AzimuthDeg { get; }

        /// <summary>Bytes 24 to 27: array voltage in volts. Peaks near 30 facing the sun; each reading is noisy by about 1 V.</summary>
        public float Voltage { get; }

        /// <summary>
        /// Bytes 28 to 31: rough direction of the sun in degrees, rounded by TSS to the nearest
        /// 10, so the real sun can be 5 degrees either way. When only 31 bytes arrived, the
        /// missing last byte is taken as 0x00. That recovers the value exactly, because the
        /// last byte of a float holding a whole number below 65536 is always zero.
        /// </summary>
        public float SunAzimuthApproxDeg { get; }

        /// <summary>True when the data was 31 bytes and the sun azimuth hint was rebuilt as described on <see cref="SunAzimuthApproxDeg"/>.</summary>
        public bool SunAzimuthTruncated { get; }

        /// <summary>
        /// Reads SPM telemetry data. Never throws.
        /// </summary>
        /// <param name="data">The data of a Telemetry packet for device 3.</param>
        /// <param name="spm">The sample, or null when the data is null or neither 31 nor 32 bytes.</param>
        /// <returns>True when the data was read.</returns>
        public static bool TryParse(byte[] data, out SpmTelemetry spm)
        {
            if (data == null || (data.Length != FullSize && data.Length != TruncatedSize))
            {
                spm = null;
                return false;
            }
            bool truncated = data.Length == TruncatedSize;
            byte lastByte = truncated ? (byte)0 : data[31];
            float sunAzimuth = WireFloat.FromBytes(data[28], data[29], data[30], lastByte);
            spm = new SpmTelemetry(data, sunAzimuth, truncated);
            return true;
        }

        private static SpmStatus ToStatus(byte value)
        {
            return value <= (byte)SpmStatus.Complete ? (SpmStatus)value : SpmStatus.Unknown;
        }

        private static SpmMode ToMode(byte value)
        {
            return value <= (byte)SpmMode.Orient ? (SpmMode)value : SpmMode.Unknown;
        }

        private static SpmTrussState ToTrussState(byte value)
        {
            return value <= (byte)SpmTrussState.Locked ? (SpmTrussState)value : SpmTrussState.Unknown;
        }
    }
}
