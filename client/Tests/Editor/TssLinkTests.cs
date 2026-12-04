using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class TssLinkTests
    {
        private const string SubscribeDcu = "691b90a7000d000f0001000147";
        private const string SubscribeUia = "691b90a7000d000f0001000244";
        private const string SubscribeSsu = "691b90a7000d000f0001000442";
        private const string Unsubscribe = "691b90a7000b000f000243";
        private const string AckOk = "691b90a7000c000f00040042";
        private const string AckNotAssigned = "691b90a7000c000f00040143";
        private const string AckBadSubscribe = "691b90a7000c000f00040240";
        private const string UiaAllOff = "691b90a700110002000300000000000055";

        private FakeTransport _transport;
        private TssLink _link;
        private List<LinkState> _states;
        private List<string> _events;
        private List<bool> _answering;

        [SetUp]
        public void SetUp()
        {
            _transport = new FakeTransport();
            _link = new TssLink(_transport, () => 0x691B90A7);
            _states = new List<LinkState>();
            _events = new List<string>();
            _answering = new List<bool>();
            _link.StateChanged += state => _states.Add(state);
            _link.AnsweringChanged += answering => _answering.Add(answering);
            _link.UiaReceived += uia => _events.Add("uia");
            _link.DcuReceived += dcu => _events.Add("dcu");
            _link.SsuReceived += ssu => _events.Add("ssu");
            _link.SpmReceived += spm => _events.Add("spm");
        }

        private static TimeSpan Seconds(double seconds)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        private static byte[] Telemetry(TssDevice device, byte[] data)
        {
            return PacketCodec.Encode(new TssPacket(1, (ushort)device, (ushort)TssMessage.Telemetry, data));
        }

        // Delivers a datagram between two Ticks at the same time, so that the link counts
        // it as received exactly then (a receive window of zero).
        private void DeliverAt(double seconds, string hex)
        {
            _link.Tick(Seconds(seconds));
            _transport.DeliverHex(hex);
            _link.Tick(Seconds(seconds));
        }

        // ---- subscribing ----

        [Test]
        public void Constructor_SendsNothing()
        {
            Assert.That(_transport.SentHex, Is.Empty);
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_link.PoiDevice, Is.Null);
        }

        [Test]
        public void Defaults_AreThreeAndFourSeconds()
        {
            Assert.That(_link.ResubscribeInterval, Is.EqualTo(Seconds(3)));
            Assert.That(_link.StaleAfter, Is.EqualTo(Seconds(4)));
            Assert.That(TssLink.MinResubscribeInterval, Is.EqualTo(Seconds(1)));
        }

        [Test]
        public void FirstTick_SubscribesToDcuAndUia()
        {
            _link.Tick(Seconds(100));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void Tick_ResubscribesOnlyWhenTheIntervalHasPassed()
        {
            _link.Tick(Seconds(100));
            _link.Tick(Seconds(101));
            _link.Tick(Seconds(102.9));
            Assert.That(_transport.SentHex.Count, Is.EqualTo(2));

            _link.Tick(Seconds(103));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeDcu, SubscribeUia }));

            _link.Tick(Seconds(105.9));
            Assert.That(_transport.SentHex.Count, Is.EqualTo(4));

            _link.Tick(Seconds(106));
            Assert.That(_transport.SentHex.Count, Is.EqualTo(6));
        }

        [Test]
        public void Tick_KeepsResubscribingWhileStreaming()
        {
            _link.Tick(Seconds(0));
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));

            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex.Count, Is.EqualTo(4));
        }

        [Test]
        public void ResubscribeInterval_CanBeChanged()
        {
            _link.ResubscribeInterval = Seconds(1);
            _link.Tick(Seconds(0));

            _link.Tick(Seconds(1));

            Assert.That(_transport.SentHex.Count, Is.EqualTo(4));
        }

        [TestCase(0.0)]
        [TestCase(-3.0)]
        [TestCase(0.999)]
        public void ResubscribeInterval_RejectsLessThanOneSecond(double seconds)
        {
            Assert.That(() => _link.ResubscribeInterval = Seconds(seconds), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_link.ResubscribeInterval, Is.EqualTo(Seconds(3)));
        }

        [Test]
        public void Subscribe_UsesTheUnixTimeFunction()
        {
            uint unixTime = 1;
            TssLink link = new TssLink(_transport, () => unixTime);

            link.Tick(Seconds(0));
            unixTime = 2;
            link.Tick(Seconds(3));

            Assert.That(_transport.SentHex[0].Substring(0, 8), Is.EqualTo("00000001"));
            Assert.That(_transport.SentHex[2].Substring(0, 8), Is.EqualTo("00000002"));
        }

        // ---- payload (POI) device ----

        [Test]
        public void SetPoiDevice_SubscribesAtOnce()
        {
            _link.SetPoiDevice(TssDevice.Ssu);

            Assert.That(_link.PoiDevice, Is.EqualTo(TssDevice.Ssu));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeSsu }));
        }

        [Test]
        public void SetPoiDevice_IsResubscribedWithTheOthers()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _transport.SentHex.Clear();

            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeSsu }));
        }

        [Test]
        public void SetPoiDevice_BeforeFirstTick_IsIncludedInTheFirstSubscribe()
        {
            _link.SetPoiDevice(TssDevice.Ssu);
            _transport.SentHex.Clear();

            _link.Tick(Seconds(0));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeSsu }));
        }

        [Test]
        public void SetPoiDevice_Null_UnsubscribesOnce_WhenNoPayloadTelemetryFollows()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _transport.SentHex.Clear();

            _link.SetPoiDevice(null);

            Assert.That(_link.PoiDevice, Is.Null);
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { Unsubscribe }));

            _transport.SentHex.Clear();
            _link.Tick(Seconds(3));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void SetPoiDevice_Null_RepeatsUnsubscribeWhilePayloadTelemetryStillArrives_AtMostTwice()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.SetPoiDevice(null);
            _transport.SentHex.Clear();

            // The Unsubscribe was lost: SSU telemetry keeps coming.
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(3));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, Unsubscribe }));

            _transport.SentHex.Clear();
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(6));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, Unsubscribe }));

            // Three Unsubscribes in all. Another device of the group wants the stream.
            _transport.SentHex.Clear();
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(9));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
            Assert.That(_link.PoiDevice, Is.Null);
            Assert.That(_events, Is.EqualTo(new[] { "ssu", "ssu", "ssu" }), "payload events continue while PoiDevice is null");
        }

        [Test]
        public void SetPoiDevice_Null_StopsRepeatingOncePayloadTelemetryStops()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Spm);
            _link.SetPoiDevice(null);
            _transport.Deliver(Telemetry(TssDevice.Spm, new byte[31]));
            _link.Tick(Seconds(3));
            _transport.SentHex.Clear();

            _link.Tick(Seconds(6));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void SetPoiDevice_Null_PayloadTelemetryWithoutALayoutAlsoCountsAsStillStreaming()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Cts);
            _link.SetPoiDevice(null);
            _transport.SentHex.Clear();

            _transport.Deliver(Telemetry(TssDevice.Cts, new byte[6]));
            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, Unsubscribe }));
            Assert.That(_link.PacketsRejected, Is.EqualTo(1));
        }

        [Test]
        public void SetPoiDevice_Null_SwitchTelemetryDoesNotRepeatTheUnsubscribe()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.SetPoiDevice(null);
            _transport.SentHex.Clear();

            _transport.DeliverHex(UiaAllOff);
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[6]));
            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void SetPoiDevice_ADeviceAfterNull_CancelsTheUnsubscribeRepeats()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.SetPoiDevice(null);
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.SetPoiDevice(TssDevice.Ssu);
            _transport.SentHex.Clear();

            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeSsu }));
        }

        [Test]
        public void PayloadTelemetry_WithoutSetPoiDeviceNull_NeverSendsUnsubscribe()
        {
            // The laptop subscribed the group's POI; the headset must not cancel it.
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(0));
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(3));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void SetPoiDevice_ReplacesThePreviousDevice()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.SetPoiDevice(TssDevice.Spm);
            _transport.SentHex.Clear();

            _link.Tick(Seconds(3));

            Assert.That(_link.PoiDevice, Is.EqualTo(TssDevice.Spm));
            Assert.That(_transport.SentHex.Count, Is.EqualTo(3));
            Assert.That(_transport.SentHex[2], Is.EqualTo(Hex.ToText(TssRequests.BuildSubscribe(TssDevice.Spm, 0x691B90A7))));
        }

        [TestCase(TssDevice.Spm)]
        [TestCase(TssDevice.Ssu)]
        [TestCase(TssDevice.Cts)]
        [TestCase(TssDevice.Xrf)]
        public void SetPoiDevice_AcceptsEveryPayloadDevice(TssDevice device)
        {
            _link.SetPoiDevice(device);

            Assert.That(_link.PoiDevice, Is.EqualTo(device));
        }

        [TestCase(TssDevice.Dcu)]
        [TestCase(TssDevice.Uia)]
        [TestCase(TssDevice.Team)]
        [TestCase((TssDevice)7)]
        public void SetPoiDevice_RejectsNonPayloadDevices(TssDevice device)
        {
            Assert.That(() => _link.SetPoiDevice(device), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_link.PoiDevice, Is.Null);
            Assert.That(_transport.SentHex, Is.Empty);
        }

        // ---- link state ----

        [Test]
        public void State_FollowsTheWholeSequence()
        {
            _link.Tick(Seconds(0));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));

            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));

            _transport.DeliverHex(AckOk);
            _link.Tick(Seconds(2));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));

            DeliverAt(3, UiaAllOff);
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));

            _link.Tick(Seconds(7));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming), "exactly StaleAfter old is still streaming");

            _link.Tick(Seconds(7.1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));

            Assert.That(_states, Is.EqualTo(new[]
            {
                LinkState.Unassigned, LinkState.Subscribed, LinkState.Streaming, LinkState.Subscribed
            }));
        }

        [Test]
        public void State_RepeatedAcksRaiseStateChangedOnce()
        {
            _transport.DeliverHex(AckNotAssigned);
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(0));
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(1));

            Assert.That(_states, Is.EqualTo(new[] { LinkState.Unassigned }));
        }

        [Test]
        public void State_TelemetryKeepsTheLinkStreaming()
        {
            for (int i = 0; i <= 20; i++)
            {
                _transport.DeliverHex(UiaAllOff);
                _link.Tick(Seconds(i * 1.2));
            }

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Streaming }));
        }

        [Test]
        public void State_AckOkWhileStreaming_StaysStreaming()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _transport.DeliverHex(AckOk);
            _link.Tick(Seconds(1));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
        }

        [Test]
        public void State_TelemetryWithoutAnyAck_IsStreaming()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
        }

        [Test]
        public void State_NotAssignedWhileStreaming_StaysStreaming_ThenIsUnassigned()
        {
            // Contract 4.2: streaming wins over unassigned, and unassigned over subscribed.
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));

            _link.Tick(Seconds(4.1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Subscribed, LinkState.Streaming, LinkState.Unassigned }));
        }

        [Test]
        public void State_NotAssignedThenTelemetryThenSilence_EndsUnassigned()
        {
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));

            DeliverAt(2, UiaAllOff);
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));

            _link.Tick(Seconds(7));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned), "the last Ack still says not assigned");
        }

        [Test]
        public void State_AckOrderWithinOneTick_DoesNotMatter_TheLastAckCounts()
        {
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(0));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));

            _transport.DeliverHex(AckNotAssigned);
            _transport.DeliverHex(AckOk);
            _link.Tick(Seconds(1));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
        }

        [Test]
        public void State_DcuTelemetryAlone_IsStreaming()
        {
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[6]));
            _link.Tick(Seconds(0));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
        }

        [Test]
        public void State_PayloadTelemetryAlone_IsSubscribed_NotStreaming()
        {
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _transport.Deliver(Telemetry(TssDevice.Spm, new byte[31]));
            _link.Tick(Seconds(0));

            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
            Assert.That(_events, Is.EqualTo(new[] { "ssu", "spm" }));
            Assert.That(_link.PacketsReceived, Is.EqualTo(2));
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Subscribed }));
        }

        [Test]
        public void State_PayloadTelemetry_DoesNotKeepAStaleLinkStreaming()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _link.Tick(Seconds(5));

            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
        }

        [Test]
        public void State_TelemetryThatWaitedAcrossALongGapBetweenTicks_IsNotStreaming()
        {
            _link.Tick(Seconds(0));
            _transport.DeliverHex(UiaAllOff);

            // The app was paused: the packet may be up to a minute old.
            _link.Tick(Seconds(60));

            Assert.That(_events, Is.EqualTo(new[] { "uia" }));
            Assert.That(_link.ReceiveWindow, Is.EqualTo(Seconds(60)));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Subscribed }));
        }

        [Test]
        public void ReceiveWindow_IsTheTimeSinceThePreviousTick_AndZeroOnTheFirst()
        {
            _link.Tick(Seconds(10));
            Assert.That(_link.ReceiveWindow, Is.EqualTo(TimeSpan.Zero));

            _link.Tick(Seconds(10.5));
            Assert.That(_link.ReceiveWindow, Is.EqualTo(Seconds(0.5)));

            _link.Tick(Seconds(10.5));
            Assert.That(_link.ReceiveWindow, Is.EqualTo(TimeSpan.Zero));
        }

        [Test]
        public void ReceiveWindow_IsVisibleInsideEventHandlers()
        {
            TimeSpan seen = TimeSpan.Zero;
            _link.UiaReceived += uia => seen = _link.ReceiveWindow;
            _link.Tick(Seconds(1));
            _transport.DeliverHex(UiaAllOff);

            _link.Tick(Seconds(1.25));

            Assert.That(seen, Is.EqualTo(Seconds(0.25)));
        }

        [Test]
        public void State_UnassignedDoesNotBecomeSubscribedByTimeAlone()
        {
            _transport.DeliverHex(UiaAllOff);
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(0));

            _link.Tick(Seconds(60));

            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));
        }

        [Test]
        public void State_StreamingResumesAfterAGap()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));
            _link.Tick(Seconds(10));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));

            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(11));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
        }

        [Test]
        public void State_BadSubscribeAck_IsCountedButChangesNothing()
        {
            _transport.DeliverHex(AckBadSubscribe);
            _link.Tick(Seconds(0));

            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_link.PacketsReceived, Is.EqualTo(1));
            Assert.That(_link.PacketsRejected, Is.EqualTo(0));
            Assert.That(_states, Is.Empty);
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        public void StaleAfter_RejectsZeroAndNegative(double seconds)
        {
            Assert.That(() => _link.StaleAfter = Seconds(seconds), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_link.StaleAfter, Is.EqualTo(Seconds(4)));
        }

        // ---- is TSS answering ----

        [Test]
        public void IsAnswering_TrueFromTheFirstValidPacket_FalseAfterThreeSilentIntervals()
        {
            _link.Tick(Seconds(0));
            Assert.That(_link.IsAnswering, Is.False);

            DeliverAt(1, AckOk);
            Assert.That(_link.IsAnswering, Is.True);

            _link.Tick(Seconds(10));
            Assert.That(_link.IsAnswering, Is.True, "exactly three intervals of silence still counts");
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));

            _link.Tick(Seconds(10.1));
            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed), "the state keeps what TSS last said");

            DeliverAt(20, AckOk);
            Assert.That(_link.IsAnswering, Is.True);
            Assert.That(_answering, Is.EqualTo(new[] { true, false, true }));
        }

        [TestCase(AckNotAssigned)]
        [TestCase(AckBadSubscribe)]
        [TestCase(UiaAllOff)]
        public void IsAnswering_AnyValidPacketCounts(string hex)
        {
            _transport.DeliverHex(hex);
            _link.Tick(Seconds(0));

            Assert.That(_link.IsAnswering, Is.True);
        }

        [Test]
        public void IsAnswering_GarbageDoesNotCount()
        {
            _transport.DeliverHex("01000000");
            _transport.DeliverHex("691b90a700110005000300000000000052");
            _link.Tick(Seconds(0));

            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_answering, Is.Empty);
        }

        [Test]
        public void IsAnswering_FollowsTheResubscribeInterval()
        {
            _link.ResubscribeInterval = Seconds(1);
            _transport.DeliverHex(AckOk);
            _link.Tick(Seconds(0));

            _link.Tick(Seconds(3));
            Assert.That(_link.IsAnswering, Is.True);

            _link.Tick(Seconds(3.1));
            Assert.That(_link.IsAnswering, Is.False);
        }

        [Test]
        public void IsAnswering_AVeryLongResubscribeIntervalDoesNotOverflow()
        {
            _link.ResubscribeInterval = TimeSpan.MaxValue;
            _transport.DeliverHex(AckOk);
            _link.Tick(Seconds(0));

            _link.Tick(Seconds(3600));

            Assert.That(_link.IsAnswering, Is.True);
        }

        // ---- a clock that goes backwards ----

        [Test]
        public void Tick_WhenTheClockGoesBackwards_SubscribesAgainAndStopsStreaming()
        {
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(1000));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            _transport.SentHex.Clear();

            _link.Tick(Seconds(0));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_link.ReceiveWindow, Is.EqualTo(TimeSpan.Zero));
            Assert.That(_link.Now, Is.EqualTo(Seconds(0)));
        }

        [Test]
        public void Tick_AfterTheClockWentBackwards_WorksOnTheNewClock()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(1000));
            _link.Tick(Seconds(0));
            _transport.SentHex.Clear();

            _link.Tick(Seconds(2.9));
            Assert.That(_transport.SentHex, Is.Empty);

            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(3));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_link.IsAnswering, Is.True);

            _link.Tick(Seconds(7));
            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
        }

        // ---- Reset, for after a suspension ----

        [Test]
        public void Reset_DropsEveryQueuedDatagram()
        {
            _link.Tick(Seconds(0));
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);
            _transport.DeliverHex("01000000");

            _link.Reset();
            _link.Tick(Seconds(1));

            Assert.That(_events, Is.Empty);
            Assert.That(_states, Is.Empty);
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_link.PacketsReceived, Is.EqualTo(0));
            Assert.That(_link.PacketsRejected, Is.EqualTo(0), "dropped datagrams are not counted");
        }

        [Test]
        public void Reset_SendsNothingItself_AndTheNextTickSubscribesAgain_WithThePayloadDevice()
        {
            _link.Tick(Seconds(0));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.Tick(Seconds(1));
            _transport.SentHex.Clear();

            _link.Reset();
            Assert.That(_transport.SentHex, Is.Empty);

            // 1.1 s is well inside the 3 s interval that started at 0 s.
            _link.Tick(Seconds(1.1));
            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia, SubscribeSsu }));
            Assert.That(_link.PoiDevice, Is.EqualTo(TssDevice.Ssu));

            // The interval now counts from the Tick after the Reset.
            _transport.SentHex.Clear();
            _link.Tick(Seconds(4));
            Assert.That(_transport.SentHex, Is.Empty);
            _link.Tick(Seconds(4.1));
            Assert.That(_transport.SentHex.Count, Is.EqualTo(3));
        }

        [Test]
        public void Reset_WithoutAPayloadDevice_TheNextTickSubscribesToDcuAndUiaOnly()
        {
            _link.Tick(Seconds(0));
            _transport.SentHex.Clear();

            _link.Reset();
            _link.Tick(Seconds(0.5));

            Assert.That(_transport.SentHex, Is.EqualTo(new[] { SubscribeDcu, SubscribeUia }));
        }

        [Test]
        public void Reset_ReturnsToUnregisteredAndNotAnswering_AndRaisesBothEvents()
        {
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));
            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_link.IsAnswering, Is.True);
            _states.Clear();
            _answering.Clear();

            _link.Reset();

            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_link.IsAnswering, Is.False);
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Unregistered }));
            Assert.That(_answering, Is.EqualTo(new[] { false }));

            // Time alone brings nothing back: the link has forgotten the Ack and the telemetry.
            _link.Tick(Seconds(0.5));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Unregistered }));
        }

        [Test]
        public void Reset_ForgetsANotAssignedAck()
        {
            _transport.DeliverHex(AckNotAssigned);
            _link.Tick(Seconds(0));
            Assert.That(_link.State, Is.EqualTo(LinkState.Unassigned));

            _link.Reset();

            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
        }

        [Test]
        public void Reset_RaisesNothingWhenNothingChanges()
        {
            _link.Tick(Seconds(0));

            _link.Reset();

            Assert.That(_states, Is.Empty);
            Assert.That(_answering, Is.Empty);
        }

        [Test]
        public void Reset_KeepsTheCounters()
        {
            _transport.DeliverHex(UiaAllOff);
            _transport.DeliverHex("01000000");
            _link.Tick(Seconds(0));

            _link.Reset();

            Assert.That(_link.PacketsReceived, Is.EqualTo(1));
            Assert.That(_link.PacketsRejected, Is.EqualTo(1));
        }

        [Test]
        public void Reset_TheLinkStreamsAgainWhenNewTelemetryArrives()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));
            _link.Reset();
            _states.Clear();

            _link.Tick(Seconds(1));
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(1.1));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_link.IsAnswering, Is.True);
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Subscribed, LinkState.Streaming }));
            Assert.That(_events, Is.EqualTo(new[] { "uia", "uia" }));
        }

        [Test]
        public void Reset_AfterDispose_DoesNothing()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));
            _link.Dispose();
            _states.Clear();

            _link.Reset();

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_states, Is.Empty);
        }

        [Test]
        public void StaleAfter_CanBeChanged()
        {
            _link.StaleAfter = Seconds(1);
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _link.Tick(Seconds(1.5));

            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
        }

        // ---- telemetry dispatch ----

        [Test]
        public void Telemetry_IsDispatchedByDeviceId_NotByArrivalOrder()
        {
            _transport.Deliver(Telemetry(TssDevice.Spm, new byte[31]));
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[6]));
            _transport.DeliverHex(AckOk);
            _transport.Deliver(Telemetry(TssDevice.Ssu, new byte[34]));
            _transport.Deliver(Telemetry(TssDevice.Uia, new byte[6]));
            _transport.Deliver(Telemetry(TssDevice.Spm, new byte[32]));

            _link.Tick(Seconds(0));

            Assert.That(_events, Is.EqualTo(new[] { "spm", "dcu", "ssu", "uia", "spm" }));
            Assert.That(_link.PacketsReceived, Is.EqualTo(6));
            Assert.That(_link.PacketsRejected, Is.EqualTo(0));
        }

        [Test]
        public void Telemetry_CarriesTheParsedValues()
        {
            UiaRaw uia = null;
            DcuRaw dcu = null;
            SsuTelemetry ssu = null;
            SpmTelemetry spm = null;
            _link.UiaReceived += value => uia = value;
            _link.DcuReceived += value => dcu = value;
            _link.SsuReceived += value => ssu = value;
            _link.SpmReceived += value => spm = value;
            byte[] ssuData = new byte[34];
            ssuData[33] = 2;
            byte[] spmData = new byte[31];
            spmData[1] = 5;

            _transport.Deliver(Telemetry(TssDevice.Uia, new byte[] { 1, 0, 0, 0, 1, 0 }));
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[] { 0, 1, 0, 0, 0, 1 }));
            _transport.Deliver(Telemetry(TssDevice.Ssu, ssuData));
            _transport.Deliver(Telemetry(TssDevice.Spm, spmData));
            _link.Tick(Seconds(0));

            Assert.That(uia.EmuPower, Is.True);
            Assert.That(uia.O2Vent, Is.True);
            Assert.That(uia.WaterSupply, Is.False);
            Assert.That(dcu.Oxygen, Is.True);
            Assert.That(dcu.Co2, Is.True);
            Assert.That(dcu.Battery, Is.False);
            Assert.That(ssu.Keepout, Is.EqualTo(SsuKeepout.Active));
            Assert.That(spm.Status, Is.EqualTo(SpmStatus.Complete));
        }

        // ---- thread hand-over ----

        [Test]
        public void Events_AreRaisedOnlyFromTick()
        {
            _transport.DeliverHex(AckOk);
            _transport.DeliverHex(UiaAllOff);

            Assert.That(_events, Is.Empty);
            Assert.That(_states, Is.Empty);
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered));
            Assert.That(_link.PacketsReceived, Is.EqualTo(0));

            _link.Tick(Seconds(0));

            Assert.That(_events, Is.EqualTo(new[] { "uia" }));
            Assert.That(_states, Is.EqualTo(new[] { LinkState.Subscribed, LinkState.Streaming }));
            Assert.That(_link.PacketsReceived, Is.EqualTo(2));
        }

        [Test]
        public void Events_AreRaisedOnTheTickThread_WhenDatagramsArriveOnAnother()
        {
            int eventThread = -1;
            _link.UiaReceived += uia => eventThread = Thread.CurrentThread.ManagedThreadId;
            Thread receiver = new Thread(() => _link.OnDatagram(Hex.ToBytes(UiaAllOff), 17));

            receiver.Start();
            receiver.Join();
            Assert.That(eventThread, Is.EqualTo(-1));
            _link.Tick(Seconds(0));

            Assert.That(eventThread, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
        }

        [Test]
        public void Now_IsTheTickTimeInsideEventHandlers()
        {
            TimeSpan seen = TimeSpan.Zero;
            _link.UiaReceived += uia => seen = _link.Now;
            _transport.DeliverHex(UiaAllOff);

            _link.Tick(Seconds(42));

            Assert.That(seen, Is.EqualTo(Seconds(42)));
            Assert.That(_link.Now, Is.EqualTo(Seconds(42)));
        }

        [Test]
        public void OnDatagram_CopiesTheBuffer()
        {
            UiaRaw uia = null;
            _link.UiaReceived += value => uia = value;
            byte[] buffer = new byte[64];
            byte[] datagram = Hex.ToBytes(UiaAllOff);
            Array.Copy(datagram, buffer, datagram.Length);

            _transport.Deliver(buffer, datagram.Length);
            Array.Clear(buffer, 0, buffer.Length);
            _link.Tick(Seconds(0));

            Assert.That(uia, Is.Not.Null);
            Assert.That(_link.PacketsRejected, Is.EqualTo(0));
        }

        [Test]
        public void OnDatagram_NeverThrowsOnBadArguments()
        {
            _link.OnDatagram(null, 0);
            _link.OnDatagram(null, 5);
            _link.OnDatagram(new byte[4], -1);
            _link.OnDatagram(new byte[4], 5);

            _link.Tick(Seconds(0));

            Assert.That(_link.PacketsRejected, Is.EqualTo(4));
            Assert.That(_link.PacketsReceived, Is.EqualTo(0));
        }

        [Test]
        public void Queue_DropsTheOldestBeyond256AndCountsThemRejected()
        {
            for (int i = 0; i < 300; i++)
            {
                _transport.DeliverHex(UiaAllOff);
            }

            _link.Tick(Seconds(0));

            Assert.That(_link.PacketsReceived, Is.EqualTo(256));
            Assert.That(_link.PacketsRejected, Is.EqualTo(44));
            Assert.That(_events.Count, Is.EqualTo(256));
        }

        [Test]
        public void Tick_WhenAHandlerThrows_KeepsLaterDatagramsForTheNextTick()
        {
            bool fail = true;
            _link.UiaReceived += uia =>
            {
                if (fail)
                {
                    fail = false;
                    throw new InvalidOperationException("handler fault");
                }
            };
            _transport.DeliverHex(UiaAllOff);
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[6]));

            Assert.That(() => _link.Tick(Seconds(0)), Throws.InvalidOperationException);
            Assert.That(_events, Is.EqualTo(new[] { "uia" }));

            _link.Tick(Seconds(1));

            Assert.That(_events, Is.EqualTo(new[] { "uia", "dcu" }));
        }

        [Test]
        public void Dispose_StopsListeningToTheTransport()
        {
            Assert.That(_transport.HasListener, Is.True);

            _link.Dispose();
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            Assert.That(_transport.HasListener, Is.False);
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void Dispose_StopsSending()
        {
            _link.Dispose();

            _link.Tick(Seconds(0));
            _link.Tick(Seconds(3));
            _link.SetPoiDevice(TssDevice.Ssu);
            _link.SetPoiDevice(null);

            Assert.That(_transport.SentHex, Is.Empty);
            Assert.That(_link.PoiDevice, Is.Null);
        }

        [Test]
        public void Dispose_KeepsTheLastState_AndTickNoLongerChangesIt()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _link.Dispose();
            _link.Tick(Seconds(60));

            Assert.That(_link.State, Is.EqualTo(LinkState.Streaming));
            Assert.That(_link.Now, Is.EqualTo(Seconds(0)));
        }

        [Test]
        public void Constructor_RejectsNullArguments()
        {
            Assert.That(() => new TssLink(null, () => 0), Throws.ArgumentNullException);
            Assert.That(() => new TssLink(_transport, null), Throws.ArgumentNullException);
        }

        // ---- garbage ----

        // What it is, the datagram, and whether it passes the length and checksum checks
        // (true means the link itself must refuse it).
        private static readonly object[] Garbage =
        {
            new object[] { "empty datagram", "", false },
            new object[] { "bare 4-byte status word", "01000000", false },
            new object[] { "ten bytes", "691b90a7000a000f0002", false },
            new object[] { "TSS README example with the wrong length field", "691b90a7000c000f0001000442", false },
            new object[] { "wrong checksum", "691b90a7000c000f00040043", false },
            new object[] { "truncated UIA telemetry", "691b90a7001100020003000000000000", false },
            new object[] { "legacy JSON reply", "7b0a2022757022", false },
            new object[] { "valid packet, message code Subscribe", "691b90a7000d000f0001000244", true },
            new object[] { "valid packet, message code Unsubscribe", "691b90a7000b000f000243", true },
            new object[] { "valid packet, unknown message code 9", "691b90a7000b000f000948", true },
            new object[] { "Ack with unknown result 3", "691b90a7000c000f00040341", true },
            new object[] { "Ack with two data bytes", "691b90a7000d000f0004000043", true },
            new object[] { "Ack with no data", "691b90a7000b000f000445", true },
            new object[] { "Ack from device 2 instead of 15", "691b90a7000c00020004004f", true },
            new object[] { "UIA telemetry with 5 data bytes", "691b90a7001000020003000000000054", true },
            new object[] { "UIA telemetry with 7 data bytes", "691b90a70012000200030000000000000056", true },
            new object[] { "DCU telemetry with 7 data bytes", "691b90a70012000100030000000000000055", true },
            new object[] { "SSU telemetry with 6 data bytes", "691b90a700110004000300000000000053", true },
            new object[] { "SPM telemetry with 6 data bytes", "691b90a700110003000300000000000054", true },
            new object[] { "telemetry from CTS, which has no layout", "691b90a700110005000300000000000052", true },
            new object[] { "telemetry from the team device ID", "691b90a70011000f000300000000000058", true },
        };

        [TestCaseSource(nameof(Garbage))]
        public void Garbage_IsCountedAndOtherwiseIgnored(string what, string hex, bool wellFormed)
        {
            byte[] datagram = Hex.ToBytes(hex);
            TssPacket packet;
            PacketError error;
            Assert.That(PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error), Is.EqualTo(wellFormed), what);

            _transport.Deliver(datagram);

            _link.Tick(Seconds(0));

            Assert.That(_link.PacketsRejected, Is.EqualTo(1), what);
            Assert.That(_link.PacketsReceived, Is.EqualTo(0), what);
            Assert.That(_link.State, Is.EqualTo(LinkState.Unregistered), what);
            Assert.That(_events, Is.Empty, what);
            Assert.That(_states, Is.Empty, what);
        }

        [Test]
        public void Garbage_DoesNotStopLaterPacketsInTheSameTick()
        {
            _transport.DeliverHex("01000000");
            _transport.DeliverHex(UiaAllOff);
            _transport.DeliverHex("691b90a7000c000f00040043");
            _transport.Deliver(Telemetry(TssDevice.Dcu, new byte[6]));

            _link.Tick(Seconds(0));

            Assert.That(_events, Is.EqualTo(new[] { "uia", "dcu" }));
            Assert.That(_link.PacketsReceived, Is.EqualTo(2));
            Assert.That(_link.PacketsRejected, Is.EqualTo(2));
        }

        [Test]
        public void Garbage_DoesNotKeepAStaleLinkStreaming()
        {
            _transport.DeliverHex(UiaAllOff);
            _link.Tick(Seconds(0));

            _transport.DeliverHex("691b90a700110005000300000000000052");
            _link.Tick(Seconds(5));

            Assert.That(_link.State, Is.EqualTo(LinkState.Subscribed));
        }
    }
}
