namespace Suits.Core.Tss
{
    /// <summary>
    /// State of one SSU drill. The value is the wire byte.
    /// </summary>
    public enum SsuDrillState : byte
    {
        /// <summary>Stopped. It starts drilling as soon as a speed is set.</summary>
        Idle = 0,

        /// <summary>Spinning. Depth and temperature are rising.</summary>
        Drilling = 1,

        /// <summary>Reached 35 degrees Celsius and locked itself until it cools to 25 degrees Celsius.</summary>
        Overheated = 2,

        /// <summary>Pulling out of the hole on its own.</summary>
        Retracting = 3,

        /// <summary>Fully out. The sensor can be deployed.</summary>
        Retracted = 4,

        /// <summary>The sensor is in place. This drill is finished.</summary>
        Deployed = 5,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
