using System;
using System.Collections.Generic;

namespace Suits.Core.Tss
{
    /// <summary>
    /// The client's side of the TSS stream protocol, independent of the socket.
    /// It keeps DCU and UIA subscribed, optionally one payload (POI) device, checks every
    /// incoming datagram, and reports telemetry and link state through events.
    /// <para>
    /// Threading: <see cref="OnDatagram"/> is the only member that may be called from another
    /// thread; it only queues the datagram. Everything else, including <see cref="Tick"/>,
    /// belongs to one thread (the main thread). All events are raised from inside
    /// <see cref="Tick"/> or <see cref="Reset"/>, on that thread.
    /// </para>
    /// <para>
    /// Time: the link has no clock. Every time comes from the argument of <see cref="Tick"/>.
    /// Use a clock that only counts up and keeps counting while the app is paused or
    /// suspended (a Stopwatch started at app start), not wall-clock time. A datagram is
    /// processed by the first Tick after it arrived, so the link only knows that it arrived
    /// between the previous Tick and that one. It counts the datagram as received at the
    /// previous Tick, the oldest it can be: after a long gap between Ticks (scene load, app
    /// suspended) the backlog is old data, not fresh data. Call Tick every frame, and call
    /// <see cref="Reset"/> when the app resumes after a suspension.
    /// </para>
    /// </summary>
    public sealed class TssLink : IDisposable
    {
        /// <summary>
        /// The smallest allowed <see cref="ResubscribeInterval"/>: 1 s. TSS handles a limited
        /// number of datagrams per pass of about 1.2 s and rewrites a file for every
        /// Subscribe, so a faster repeat would slow it down for every team.
        /// </summary>
        public static readonly TimeSpan MinResubscribeInterval = TimeSpan.FromSeconds(1);

        private const int MaxQueuedDatagrams = 256;
        private const int UnsubscribeRetries = 2;
        private const int AnswerTimeoutIntervals = 3;

        private readonly ITssTransport _transport;
        private readonly Func<uint> _unixTime;
        private readonly object _queueLock = new object();
        private readonly Queue<byte[]> _queue = new Queue<byte[]>();
        private long _queueOverflows;

        private TimeSpan _resubscribeInterval = TimeSpan.FromSeconds(3);
        private TimeSpan _staleAfter = TimeSpan.FromSeconds(4);
        private bool _disposed;
        private bool _ticked;

        // Times on the Tick clock. Null means "none on this clock": never happened, or the
        // clock restarted since.
        private TimeSpan? _lastSubscribeAt;
        private TimeSpan? _lastPacketAt;
        private TimeSpan? _lastSwitchTelemetryAt;

        // What the link knows about TSS. State is always derived from these facts and the
        // times above, never from the order in which packets arrived.
        private AckResult? _lastAck;
        private bool _telemetrySeen;

        private int _unsubscribeRetriesLeft;
        private bool _poiTelemetrySinceUnsubscribe;

        /// <summary>
        /// Creates a link and starts listening to the transport. Nothing is sent until the
        /// first <see cref="Tick"/>.
        /// </summary>
        /// <param name="transport">Where datagrams go to and come from. Not disposed by the link.</param>
        /// <param name="unixTime">Returns the current UNIX time in seconds, for packet headers.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TssLink(ITssTransport transport, Func<uint> unixTime)
        {
            if (transport == null)
            {
                throw new ArgumentNullException(nameof(transport));
            }
            if (unixTime == null)
            {
                throw new ArgumentNullException(nameof(unixTime));
            }
            _transport = transport;
            _unixTime = unixTime;
            State = LinkState.Unregistered;
            _transport.Received += OnDatagram;
        }

        /// <summary>Raised when <see cref="State"/> changes, with the new state.</summary>
        public event Action<LinkState> StateChanged;

        /// <summary>Raised when <see cref="IsAnswering"/> changes, with the new value.</summary>
        public event Action<bool> AnsweringChanged;

        /// <summary>Raised for every valid UIA telemetry packet, about every 1.2 s while streaming.</summary>
        public event Action<UiaRaw> UiaReceived;

        /// <summary>Raised for every valid DCU telemetry packet, about every 1.2 s while streaming.</summary>
        public event Action<DcuRaw> DcuReceived;

        /// <summary>
        /// Raised for every valid SSU telemetry packet. TSS sends them while the SSU is the
        /// POI device of the group, whichever device of the group subscribed to it, so they
        /// can arrive while <see cref="PoiDevice"/> is null.
        /// </summary>
        public event Action<SsuTelemetry> SsuReceived;

        /// <summary>
        /// Raised for every valid SPM telemetry packet. TSS sends them while the SPM is the
        /// POI device of the group, whichever device of the group subscribed to it, so they
        /// can arrive while <see cref="PoiDevice"/> is null.
        /// </summary>
        public event Action<SpmTelemetry> SpmReceived;

        /// <summary>
        /// How often Subscribe is sent again for DCU, UIA and the POI device. Default 3 s.
        /// Repeating is harmless, and it is the only way to recover after TSS restarts or
        /// staff clear the subscriptions, because TSS then forgets them silently.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is less than <see cref="MinResubscribeInterval"/>.</exception>
        public TimeSpan ResubscribeInterval
        {
            get
            {
                return _resubscribeInterval;
            }
            set
            {
                if (value < MinResubscribeInterval)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "The interval must be at least 1 second.");
                }
                _resubscribeInterval = value;
            }
        }

        /// <summary>
        /// How long after the last UIA or DCU telemetry packet the link still counts as
        /// <see cref="LinkState.Streaming"/>. Default 4 s; TSS sends about every 1.2 s.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
        public TimeSpan StaleAfter
        {
            get
            {
                return _staleAfter;
            }
            set
            {
                if (value <= TimeSpan.Zero)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "The limit must be greater than zero.");
                }
                _staleAfter = value;
            }
        }

        /// <summary>
        /// The current link state. Where two states apply, Streaming wins over Unassigned,
        /// and Unassigned over Subscribed.
        /// </summary>
        public LinkState State { get; private set; }

        /// <summary>
        /// True while TSS replies: a valid Ack or telemetry packet arrived within three times
        /// <see cref="ResubscribeInterval"/> (9 s by default). TSS acks every Subscribe, so
        /// false means that TSS cannot be reached, whatever <see cref="State"/> says.
        /// False until the first valid packet. Updated by <see cref="Tick"/>.
        /// </summary>
        public bool IsAnswering { get; private set; }

        /// <summary>The payload device this link keeps subscribed, or null for none.</summary>
        public TssDevice? PoiDevice { get; private set; }

        /// <summary>The time given to the most recent <see cref="Tick"/>.</summary>
        public TimeSpan Now { get; private set; }

        /// <summary>
        /// The time between the previous <see cref="Tick"/> and the most recent one. A packet
        /// reported during this Tick arrived at most this long before <see cref="Now"/>, and
        /// the link counts it as that old. About one frame in normal running. Zero in the
        /// first Tick and in a Tick whose time is earlier than the one before.
        /// </summary>
        public TimeSpan ReceiveWindow { get; private set; }

        /// <summary>Number of datagrams accepted: a valid Ack, or valid telemetry of a known device with the right size.</summary>
        public long PacketsReceived { get; private set; }

        /// <summary>
        /// Number of datagrams dropped: a failed length or checksum check, an unknown device
        /// or message code, a wrong data size, or a queue overflow because Tick was not called.
        /// </summary>
        public long PacketsRejected { get; private set; }

        /// <summary>
        /// Queues one received datagram for the next <see cref="Tick"/>. May be called from
        /// any thread and never throws. The bytes are copied, so the buffer may be reused.
        /// If 256 datagrams are already waiting, the oldest is dropped and counted as rejected.
        /// </summary>
        /// <param name="buffer">Buffer holding the datagram from index 0.</param>
        /// <param name="length">Number of valid bytes in the buffer.</param>
        public void OnDatagram(byte[] buffer, int length)
        {
            bool usable = buffer != null && length >= 0 && length <= buffer.Length;
            byte[] datagram = new byte[usable ? length : 0];
            if (usable)
            {
                Array.Copy(buffer, datagram, length);
            }
            lock (_queueLock)
            {
                if (_queue.Count == MaxQueuedDatagrams)
                {
                    _queue.Dequeue();
                    _queueOverflows++;
                }
                _queue.Enqueue(datagram);
            }
        }

        /// <summary>
        /// Advances the link: processes queued datagrams in arrival order and raises their
        /// events, works out <see cref="State"/> and <see cref="IsAnswering"/>, and sends the
        /// Subscribe requests when they are due (always on the first call).
        /// If an event handler throws, the exception leaves Tick; datagrams not yet processed
        /// stay queued for the next call.
        /// If <paramref name="now"/> is earlier than in the previous call, the link takes it
        /// as a restarted clock: it forgets when it last heard from TSS, so the link is not
        /// Streaming and not answering until new packets arrive, and it subscribes again at once.
        /// After <see cref="Dispose"/> the call does nothing.
        /// </summary>
        /// <param name="now">
        /// Current time on a clock that only counts up, also while the app is paused or
        /// suspended: for example a Stopwatch started at app start.
        /// </param>
        public void Tick(TimeSpan now)
        {
            if (_disposed)
            {
                return;
            }

            bool clockRestarted = _ticked && now < Now;
            if (clockRestarted)
            {
                _lastSubscribeAt = null;
                _lastPacketAt = null;
                _lastSwitchTelemetryAt = null;
            }
            ReceiveWindow = _ticked && !clockRestarted ? now - Now : TimeSpan.Zero;
            Now = now;
            _ticked = true;

            byte[] datagram;
            while (TryDequeue(out datagram))
            {
                Process(datagram);
            }
            UpdateState();

            if (!_lastSubscribeAt.HasValue || now - _lastSubscribeAt.Value >= ResubscribeInterval)
            {
                _lastSubscribeAt = now;
                SendSubscriptions();
            }
        }

        /// <summary>
        /// Chooses the payload device to follow and tells TSS at once: Subscribe for a device,
        /// Unsubscribe for null. A device is then re-subscribed with DCU and UIA.
        /// Unsubscribe is sent again with the next re-subscribe, at most two more times, only
        /// if payload telemetry still arrived after the previous Unsubscribe (the datagram
        /// may have been lost). It then stops, because TSS keeps one POI slot per group and
        /// another device of the group may want the stream: payload events can continue while
        /// <see cref="PoiDevice"/> is null. For the same reason this call changes what every
        /// other device in the group receives. Call it on arrival at a station and with null
        /// on leaving. After <see cref="Dispose"/> the call does nothing.
        /// </summary>
        /// <param name="device">Spm, Ssu, Cts or Xrf; or null to unsubscribe.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="device"/> is not a payload device.</exception>
        public void SetPoiDevice(TssDevice? device)
        {
            if (device.HasValue && !IsPoiDevice(device.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(device), "Only SPM, SSU, CTS and XRF are payload devices.");
            }
            if (_disposed)
            {
                return;
            }
            PoiDevice = device;
            if (device.HasValue)
            {
                _unsubscribeRetriesLeft = 0;
                _transport.Send(TssRequests.BuildSubscribe(device.Value, _unixTime()));
            }
            else
            {
                _unsubscribeRetriesLeft = UnsubscribeRetries;
                _poiTelemetrySinceUnsubscribe = false;
                _transport.Send(TssRequests.BuildUnsubscribe(_unixTime()));
            }
        }

        /// <summary>
        /// Starts the link over, for when the app resumes after a suspension. Every queued
        /// datagram is dropped without being counted, and the link forgets what TSS last
        /// said: <see cref="State"/> returns to <see cref="LinkState.Unregistered"/> and
        /// <see cref="IsAnswering"/> to false, with <see cref="StateChanged"/> and
        /// <see cref="AnsweringChanged"/> raised if they change. Nothing is sent here; the
        /// next <see cref="Tick"/> subscribes again to DCU, UIA and the payload device, if
        /// one is set. <see cref="PoiDevice"/>, the counters and the settings are kept.
        /// Call <see cref="UdpTssTransport.Reopen"/> first, so that no old datagram can
        /// arrive after this call. After <see cref="Dispose"/> the call does nothing.
        /// </summary>
        public void Reset()
        {
            if (_disposed)
            {
                return;
            }
            lock (_queueLock)
            {
                _queue.Clear();
            }
            _lastSubscribeAt = null;
            _lastPacketAt = null;
            _lastSwitchTelemetryAt = null;
            _lastAck = null;
            _telemetrySeen = false;
            UpdateState();
        }

        /// <summary>
        /// Stops the link: it no longer listens to the transport, and <see cref="Tick"/>,
        /// <see cref="SetPoiDevice"/> and <see cref="Reset"/> do nothing from now on, so
        /// nothing more is sent. The transport itself is left open.
        /// </summary>
        public void Dispose()
        {
            _disposed = true;
            _transport.Received -= OnDatagram;
        }

        private static bool IsPoiDevice(TssDevice device)
        {
            return device == TssDevice.Spm || device == TssDevice.Ssu || device == TssDevice.Cts || device == TssDevice.Xrf;
        }

        private void SendSubscriptions()
        {
            uint unixTime = _unixTime();
            _transport.Send(TssRequests.BuildSubscribe(TssDevice.Dcu, unixTime));
            _transport.Send(TssRequests.BuildSubscribe(TssDevice.Uia, unixTime));
            if (PoiDevice.HasValue)
            {
                _transport.Send(TssRequests.BuildSubscribe(PoiDevice.Value, unixTime));
            }
            else if (_unsubscribeRetriesLeft > 0 && _poiTelemetrySinceUnsubscribe)
            {
                _unsubscribeRetriesLeft--;
                _poiTelemetrySinceUnsubscribe = false;
                _transport.Send(TssRequests.BuildUnsubscribe(unixTime));
            }
        }

        private bool TryDequeue(out byte[] datagram)
        {
            lock (_queueLock)
            {
                PacketsRejected += _queueOverflows;
                _queueOverflows = 0;
                if (_queue.Count == 0)
                {
                    datagram = null;
                    return false;
                }
                datagram = _queue.Dequeue();
                return true;
            }
        }

        private void Process(byte[] datagram)
        {
            TssPacket packet;
            PacketError error;
            if (!PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error))
            {
                PacketsRejected++;
                return;
            }

            // Acks carry no sequence number and arrive mixed in with telemetry, so each
            // packet is handled by what it says it is, never by what was sent last.
            bool accepted = false;
            if (packet.MessageCode == (ushort)TssMessage.Ack)
            {
                accepted = HandleAck(packet);
            }
            else if (packet.MessageCode == (ushort)TssMessage.Telemetry)
            {
                accepted = HandleTelemetry(packet);
            }
            if (!accepted)
            {
                PacketsRejected++;
            }
        }

        private bool HandleAck(TssPacket packet)
        {
            if (packet.DeviceId != (ushort)TssDevice.Team || packet.Data.Length != 1)
            {
                return false;
            }
            switch (packet.Data[0])
            {
                case (byte)AckResult.Ok:
                    _lastAck = AckResult.Ok;
                    break;
                case (byte)AckResult.NotAssigned:
                    _lastAck = AckResult.NotAssigned;
                    break;
                case (byte)AckResult.BadSubscribe:
                    // TSS rejected one request but the device is assigned. No request this
                    // class builds can cause it, so it only shows that TSS is answering.
                    break;
                default:
                    return false;
            }
            AcceptPacket();
            UpdateState();
            return true;
        }

        private bool HandleTelemetry(TssPacket packet)
        {
            if (IsPoiDevice((TssDevice)packet.DeviceId))
            {
                // Counted before the size check: payload telemetry of any shape shows that
                // the group's POI stream is still on.
                _poiTelemetrySinceUnsubscribe = true;
            }
            switch (packet.DeviceId)
            {
                case (ushort)TssDevice.Uia:
                    UiaRaw uia;
                    if (!UiaRaw.TryParse(packet.Data, out uia))
                    {
                        return false;
                    }
                    AcceptTelemetry(true);
                    Raise(UiaReceived, uia);
                    return true;
                case (ushort)TssDevice.Dcu:
                    DcuRaw dcu;
                    if (!DcuRaw.TryParse(packet.Data, out dcu))
                    {
                        return false;
                    }
                    AcceptTelemetry(true);
                    Raise(DcuReceived, dcu);
                    return true;
                case (ushort)TssDevice.Ssu:
                    SsuTelemetry ssu;
                    if (!SsuTelemetry.TryParse(packet.Data, out ssu))
                    {
                        return false;
                    }
                    AcceptTelemetry(false);
                    Raise(SsuReceived, ssu);
                    return true;
                case (ushort)TssDevice.Spm:
                    SpmTelemetry spm;
                    if (!SpmTelemetry.TryParse(packet.Data, out spm))
                    {
                        return false;
                    }
                    AcceptTelemetry(false);
                    Raise(SpmReceived, spm);
                    return true;
                default:
                    return false;
            }
        }

        private void AcceptPacket()
        {
            PacketsReceived++;
            _lastPacketAt = Now - ReceiveWindow;
        }

        private void AcceptTelemetry(bool switches)
        {
            AcceptPacket();
            _telemetrySeen = true;
            if (switches)
            {
                // Only UIA and DCU telemetry keep the link Streaming: a link that receives
                // payload telemetry alone has no switch data.
                _lastSwitchTelemetryAt = _lastPacketAt;
            }
            UpdateState();
        }

        private void UpdateState()
        {
            LinkState state;
            if (_lastSwitchTelemetryAt.HasValue && Now - _lastSwitchTelemetryAt.Value <= StaleAfter)
            {
                state = LinkState.Streaming;
            }
            else if (_lastAck == AckResult.NotAssigned)
            {
                state = LinkState.Unassigned;
            }
            else if (_lastAck == AckResult.Ok || _telemetrySeen)
            {
                state = LinkState.Subscribed;
            }
            else
            {
                state = LinkState.Unregistered;
            }
            if (state != State)
            {
                State = state;
                Raise(StateChanged, state);
            }

            // Silence of up to three intervals still counts as answering. Divided rather than
            // multiplied, so that a very long interval cannot overflow.
            bool answering = _lastPacketAt.HasValue
                && (Now - _lastPacketAt.Value).Ticks / AnswerTimeoutIntervals <= ResubscribeInterval.Ticks;
            if (answering != IsAnswering)
            {
                IsAnswering = answering;
                Raise(AnsweringChanged, answering);
            }
        }

        private static void Raise<T>(Action<T> handler, T value)
        {
            if (handler != null)
            {
                handler(value);
            }
        }
    }
}
