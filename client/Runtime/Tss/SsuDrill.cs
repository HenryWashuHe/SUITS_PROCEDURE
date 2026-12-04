namespace Suits.Core.Tss
{
    /// <summary>
    /// One of the two drills of the SSU with its sensor: 15 bytes of SSU telemetry.
    /// </summary>
    public sealed class SsuDrill
    {
        /// <summary>Size of one drill block in bytes.</summary>
        internal const int Size = 15;

        private SsuDrill(SsuSensorState sensor, SsuDrillState state, SsuThermalState thermal,
            float depthCm, float temperatureC, float rpm)
        {
            Sensor = sensor;
            State = state;
            Thermal = thermal;
            DepthCm = depthCm;
            TemperatureC = temperatureC;
            Rpm = rpm;
        }

        /// <summary>Block byte 0: the seismic sensor this drill places.</summary>
        public SsuSensorState Sensor { get; }

        /// <summary>Block byte 1: what the drill is doing.</summary>
        public SsuDrillState State { get; }

        /// <summary>Block byte 2: the drill's thermal level.</summary>
        public SsuThermalState Thermal { get; }

        /// <summary>Block bytes 3 to 6: hole depth in centimetres. Targets are 50 cm (SP) and 80 cm (BB).</summary>
        public float DepthCm { get; }

        /// <summary>Block bytes 7 to 10: drill temperature in degrees Celsius. The drill locks at 35.</summary>
        public float TemperatureC { get; }

        /// <summary>Block bytes 11 to 14: drill speed in revolutions per minute, 0 to 600.</summary>
        public float Rpm { get; }

        /// <summary>
        /// Reads one drill block. The caller has checked that 15 bytes exist from the offset.
        /// </summary>
        internal static SsuDrill Read(byte[] data, int offset)
        {
            return new SsuDrill(
                ToSensorState(data[offset]),
                ToDrillState(data[offset + 1]),
                ToThermalState(data[offset + 2]),
                WireFloat.Read(data, offset + 3),
                WireFloat.Read(data, offset + 7),
                WireFloat.Read(data, offset + 11));
        }

        private static SsuSensorState ToSensorState(byte value)
        {
            return value <= (byte)SsuSensorState.Deployed ? (SsuSensorState)value : SsuSensorState.Unknown;
        }

        private static SsuDrillState ToDrillState(byte value)
        {
            return value <= (byte)SsuDrillState.Deployed ? (SsuDrillState)value : SsuDrillState.Unknown;
        }

        private static SsuThermalState ToThermalState(byte value)
        {
            return value <= (byte)SsuThermalState.Critical ? (SsuThermalState)value : SsuThermalState.Unknown;
        }
    }
}
