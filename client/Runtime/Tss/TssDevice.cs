namespace Suits.Core.Tss
{
    /// <summary>
    /// Device IDs of the TSS stream protocol. The value is the number sent on the wire.
    /// </summary>
    public enum TssDevice : ushort
    {
        /// <summary>Display and Control Unit: the six suit switches.</summary>
        Dcu = 1,

        /// <summary>Umbilical Interface Assembly: the six EV-1 switches.</summary>
        Uia = 2,

        /// <summary>Solar Power Module, a payload (POI) device.</summary>
        Spm = 3,

        /// <summary>Seismometer Sensing Unit, a payload (POI) device.</summary>
        Ssu = 4,

        /// <summary>Comm Tower Station, a payload (POI) device. TSS sends no telemetry for it yet.</summary>
        Cts = 5,

        /// <summary>XRF scanner, a payload (POI) device. TSS sends no telemetry for it yet.</summary>
        Xrf = 6,

        /// <summary>A team device. Every packet a team sends, and every Ack from TSS, carries this ID.</summary>
        Team = 15
    }
}
