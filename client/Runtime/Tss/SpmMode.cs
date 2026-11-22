namespace Suits.Core.Tss
{
    /// <summary>
    /// Byte 2 of SPM telemetry: what the joystick moves. The value is the wire byte.
    /// </summary>
    public enum SpmMode : byte
    {
        /// <summary>The joystick tilts the platform.</summary>
        Level = 0,

        /// <summary>The joystick turns the array.</summary>
        Orient = 1,

        /// <summary>TSS sent 255 or a value this code does not know. Treat as "cannot tell".</summary>
        Unknown = 255
    }
}
