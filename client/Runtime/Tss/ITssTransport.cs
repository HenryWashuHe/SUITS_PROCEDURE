using System;

namespace Suits.Core.Tss
{
    /// <summary>
    /// Carries datagrams to and from one TSS. TSS replies to the address and port a request
    /// came from, so an implementation sends and receives on the same socket.
    /// </summary>
    public interface ITssTransport
    {
        /// <summary>
        /// Raised for every datagram received: the buffer and the number of valid bytes in it.
        /// It may be raised on a thread other than the caller's. The buffer belongs to the
        /// transport and is valid only during the call, so a handler that keeps the bytes
        /// copies them. A handler must not throw.
        /// </summary>
        event Action<byte[], int> Received;

        /// <summary>
        /// Sends one datagram to TSS. Delivery is not guaranteed, as with any UDP send, and a
        /// network failure must not throw: the datagram is dropped.
        /// </summary>
        /// <param name="datagram">The whole datagram.</param>
        void Send(byte[] datagram);
    }
}
