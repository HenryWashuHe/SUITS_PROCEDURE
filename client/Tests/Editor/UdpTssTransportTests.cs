using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    /// <summary>
    /// UdpTssTransport against a stand-in TSS socket on the loopback address. No real TSS is
    /// needed. Waits are on events with a timeout, never fixed sleeps.
    /// (One check, for a port becoming free, has no event to wait on and looks every 10 ms.)
    /// </summary>
    [TestFixture]
    public class UdpTssTransportTests
    {
        private const int TimeoutMs = 5000;

        private UdpClient _fakeTss;
        private UdpTssTransport _transport;

        [SetUp]
        public void SetUp()
        {
            _fakeTss = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            _fakeTss.Client.ReceiveTimeout = TimeoutMs;
            int port = ((IPEndPoint)_fakeTss.Client.LocalEndPoint).Port;
            _transport = new UdpTssTransport("127.0.0.1", port);
        }

        [TearDown]
        public void TearDown()
        {
            _transport.Dispose();
            _fakeTss.Close();
        }

        private IPEndPoint SendAndGetClientAddress(byte[] datagram)
        {
            _transport.Send(datagram);
            IPEndPoint client = new IPEndPoint(IPAddress.Any, 0);
            byte[] received = _fakeTss.Receive(ref client);
            Assert.That(received, Is.EqualTo(datagram));
            return client;
        }

        // Tells whether a socket can be bound to the port, which shows that its previous
        // owner is closed. A closed port raises no event, and a runtime may close the socket
        // a moment after Close returns, so this looks every 10 ms until the timeout.
        private static bool PortBecomesFree(int port)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < TimeoutMs)
            {
                try
                {
                    new UdpClient(port, AddressFamily.InterNetwork).Close();
                    return true;
                }
                catch (SocketException)
                {
                    Thread.Sleep(10);
                }
            }
            return false;
        }

        [Test]
        public void Send_DeliversTheDatagramToTss()
        {
            SendAndGetClientAddress(Hex.ToBytes("691b90a7000d000f0001000244"));

            Assert.That(_transport.SendErrors, Is.EqualTo(0));
        }

        [Test]
        public void Received_IsRaisedForRepliesToTheSendingPort_OnABackgroundThread()
        {
            byte[] reply = Hex.ToBytes("691b90a7000c000f00040042");
            byte[] seen = null;
            int seenLength = -1;
            int handlerThread = -1;
            ManualResetEventSlim arrived = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) =>
            {
                seen = (byte[])buffer.Clone();
                seenLength = length;
                handlerThread = Thread.CurrentThread.ManagedThreadId;
                arrived.Set();
            };

            IPEndPoint client = SendAndGetClientAddress(new byte[] { 1 });
            _fakeTss.Send(reply, reply.Length, client);

            Assert.That(arrived.Wait(TimeoutMs), Is.True, "no datagram arrived");
            Assert.That(seenLength, Is.EqualTo(reply.Length));
            Assert.That(seen, Is.EqualTo(reply));
            Assert.That(handlerThread, Is.Not.EqualTo(Thread.CurrentThread.ManagedThreadId));
        }

        [Test]
        public void Received_IgnoresDatagramsFromOtherAddresses()
        {
            int count = 0;
            ManualResetEventSlim arrived = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) =>
            {
                // Count first: the test thread reads the count as soon as the event is set.
                Interlocked.Increment(ref count);
                if (buffer[0] == 2)
                {
                    arrived.Set();
                }
            };
            IPEndPoint client = SendAndGetClientAddress(new byte[] { 1 });

            using (UdpClient stranger = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                stranger.Send(new byte[] { 9 }, 1, client);
            }
            _fakeTss.Send(new byte[] { 2 }, 1, client);

            Assert.That(arrived.Wait(TimeoutMs), Is.True, "no datagram arrived");
            Assert.That(count, Is.EqualTo(1), "the stranger's datagram, sent first, must have been dropped");
        }

        [Test]
        public void ReceiveLoop_SurvivesAHandlerThatThrows()
        {
            ManualResetEventSlim second = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) =>
            {
                if (buffer[0] == 1)
                {
                    throw new InvalidOperationException("handler fault");
                }
                second.Set();
            };
            IPEndPoint client = SendAndGetClientAddress(new byte[] { 1 });

            _fakeTss.Send(new byte[] { 1 }, 1, client);
            _fakeTss.Send(new byte[] { 2 }, 1, client);

            Assert.That(second.Wait(TimeoutMs), Is.True, "the loop stopped after the handler threw");
            Assert.That(_transport.ReceiveErrors, Is.EqualTo(1));
        }

        /// <summary>
        /// TSS is down, then comes up. On Windows (and so on the headset) a send to a closed
        /// port makes the next receive fail with "connection reset"; the receive loop must
        /// survive that. Linux reports no error here, so there the test only shows that
        /// a late TSS is heard.
        /// </summary>
        [Test]
        public void Received_StillWorksWhenTssStartsAfterSendsToAClosedPort()
        {
            int port;
            using (UdpClient probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                port = ((IPEndPoint)probe.Client.LocalEndPoint).Port;
            }
            ManualResetEventSlim arrived = new ManualResetEventSlim(false);
            using (UdpTssTransport transport = new UdpTssTransport("127.0.0.1", port))
            {
                transport.Received += (buffer, length) => arrived.Set();
                for (int i = 0; i < 5; i++)
                {
                    transport.Send(new byte[] { 1 });
                }

                using (UdpClient lateTss = new UdpClient(new IPEndPoint(IPAddress.Loopback, port)))
                {
                    lateTss.Client.ReceiveTimeout = TimeoutMs;
                    transport.Send(new byte[] { 2 });
                    IPEndPoint client = new IPEndPoint(IPAddress.Any, 0);
                    byte[] request;
                    do
                    {
                        request = lateTss.Receive(ref client);
                    }
                    while (request[0] != 2);
                    lateTss.Send(new byte[] { 3 }, 1, client);

                    Assert.That(arrived.Wait(TimeoutMs), Is.True, "the receive loop did not survive TSS being down");
                }
            }
        }

        [Test]
        public void Dispose_ReturnsWhileAHandlerIsStillRunning_AndNoLaterDatagramIsDelivered()
        {
            ManualResetEventSlim inHandler = new ManualResetEventSlim(false);
            ManualResetEventSlim release = new ManualResetEventSlim(false);
            ManualResetEventSlim firstDone = new ManualResetEventSlim(false);
            ManualResetEventSlim second = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) =>
            {
                if (buffer[0] == 2)
                {
                    second.Set();
                    return;
                }
                inHandler.Set();
                release.Wait(TimeoutMs);
                firstDone.Set();
            };
            IPEndPoint client = SendAndGetClientAddress(new byte[] { 1 });
            _fakeTss.Send(new byte[] { 1 }, 1, client);
            Assert.That(inHandler.Wait(TimeoutMs), Is.True, "no datagram arrived");
            _fakeTss.Send(new byte[] { 2 }, 1, client);

            // Dispose waits at most one second for the receive thread, then closes the socket.
            _transport.Dispose();
            release.Set();

            Assert.That(firstDone.Wait(TimeoutMs), Is.True);
            Assert.That(second.Wait(300), Is.False, "a datagram was delivered after Dispose");
        }

        [Test]
        public void Dispose_NoHandlerRunsAfterItReturns()
        {
            int count = 0;
            _transport.Received += (buffer, length) => Interlocked.Increment(ref count);
            IPEndPoint client = SendAndGetClientAddress(new byte[] { 1 });

            // With no handler running, Dispose returns only after the receive thread ended.
            _transport.Dispose();
            _fakeTss.Send(new byte[] { 2 }, 1, client);
            _fakeTss.Send(new byte[] { 2 }, 1, client);

            Assert.That(Volatile.Read(ref count), Is.EqualTo(0));
        }

        // ---- Reopen, for after a suspension ----

        /// <summary>
        /// Two datagrams wait in the socket while the receive thread is busy, as they would
        /// after a suspension. Reopen is called from inside the handler here, because that is
        /// the only way to stop the receive thread at a known point: datagrams 2 and 3 have
        /// then certainly not been read yet.
        /// </summary>
        [Test]
        public void Reopen_ThrowsAwayTheDatagramsWaitingInTheOldSocket()
        {
            List<byte> delivered = new List<byte>();
            ManualResetEventSlim sent = new ManualResetEventSlim(false);
            ManualResetEventSlim reopened = new ManualResetEventSlim(false);
            ManualResetEventSlim fresh = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) =>
            {
                lock (delivered)
                {
                    delivered.Add(buffer[0]);
                }
                if (buffer[0] == 1)
                {
                    sent.Wait(TimeoutMs);
                    _transport.Reopen();
                    reopened.Set();
                }
                if (buffer[0] == 4)
                {
                    fresh.Set();
                }
            };
            IPEndPoint before = SendAndGetClientAddress(new byte[] { 0 });
            _fakeTss.Send(new byte[] { 1 }, 1, before);
            _fakeTss.Send(new byte[] { 2 }, 1, before);
            _fakeTss.Send(new byte[] { 3 }, 1, before);
            sent.Set();
            Assert.That(reopened.Wait(TimeoutMs), Is.True, "Reopen did not run");

            IPEndPoint after = SendAndGetClientAddress(new byte[] { 0 });
            _fakeTss.Send(new byte[] { 4 }, 1, after);

            Assert.That(fresh.Wait(TimeoutMs), Is.True, "nothing arrived on the new socket");
            Assert.That(after.Port, Is.Not.EqualTo(before.Port), "the new socket has its own port");
            lock (delivered)
            {
                Assert.That(delivered, Is.EqualTo(new byte[] { 1, 4 }), "only what was sent after Reopen may follow datagram 1");
            }
            Assert.That(_transport.ReceiveErrors, Is.EqualTo(0));
        }

        /// <summary>
        /// Reopen from the test thread while the receive thread is delivering a burst. Which
        /// datagram the receive thread holds at that moment is chance, so the test repeats it.
        /// </summary>
        [Test]
        public void Reopen_FromAnotherThreadWhileDatagramsPourIn_DeliversNothingOldAfterItReturns()
        {
            int old = 0;
            AutoResetEvent fresh = new AutoResetEvent(false);
            _transport.Received += (buffer, length) =>
            {
                if (buffer[0] == 2)
                {
                    fresh.Set();
                }
                else
                {
                    Interlocked.Increment(ref old);
                }
            };
            IPEndPoint client = SendAndGetClientAddress(new byte[] { 0 });

            for (int round = 0; round < 10; round++)
            {
                for (int i = 0; i < 20; i++)
                {
                    _fakeTss.Send(new byte[] { 1 }, 1, client);
                }

                // Some of the burst arrives before Reopen returns, which is fine; none may after.
                _transport.Reopen();
                int oldWhenReopened = Volatile.Read(ref old);

                client = SendAndGetClientAddress(new byte[] { 0 });
                _fakeTss.Send(new byte[] { 2 }, 1, client);
                Assert.That(fresh.WaitOne(TimeoutMs), Is.True, "nothing arrived on the new socket");
                Assert.That(Volatile.Read(ref old), Is.EqualTo(oldWhenReopened), "an old datagram was delivered after Reopen returned");
            }

            Assert.That(_transport.ReceiveErrors, Is.EqualTo(0));
            Assert.That(_transport.SendErrors, Is.EqualTo(0));
        }

        [Test]
        public void Reopen_WhileTheReceiveThreadWaitsForADatagram_CountsNoError_AndCanBeRepeated()
        {
            ManualResetEventSlim arrived = new ManualResetEventSlim(false);
            _transport.Received += (buffer, length) => arrived.Set();
            IPEndPoint first = SendAndGetClientAddress(new byte[] { 0 });

            _transport.Reopen();
            Assert.That(PortBecomesFree(first.Port), Is.True, "the old socket was not closed");
            IPEndPoint second = SendAndGetClientAddress(new byte[] { 0 });
            _transport.Reopen();
            IPEndPoint third = SendAndGetClientAddress(new byte[] { 0 });
            _fakeTss.Send(new byte[] { 1 }, 1, third);

            Assert.That(arrived.Wait(TimeoutMs), Is.True, "nothing arrived on the newest socket");
            Assert.That(second.Port, Is.Not.EqualTo(first.Port));
            Assert.That(third.Port, Is.Not.EqualTo(second.Port));
            Assert.That(_transport.ReceiveErrors, Is.EqualTo(0));
            Assert.That(_transport.SendErrors, Is.EqualTo(0));
        }

        [Test]
        public void Reopen_AfterDispose_DoesNothing()
        {
            _transport.Dispose();

            Assert.That(() => _transport.Reopen(), Throws.Nothing);

            // No new socket was opened: a send still goes nowhere.
            _transport.Send(new byte[] { 1 });
            Assert.That(_fakeTss.Available, Is.EqualTo(0));
            Assert.That(_transport.SendErrors, Is.EqualTo(0));
        }

        [Test]
        public void Send_NeverThrowsOnASocketError_AndCountsIt()
        {
            // Larger than any UDP datagram can be, so the socket refuses it.
            byte[] tooLarge = new byte[70000];

            Assert.That(() => _transport.Send(tooLarge), Throws.Nothing);
            Assert.That(_transport.SendErrors, Is.EqualTo(1));

            SendAndGetClientAddress(new byte[] { 1 });
            Assert.That(_transport.SendErrors, Is.EqualTo(1), "a later send still works");
        }

        [Test]
        public void Send_RejectsNull()
        {
            Assert.That(() => _transport.Send(null), Throws.ArgumentNullException);
        }

        [Test]
        public void Dispose_CanBeRepeated_AndSendAfterwardsDoesNothing()
        {
            _transport.Dispose();
            _transport.Dispose();

            Assert.That(() => _transport.Send(new byte[] { 1 }), Throws.Nothing);
            Assert.That(_transport.SendErrors, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_RejectsABadAddressOrPort()
        {
            Assert.That(() => new UdpTssTransport(null, 14141), Throws.ArgumentNullException);
            Assert.That(() => new UdpTssTransport("tss.local", 14141), Throws.InstanceOf<FormatException>());
            Assert.That(() => new UdpTssTransport("127.0.0.1", 70000), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void DefaultPort_Is14141()
        {
            Assert.That(UdpTssTransport.DefaultPort, Is.EqualTo(14141));
        }
    }
}
