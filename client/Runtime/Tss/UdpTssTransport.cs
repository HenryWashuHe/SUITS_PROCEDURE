using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Suits.Core.Tss
{
    /// <summary>
    /// The UDP transport to one TSS. It uses a single socket for sending and receiving,
    /// because TSS sends Acks and telemetry to the address and port the last request came
    /// from. A background thread receives datagrams for as long as the object lives.
    /// The socket is not bound to one network interface, so it keeps working when the
    /// device's own address changes; TSS then sees a new, unassigned device.
    /// </summary>
    public sealed class UdpTssTransport : ITssTransport, IDisposable
    {
        /// <summary>The UDP port of the TSS stream protocol.</summary>
        public const int DefaultPort = 14141;

        private const int PollMicroseconds = 200000;
        private const int ErrorPauseMilliseconds = 100;

        private readonly UdpClient _client;
        private readonly IPEndPoint _tss;
        private readonly Thread _receiveThread;
        private volatile bool _disposed;
        private long _sendErrors;
        private long _receiveErrors;

        /// <summary>
        /// Opens the socket and starts the receive thread. Nothing is sent until <see cref="Send"/>.
        /// </summary>
        /// <param name="host">IP address of TSS, as TSS prints at start, for example "192.168.1.20". Not a host name.</param>
        /// <param name="port">UDP port of TSS, normally <see cref="DefaultPort"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
        /// <exception cref="FormatException"><paramref name="host"/> is not an IP address.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="port"/> is not a valid port.</exception>
        /// <exception cref="SocketException">The socket could not be opened.</exception>
        public UdpTssTransport(string host, int port)
        {
            _tss = new IPEndPoint(IPAddress.Parse(host), port);
            _client = new UdpClient(0, _tss.AddressFamily);
            _receiveThread = new Thread(ReceiveLoop);
            _receiveThread.IsBackground = true;
            _receiveThread.Name = "TSS UDP receive";
            _receiveThread.Start();
        }

        /// <summary>
        /// Raised for every datagram received from the TSS address and port, with the buffer
        /// and its length. Datagrams from anywhere else are dropped.
        /// It is raised ON THE BACKGROUND RECEIVE THREAD, never on the caller's thread, so a
        /// handler must be thread-safe and quick; <see cref="TssLink.OnDatagram"/> is.
        /// Subscribe before the first <see cref="Send"/>: datagrams that arrive while there
        /// is no handler are dropped. An exception thrown by a handler is caught and counted
        /// in <see cref="ReceiveErrors"/>.
        /// </summary>
        public event Action<byte[], int> Received;

        /// <summary>Number of datagrams that could not be sent because the socket reported an error.</summary>
        public long SendErrors
        {
            get { return Interlocked.Read(ref _sendErrors); }
        }

        /// <summary>
        /// Number of receive attempts that failed with a socket error, plus handler exceptions.
        /// A socket error here usually means nothing is listening at the TSS address.
        /// </summary>
        public long ReceiveErrors
        {
            get { return Interlocked.Read(ref _receiveErrors); }
        }

        /// <summary>
        /// Sends one datagram to TSS. May be called from any thread. Never throws on a network
        /// error: the datagram is dropped and <see cref="SendErrors"/> goes up. After
        /// <see cref="Dispose"/> the call does nothing.
        /// </summary>
        /// <param name="datagram">The whole datagram.</param>
        /// <exception cref="ArgumentNullException"><paramref name="datagram"/> is null.</exception>
        public void Send(byte[] datagram)
        {
            if (datagram == null)
            {
                throw new ArgumentNullException(nameof(datagram));
            }
            if (_disposed)
            {
                return;
            }
            try
            {
                _client.Send(datagram, datagram.Length, _tss);
            }
            catch (SocketException)
            {
                Interlocked.Increment(ref _sendErrors);
            }
            catch (ObjectDisposedException)
            {
                // Dispose ran on another thread between the check above and the send.
            }
        }

        /// <summary>
        /// Stops the receive thread and closes the socket. Waits up to one second for the
        /// thread to finish. Safe to call more than once.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (Thread.CurrentThread != _receiveThread)
            {
                _receiveThread.Join(1000);
            }
            _client.Close();
        }

        private void ReceiveLoop()
        {
            IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            while (!_disposed)
            {
                try
                {
                    // Poll with a timeout instead of blocking in Receive, so that the loop
                    // sees _disposed without relying on Close interrupting a blocked call.
                    if (!_client.Client.Poll(PollMicroseconds, SelectMode.SelectRead))
                    {
                        continue;
                    }
                    byte[] datagram = _client.Receive(ref sender);
                    Action<byte[], int> handler = Received;
                    if (handler != null && sender.Equals(_tss))
                    {
                        handler(datagram, datagram.Length);
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (Exception)
                {
                    // A socket error (for example "port unreachable" while TSS is down) or a
                    // faulty handler must not end the loop: TSS may come back.
                    Interlocked.Increment(ref _receiveErrors);
                    Thread.Sleep(ErrorPauseMilliseconds);
                }
            }
        }
    }
}
