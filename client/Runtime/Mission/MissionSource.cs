namespace Suits.Core.Mission
{
    /// <summary>
    /// Where a sample of mission state came from.
    /// </summary>
    public enum MissionSource
    {
        /// <summary>The laptop backend, in a state.mission message.</summary>
        Backend = 0,

        /// <summary>The headset's own TSS link.</summary>
        TssDirect = 1,

        /// <summary>A scripted feed used for development without TSS.</summary>
        Mock = 2
    }
}
