namespace Suits.Core.Mission
{
    /// <summary>
    /// Position of an OPEN/CLOSED valve switch (UIA water and oxygen valves, DCU PUMP).
    /// </summary>
    public enum OpenClosed
    {
        /// <summary>The position cannot be told. Never treat it as a match.</summary>
        Unknown = 0,

        /// <summary>CLOSED.</summary>
        Closed = 1,

        /// <summary>OPEN.</summary>
        Open = 2
    }
}
