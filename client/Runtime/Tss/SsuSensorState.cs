namespace Suits.Core.Tss
{
    /// <summary>
    /// State of one SSU seismic sensor. The value is the wire byte.
    /// </summary>
    public enum SsuSensorState : byte
    {
        /// <summary>Not deployed yet. TSS's README calls this value NOT READY.</summary>
        Stowed = 0,

        /// <summary>Ready to be deployed.</summary>
        Primed = 1,

        /// <summary>In place. This sensor is finished.</summary>
        Deployed = 2,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
