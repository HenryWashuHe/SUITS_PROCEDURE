using System;
using Suits.Core.Mission;

namespace Suits.Core.Tss
{
    /// <summary>
    /// Turns raw TSS switch bytes into normalized switch positions. This is the one place
    /// that knows NASA's byte meanings and their open questions:
    /// the polarity of the DCU's OXY, FAN and CO2 bytes, and whether the DCU battery byte
    /// can be believed. Change a setting here and every consumer follows.
    /// </summary>
    public sealed class SwitchMapper
    {
        /// <summary>
        /// Creates a mapper with today's defaults: 0 is PRI or A on OXY, FAN and CO2, and the
        /// battery byte is not trusted.
        /// </summary>
        public SwitchMapper() : this(DcuPolarity.ZeroIsPrimary, false)
        {
        }

        /// <summary>
        /// Creates a mapper with chosen settings.
        /// </summary>
        /// <param name="dcuPolarity">Which byte value means PRI (OXY, FAN) or A (CO2).</param>
        /// <param name="batteryByteTrusted">
        /// False reports the DCU battery as Unknown whatever the byte says. True reads 0 as
        /// LOCAL and 1 as UMB; use it only once TSS sends a real value.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dcuPolarity"/> is not a defined value.</exception>
        public SwitchMapper(DcuPolarity dcuPolarity, bool batteryByteTrusted)
        {
            if (dcuPolarity != DcuPolarity.ZeroIsPrimary && dcuPolarity != DcuPolarity.OneIsPrimary)
            {
                throw new ArgumentOutOfRangeException(nameof(dcuPolarity));
            }
            DcuPolarity = dcuPolarity;
            BatteryByteTrusted = batteryByteTrusted;
        }

        /// <summary>Which byte value of the DCU's OXY, FAN and CO2 switches means PRI or A.</summary>
        public DcuPolarity DcuPolarity { get; }

        /// <summary>
        /// Whether the DCU battery byte is believed. False by default, because the current TSS
        /// sends 0 for it whatever the switch says, and reading that 0 as LOCAL would pass a
        /// "BATT - LOCAL" step falsely.
        /// </summary>
        public bool BatteryByteTrusted { get; }

        /// <summary>
        /// Maps a UIA sample. Every UIA byte is 1 for ON or OPEN and 0 for OFF or CLOSED.
        /// </summary>
        /// <param name="raw">The sample from TSS.</param>
        /// <returns>The normalized switch positions. No UIA switch is ever Unknown.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="raw"/> is null.</exception>
        public UiaState MapUia(UiaRaw raw)
        {
            if (raw == null)
            {
                throw new ArgumentNullException(nameof(raw));
            }
            return new UiaState(
                raw.EmuPower ? OnOff.On : OnOff.Off,
                raw.WaterSupply ? OpenClosed.Open : OpenClosed.Closed,
                raw.WaterWaste ? OpenClosed.Open : OpenClosed.Closed,
                raw.O2Supply ? OpenClosed.Open : OpenClosed.Closed,
                raw.O2Vent ? OpenClosed.Open : OpenClosed.Closed,
                raw.DepressPump ? OnOff.On : OnOff.Off);
        }

        /// <summary>
        /// Maps a DCU sample. COMM is 0 for A and 1 for B; PUMP is 0 for CLOSED and 1 for OPEN.
        /// OXY, FAN and CO2 follow <see cref="DcuPolarity"/>; BATT follows <see cref="BatteryByteTrusted"/>.
        /// </summary>
        /// <param name="raw">The sample from TSS.</param>
        /// <returns>The normalized switch positions.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="raw"/> is null.</exception>
        public DcuState MapDcu(DcuRaw raw)
        {
            if (raw == null)
            {
                throw new ArgumentNullException(nameof(raw));
            }
            bool primaryByte = DcuPolarity == DcuPolarity.OneIsPrimary;
            return new DcuState(
                MapBattery(raw.Battery),
                raw.Oxygen == primaryByte ? PriSec.Pri : PriSec.Sec,
                raw.Comm ? ChannelAB.B : ChannelAB.A,
                raw.Fan == primaryByte ? PriSec.Pri : PriSec.Sec,
                raw.Pump ? OpenClosed.Open : OpenClosed.Closed,
                raw.Co2 == primaryByte ? ChannelAB.A : ChannelAB.B);
        }

        private BatterySource MapBattery(bool batteryByte)
        {
            if (!BatteryByteTrusted)
            {
                return BatterySource.Unknown;
            }
            return batteryByte ? BatterySource.Umb : BatterySource.Local;
        }
    }
}
