using System;

namespace Suits.Core.Mission
{
    /// <summary>
    /// Normalized positions of the six DCU switches. Immutable; two instances with the same
    /// positions are equal.
    /// Compare with Equals: the == and != operators compare references, not values.
    /// </summary>
    public sealed class DcuState : IEquatable<DcuState>
    {
        /// <summary>A state in which every switch is Unknown. Stands in when there is no data.</summary>
        public static readonly DcuState Unknown = new DcuState(
            BatterySource.Unknown, PriSec.Unknown, ChannelAB.Unknown, PriSec.Unknown, OpenClosed.Unknown, ChannelAB.Unknown);

        /// <summary>
        /// Creates a DCU state.
        /// </summary>
        /// <param name="batt">BATT.</param>
        /// <param name="oxy">OXY.</param>
        /// <param name="comm">COMM.</param>
        /// <param name="fan">FAN.</param>
        /// <param name="pump">PUMP.</param>
        /// <param name="co2">CO2.</param>
        public DcuState(BatterySource batt, PriSec oxy, ChannelAB comm, PriSec fan, OpenClosed pump, ChannelAB co2)
        {
            Batt = batt;
            Oxy = oxy;
            Comm = comm;
            Fan = fan;
            Pump = pump;
            Co2 = co2;
        }

        /// <summary>BATT. Field "dcu.batt". Unknown for as long as TSS does not report it.</summary>
        public BatterySource Batt { get; }

        /// <summary>OXY. Field "dcu.oxy".</summary>
        public PriSec Oxy { get; }

        /// <summary>COMM. Field "dcu.comm".</summary>
        public ChannelAB Comm { get; }

        /// <summary>FAN. Field "dcu.fan".</summary>
        public PriSec Fan { get; }

        /// <summary>PUMP. Field "dcu.pump".</summary>
        public OpenClosed Pump { get; }

        /// <summary>CO2 scrubber. Field "dcu.co2".</summary>
        public ChannelAB Co2 { get; }

        /// <summary>
        /// Compares switch by switch.
        /// </summary>
        /// <param name="other">The state to compare with. Null is never equal.</param>
        /// <returns>True when all six positions are the same.</returns>
        public bool Equals(DcuState other)
        {
            return other != null
                && Batt == other.Batt
                && Oxy == other.Oxy
                && Comm == other.Comm
                && Fan == other.Fan
                && Pump == other.Pump
                && Co2 == other.Co2;
        }

        /// <summary>
        /// Compares switch by switch when the other object is a <see cref="DcuState"/>.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when it is a DCU state with the same six positions.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as DcuState);
        }

        /// <summary>
        /// Hash code consistent with <see cref="Equals(DcuState)"/>.
        /// </summary>
        /// <returns>A hash of the six positions.</returns>
        public override int GetHashCode()
        {
            // Each position is 0 to 2, so the six pack into one number without collisions.
            int hash = (int)Batt;
            hash = hash * 3 + (int)Oxy;
            hash = hash * 3 + (int)Comm;
            hash = hash * 3 + (int)Fan;
            hash = hash * 3 + (int)Pump;
            hash = hash * 3 + (int)Co2;
            return hash;
        }
    }
}
