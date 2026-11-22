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
    /// <see cref="Tick"/>, on that thread.
    /// </para>
    /// <para>
    /// Time: the link has no clock. Every time comes from the argument of <see cref="Tick"/>,
    /// which must never go backwards, and a datagram counts as received at the Tick that
    /// processes it. Call Tick every frame.
    /// </para>
    /// </summary>
    public sealed class TssLink : IDisposable
    {
        private const int MaxQueuedDatagrams = 256;

        private readonly ITssTransport _transport;
        private readonly Func<uint> _unixTime;
        private readonly object _queueLock = new object();
        private readonly Queue<byte[]> _queue = new Queue<byte[]>();
        private long _queueOverflows;

        private bool _subscribedOnce;
        private TimeSpan _lastSubscribeAt;
        private TimeSpan _lastTelemetryAt;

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
            ResubscribeInterval = TimeSpan.FromSeconds(3);
            StaleAfter = TimeSpan.FromSeconds(4);
            State = LinkState.Unregistered;
            _transport.Received += OnDatagram;
        }

        /// <summary>Raised when <see cref="State"/> changes, with the new state.</summary>
        public event Action<LinkState> StateChanged;

        /// <summary>Raised for every valid UIA telemetry packet, about every 1.2 s while streaming.</summary>
        public event Action<UiaRaw> UiaReceived;

        /// <summary>Raised for every valid DCU telemetry packet, about every 1.2 s while streaming.</summary>
        public event Action<DcuRaw> DcuReceived;

        /// <summary>Raised for every valid SSU telemetry packet while the SSU is the subscribed POI device.</summary>
        public event Action<SsuTelemetry> SsuReceived;

        /// <summary>Raised for every valid SPM telemetry packet while the SPM is the subscribed POI device.</summary>
        public event Action<SpmTelemetry> SpmReceived;

        /// <summary>
        /// How often Subscribe is sent again for DCU, UIA and the POI device. Default 3 s.
        /// Repeating is harmless, and it is the only way to recover after TSS restarts or
        /// staff clear the subscriptions, because TSS then forgets them silently.
        /// </summary>
        public TimeSpan ResubscribeInterval { get; set; }

        /// <summary>
        /// How long after the last telemetry packet the link still counts as
        /// <see cref="LinkState.Streaming"/>. Default 4 s; TSS sends about every 1.2 s.
        /// </summary>
        public TimeSpan StaleAfter { get; set; }

        /// <summary>The current link state.</summary>
        public LinkState State { get; private set; }

        /// <summary>The payload device this link keeps subscribed, or null for none.</summary>
        public TssDevice? PoiDevice { get; private set; }

        /// <summary>
        /// The time given to the most recent <see cref="Tick"/>. Inside an event handler it
        /// is the receive time of the packet being reported.
        /// </summary>
        public TimeSpan Now { get; private set; }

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
        /// events, drops from Streaming to Subscribed when telemetry has stopped, and sends
        /// the Subscribe requests when they are due (always on the first call).
        /// If an event handler throws, the exception leaves Tick; datagrams not yet processed
        /// stay queued for the next call.
        /// </summary>
        /// <param name="now">Current time on any steady clock, for example time since app start.</param>
        public void Tick(TimeSpan now)
        {
            Now = now;

            byte[] datagram;
            while (TryDequeue(out datagram))
            {
                Process(datagram);
            }

            if (State == LinkState.Streaming && now - _lastTelemetryAt > StaleAfter)
            {
                SetState(LinkState.Subscribed);
            }

            if (!_subscribedOnce || now - _lastSubscribeAt >= ResubscribeInterval)
            {
                _subscribedOnce = true;
                _lastSubscribeAt = now;
                SendSubscriptions();
            }
        }

        /// <summary>
        /// Chooses the payload device to follow and tells TSS at once: Subscribe for a device,
        /// Unsubscribe for null. A device is then re-subscribed with DCU and UIA; Unsubscribe
        /// is sent once only. Call it on arrival at a station and with null on leaving.
        /// TSS keeps one POI slot per group, so this also changes what every other device in
        /// the group receives.
        /// </summary>
        /// <param name="device">Spm, Ssu, Cts or Xrf; or null to unsubscribe.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="device"/> is not a payload device.</exception>
        public void SetPoiDevice(TssDevice? device)
        {
            if (device.HasValue && !IsPoiDevice(device.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(device), "Only SPM, SSU, CTS and XRF are payload devices.");
            }
            PoiDevice = device;
            if (device.HasValue)
            {
                _transport.Send(TssRequests.BuildSubscribe(device.Value, _unixTime()));
            }
            else
            {
                _transport.Send(TssRequests.BuildUnsubscribe(_unixTime()));
            }
        }

        /// <summary>
        /// Stops listening to the transport. The transport itself is left open.
        /// </summary>
        public void Dispose()
        {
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
                    PacketsReceived++;
                    if (State != LinkState.Streaming)
                    {
                        SetState(LinkState.Subscribed);
                    }
                    return true;
                case (byte)AckResult.NotAssigned:
                    PacketsReceived++;
                    SetState(LinkState.Unassigned);
                    return true;
                case (byte)AckResult.BadSubscribe:
                    // TSS rejected one request but the device is assigned. No request this
                    // class builds can cause it, so it says nothing new about the link.
                    PacketsReceived++;
                    return true;
                default:
                    return false;
            }
        }

        private bool HandleTelemetry(TssPacket packet)
        {
            switch (packet.DeviceId)
            {
                case (ushort)TssDevice.Uia:
                    UiaRaw uia;
                    if (!UiaRaw.TryParse(packet.Data, out uia))
                    {
                        return false;
                    }
                    AcceptTelemetry();
                    Raise(UiaReceived, uia);
                    return true;
                case (ushort)TssDevice.Dcu:
                    DcuRaw dcu;
                    if (!DcuRaw.TryParse(packet.Data, out dcu))
                    {
                        return false;
                    }
                    AcceptTelemetry();
                    Raise(DcuReceived, dcu);
                    return true;
                case (ushort)TssDevice.Ssu:
                    SsuTelemetry ssu;
                    if (!SsuTelemetry.TryParse(packet.Data, out ssu))
                    {
                        return false;
                    }
                    AcceptTelemetry();
                    Raise(SsuReceived, ssu);
                    return true;
                case (ushort)TssDevice.Spm:
                    SpmTelemetry spm;
                    if (!SpmTelemetry.TryParse(packet.Data, out spm))
                    {
                        return false;
                    }
                    AcceptTelemetry();
                    Raise(SpmReceived, spm);
                    return true;
                default:
                    return false;
            }
        }

        private void AcceptTelemetry()
        {
            PacketsReceived++;
            _lastTelemetryAt = Now;
            SetState(LinkState.Streaming);
        }

        private void SetState(LinkState state)
        {
            if (State == state)
            {
                return;
            }
            State = state;
            Action<LinkState> handler = StateChanged;
            if (handler != null)
            {
                handler(state);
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
