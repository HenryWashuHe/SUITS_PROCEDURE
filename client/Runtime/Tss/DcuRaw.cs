namespace Suits.Core.Tss
{
    /// <summary>
    /// The six DCU switch bytes exactly as TSS sends them (device 1). True means the byte was
    /// nonzero. What a byte means (PRI or SEC, A or B) is not decided here: NASA's sources
    /// disagree, so <see cref="SwitchMapper"/> holds that decision.
    /// </summary>
    public sealed class DcuRaw
    {
        /// <summary>Size of the DCU telemetry data in bytes.</summary>
        public const int Size = 6;

        /// <summary>
        /// Creates a DCU sample from the six flags, in wire order.
        /// </summary>
        /// <param name="battery">Byte 0, BATT.</param>
        /// <param name="oxygen">Byte 1, OXY.</param>
        /// <param name="comm">Byte 2, COMM.</param>
        /// <param name="fan">Byte 3, FAN.</param>
        /// <param name="pump">Byte 4, PUMP.</param>
        /// <param name="co2">Byte 5, CO2.</param>
        public DcuRaw(bool battery, bool oxygen, bool comm, bool fan, bool pump, bool co2)
        {
            Battery = battery;
            Oxygen = oxygen;
            Comm = comm;
            Fan = fan;
            Pump = pump;
            Co2 = co2;
        }

        /// <summary>
        /// Byte 0, BATT. The current TSS always sends 0 here whatever the switch says, because
        /// it reads a key (dcu.batt.lu) that does not exist.
        /// </summary>
        public bool Battery { get; }

        /// <summary>Byte 1, OXY (TSS key dcu.oxy).</summary>
        public bool Oxygen { get; }

        /// <summary>Byte 2, COMM (TSS key dcu.comm).</summary>
        public bool Comm { get; }

        /// <summary>Byte 3, FAN (TSS key dcu.fan).</summary>
        public bool Fan { get; }

        /// <summary>Byte 4, PUMP (TSS key dcu.pump).</summary>
        public bool Pump { get; }

        /// <summary>Byte 5, CO2 (TSS key dcu.co2).</summary>
        public bool Co2 { get; }

        /// <summary>
        /// Reads DCU telemetry data. Never throws.
        /// </summary>
        /// <param name="data">The data of a Telemetry packet for device 1.</param>
        /// <param name="dcu">The sample, or null when the data is null or not exactly 6 bytes.</param>
        /// <returns>True when the data was read.</returns>
        public static bool TryParse(byte[] data, out DcuRaw dcu)
        {
            if (data == null || data.Length != Size)
            {
                dcu = null;
                return false;
            }
            dcu = new DcuRaw(data[0] != 0, data[1] != 0, data[2] != 0, data[3] != 0, data[4] != 0, data[5] != 0);
            return true;
        }
    }
}
