using System;
using System.Collections.Generic;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    /// <summary>
    /// A transport with no socket: it records what is sent and lets a test deliver datagrams.
    /// </summary>
    internal sealed class FakeTransport : ITssTransport
    {
        public event Action<byte[], int> Received;

        public List<string> SentHex { get; } = new List<string>();

        public bool HasListener
        {
            get { return Received != null; }
        }

        public void Send(byte[] datagram)
        {
            SentHex.Add(Hex.ToText(datagram));
        }

        public void Deliver(byte[] datagram)
        {
            Deliver(datagram, datagram.Length);
        }

        public void Deliver(byte[] buffer, int length)
        {
            Action<byte[], int> handler = Received;
            if (handler != null)
            {
                handler(buffer, length);
            }
        }

        public void DeliverHex(string hex)
        {
            Deliver(Hex.ToBytes(hex));
        }
    }
}
