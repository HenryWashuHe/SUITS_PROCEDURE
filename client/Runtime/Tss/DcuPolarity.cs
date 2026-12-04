namespace Suits.Core.Tss
{
    /// <summary>
    /// Which byte value of the DCU's OXY, FAN and CO2 switches means the primary side
    /// (PRI for OXY and FAN, A for CO2). NASA's sources disagree, so it is a setting.
    /// </summary>
    public enum DcuPolarity
    {
        /// <summary>0 is PRI or A, 1 is SEC or B. What the TSS web page and peripheral table show.</summary>
        ZeroIsPrimary = 0,

        /// <summary>1 is PRI or A, 0 is SEC or B. What the TSS README packet table and simulation code say.</summary>
        OneIsPrimary = 1
    }
}
