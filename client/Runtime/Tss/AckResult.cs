namespace Suits.Core.Tss
{
    /// <summary>
    /// The one data byte of an Ack packet: how TSS answered a Subscribe or Unsubscribe.
    /// </summary>
    public enum AckResult : byte
    {
        /// <summary>The request was applied.</summary>
        Ok = 0,

        /// <summary>This device is not in a group that has a team yet. Staff assign it on the TSS web page.</summary>
        NotAssigned = 1,

        /// <summary>The Subscribe named an unknown device, or its data was not 2 bytes.</summary>
        BadSubscribe = 2
    }
}
