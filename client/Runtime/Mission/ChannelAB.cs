namespace Suits.Core.Mission
{
    /// <summary>
    /// Position of an A/B switch (DCU COMM, CO2).
    /// </summary>
    public enum ChannelAB
    {
        /// <summary>The position cannot be told. Never treat it as a match.</summary>
        Unknown = 0,

        /// <summary>A.</summary>
        A = 1,

        /// <summary>B.</summary>
        B = 2
    }
}
