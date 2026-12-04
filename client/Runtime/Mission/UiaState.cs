using System;

namespace Suits.Core.Mission
{
    /// <summary>
    /// Normalized positions of the six UIA switches for EV-1. Immutable; two instances with
    /// the same positions are equal.
    /// Compare with Equals: the == and != operators compare references, not values.
    /// </summary>
    public sealed class UiaState : IEquatable<UiaState>
    {
        /// <summary>A state in which every switch is Unknown. Stands in when there is no data.</summary>
        public static readonly UiaState Unknown = new UiaState(
            OnOff.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OnOff.Unknown);

        /// <summary>
        /// Creates a UIA state.
        /// </summary>
        /// <param name="emuPower">EMU PWR.</param>
        /// <param name="waterSupply">WATER SUPPLY.</param>
        /// <param name="waterWaste">WATER WASTE.</param>
        /// <param name="o2Supply">OXYGEN EMU-1.</param>
        /// <param name="o2Vent">O2 VENT.</param>
        /// <param name="depressPump">DEPRESS PUMP.</param>
        public UiaState(OnOff emuPower, OpenClosed waterSupply, OpenClosed waterWaste, OpenClosed o2Supply,
            OpenClosed o2Vent, OnOff depressPump)
        {
            EmuPower = emuPower;
            WaterSupply = waterSupply;
            WaterWaste = waterWaste;
            O2Supply = o2Supply;
            O2Vent = o2Vent;
            DepressPump = depressPump;
        }

        /// <summary>EMU PWR. Field "uia.emu_power".</summary>
        public OnOff EmuPower { get; }

        /// <summary>WATER SUPPLY. Field "uia.water_supply".</summary>
        public OpenClosed WaterSupply { get; }

        /// <summary>WATER WASTE. Field "uia.water_waste".</summary>
        public OpenClosed WaterWaste { get; }

        /// <summary>OXYGEN EMU-1, the oxygen supply valve. Field "uia.o2_supply".</summary>
        public OpenClosed O2Supply { get; }

        /// <summary>O2 VENT. Field "uia.o2_vent".</summary>
        public OpenClosed O2Vent { get; }

        /// <summary>DEPRESS PUMP. Field "uia.depress_pump".</summary>
        public OnOff DepressPump { get; }

        /// <summary>
        /// Compares switch by switch.
        /// </summary>
        /// <param name="other">The state to compare with. Null is never equal.</param>
        /// <returns>True when all six positions are the same.</returns>
        public bool Equals(UiaState other)
        {
            return other != null
                && EmuPower == other.EmuPower
                && WaterSupply == other.WaterSupply
                && WaterWaste == other.WaterWaste
                && O2Supply == other.O2Supply
                && O2Vent == other.O2Vent
                && DepressPump == other.DepressPump;
        }

        /// <summary>
        /// Compares switch by switch when the other object is a <see cref="UiaState"/>.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when it is a UIA state with the same six positions.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as UiaState);
        }

        /// <summary>
        /// Hash code consistent with <see cref="Equals(UiaState)"/>.
        /// </summary>
        /// <returns>A hash of the six positions.</returns>
        public override int GetHashCode()
        {
            // Each position is 0 to 2, so the six pack into one number without collisions.
            int hash = (int)EmuPower;
            hash = hash * 3 + (int)WaterSupply;
            hash = hash * 3 + (int)WaterWaste;
            hash = hash * 3 + (int)O2Supply;
            hash = hash * 3 + (int)O2Vent;
            hash = hash * 3 + (int)DepressPump;
            return hash;
        }
    }
}
