namespace Suits.Core.Mission
{
    /// <summary>
    /// The groups of the normalized mission state. Each group arrives, ages and goes stale
    /// as a whole.
    /// </summary>
    public enum MissionGroup
    {
        /// <summary>The six UIA switches. Field paths start with "uia.".</summary>
        Uia = 0,

        /// <summary>The six DCU switches. Field paths start with "dcu.".</summary>
        Dcu = 1,

        /// <summary>Suit telemetry numbers. Field paths start with "suit.".</summary>
        Suit = 2,

        /// <summary>The four suit error flags. Field paths start with "error.".</summary>
        Error = 3,

        /// <summary>EVA status. Field paths start with "eva.".</summary>
        Eva = 4
    }
}
