namespace Suits.Core.Mission
{
    /// <summary>
    /// Position of a PRI/SEC switch (DCU OXY, FAN).
    /// </summary>
    public enum PriSec
    {
        /// <summary>The position cannot be told. Never treat it as a match.</summary>
        Unknown = 0,

        /// <summary>PRI, the primary system.</summary>
        Pri = 1,

        /// <summary>SEC, the secondary system.</summary>
        Sec = 2
    }
}
