namespace Suits.Core.Mission
{
    /// <summary>
    /// The upper-case text of each switch position, exactly as the headset-backend contract
    /// spells it in state.mission.
    /// </summary>
    internal static class SwitchText
    {
        public static string Of(OnOff value)
        {
            switch (value)
            {
                case OnOff.On: return "ON";
                case OnOff.Off: return "OFF";
                default: return FieldValue.UnknownText;
            }
        }

        public static string Of(OpenClosed value)
        {
            switch (value)
            {
                case OpenClosed.Open: return "OPEN";
                case OpenClosed.Closed: return "CLOSED";
                default: return FieldValue.UnknownText;
            }
        }

        public static string Of(PriSec value)
        {
            switch (value)
            {
                case PriSec.Pri: return "PRI";
                case PriSec.Sec: return "SEC";
                default: return FieldValue.UnknownText;
            }
        }

        public static string Of(ChannelAB value)
        {
            switch (value)
            {
                case ChannelAB.A: return "A";
                case ChannelAB.B: return "B";
                default: return FieldValue.UnknownText;
            }
        }

        public static string Of(BatterySource value)
        {
            switch (value)
            {
                case BatterySource.Umb: return "UMB";
                case BatterySource.Local: return "LOCAL";
                default: return FieldValue.UnknownText;
            }
        }
    }
}
