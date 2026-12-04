namespace Suits.Core.Tss
{
    /// <summary>
    /// The six UIA switch bytes exactly as TSS sends them (device 2). True means the byte was
    /// nonzero. TSS sends 1 for ON or OPEN and 0 for OFF or CLOSED on every UIA switch.
    /// </summary>
    public sealed class UiaRaw
    {
        /// <summary>Size of the UIA telemetry data in bytes.</summary>
        public const int Size = 6;

        /// <summary>
        /// Creates a UIA sample from the six flags, in wire order.
        /// </summary>
        /// <param name="emuPower">Byte 0, EMU PWR.</param>
        /// <param name="waterSupply">Byte 1, WATER SUPPLY.</param>
        /// <param name="waterWaste">Byte 2, WATER WASTE.</param>
        /// <param name="o2Supply">Byte 3, OXYGEN EMU-1.</param>
        /// <param name="o2Vent">Byte 4, O2 VENT.</param>
        /// <param name="depressPump">Byte 5, DEPRESS PUMP.</param>
        public UiaRaw(bool emuPower, bool waterSupply, bool waterWaste, bool o2Supply, bool o2Vent, bool depressPump)
        {
            EmuPower = emuPower;
            WaterSupply = waterSupply;
            WaterWaste = waterWaste;
            O2Supply = o2Supply;
            O2Vent = o2Vent;
            DepressPump = depressPump;
        }

        /// <summary>Byte 0, EMU PWR (TSS key uia.eva_power). True is ON.</summary>
        public bool EmuPower { get; }

        /// <summary>Byte 1, WATER SUPPLY (TSS key uia.eva_water_supply). True is OPEN.</summary>
        public bool WaterSupply { get; }

        /// <summary>Byte 2, WATER WASTE (TSS key uia.eva_water_waste). True is OPEN.</summary>
        public bool WaterWaste { get; }

        /// <summary>Byte 3, OXYGEN EMU-1 (TSS key uia.eva_oxy). True is OPEN.</summary>
        public bool O2Supply { get; }

        /// <summary>Byte 4, O2 VENT (TSS key uia.oxy_vent). True is OPEN.</summary>
        public bool O2Vent { get; }

        /// <summary>Byte 5, DEPRESS PUMP (TSS key uia.depress). True is ON.</summary>
        public bool DepressPump { get; }

        /// <summary>
        /// Reads UIA telemetry data. Never throws.
        /// </summary>
        /// <param name="data">The data of a Telemetry packet for device 2.</param>
        /// <param name="uia">The sample, or null when the data is null or not exactly 6 bytes.</param>
        /// <returns>True when the data was read.</returns>
        public static bool TryParse(byte[] data, out UiaRaw uia)
        {
            if (data == null || data.Length != Size)
            {
                uia = null;
                return false;
            }
            uia = new UiaRaw(data[0] != 0, data[1] != 0, data[2] != 0, data[3] != 0, data[4] != 0, data[5] != 0);
            return true;
        }
    }
}
