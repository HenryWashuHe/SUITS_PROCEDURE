using System;
using NUnit.Framework;
using Suits.Core.Mission;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class TssMissionFeedTests
    {
        private FakeTransport _transport;
        private TssLink _link;
        private MissionState _state;

        [SetUp]
        public void SetUp()
        {
            _transport = new FakeTransport();
            _link = new TssLink(_transport, () => 0);
            _state = new MissionState();
        }

        private static TimeSpan Seconds(double seconds)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        private void DeliverTelemetry(TssDevice device, params byte[] data)
        {
            _transport.Deliver(PacketCodec.Encode(new TssPacket(0, (ushort)device, (ushort)TssMessage.Telemetry, data)));
        }

        [Test]
        public void UiaTelemetry_ReachesMissionStateAsTssDirect()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                DeliverTelemetry(TssDevice.Uia, 1, 0, 0, 0, 1, 0);
                _link.Tick(Seconds(20));
            }

            Assert.That(_state.Uia, Is.EqualTo(new UiaState(
                OnOff.On, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Open, OnOff.Off)));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(20)), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_state.HasData(MissionGroup.Dcu), Is.False);
        }

        [Test]
        public void DcuTelemetry_ReachesMissionStateThroughTheMapper()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(DcuPolarity.OneIsPrimary, true), _state))
            {
                DeliverTelemetry(TssDevice.Dcu, 1, 1, 0, 0, 1, 0);
                _link.Tick(Seconds(20));
            }

            Assert.That(_state.Dcu, Is.EqualTo(new DcuState(
                BatterySource.Umb, PriSec.Pri, ChannelAB.A, PriSec.Sec, OpenClosed.Open, ChannelAB.B)));
            Assert.That(_state.SourceOf(MissionGroup.Dcu), Is.EqualTo(MissionSource.TssDirect));
        }

        [Test]
        public void DefaultMapper_LeavesTheBatteryUnknown_SoItsFieldIsNotKnown()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                DeliverTelemetry(TssDevice.Dcu, 0, 0, 0, 0, 0, 0);
                _link.Tick(Seconds(20));
            }
            FieldValue batt;
            FieldValue oxy;

            Assert.That(_state.TryGetField("dcu.batt", Seconds(20), out batt), Is.True);
            Assert.That(_state.TryGetField("dcu.oxy", Seconds(20), out oxy), Is.True);
            Assert.That(batt.IsKnown, Is.False);
            Assert.That(batt.Text, Is.EqualTo("UNKNOWN"));
            Assert.That(oxy.IsKnown, Is.True);
            Assert.That(oxy.Text, Is.EqualTo("PRI"));
        }

        [Test]
        public void Samples_GoStaleWhenTelemetryStops()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                DeliverTelemetry(TssDevice.Uia, 0, 0, 0, 0, 0, 0);
                _link.Tick(Seconds(20));
                _link.Tick(Seconds(25));
            }

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(24)), Is.False);
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(25)), Is.True);
        }

        [Test]
        public void Sample_IsAsOldAsTheTimeSinceThePreviousTick()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                _link.Tick(Seconds(20));
                DeliverTelemetry(TssDevice.Uia, 0, 0, 0, 0, 0, 0);
                DeliverTelemetry(TssDevice.Dcu, 0, 0, 0, 0, 0, 0);
                _link.Tick(Seconds(20.25));
            }

            Assert.That(_state.Age(MissionGroup.Uia, Seconds(20.25)), Is.EqualTo(Seconds(0.25)));
            Assert.That(_state.Age(MissionGroup.Dcu, Seconds(20.25)), Is.EqualTo(Seconds(0.25)));
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(20.25)), Is.False);
        }

        [Test]
        public void Sample_ThatWaitedAcrossALongGapBetweenTicks_IsStoredStale()
        {
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                _link.Tick(Seconds(0));
                DeliverTelemetry(TssDevice.Uia, 1, 0, 0, 0, 0, 0);

                // A stall of the main thread: the packet waited up to 60 s in the queue.
                _link.Tick(Seconds(60));
            }
            FieldValue power;

            Assert.That(_state.Age(MissionGroup.Uia, Seconds(60)), Is.EqualTo(Seconds(60)));
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(60)), Is.True);
            Assert.That(_state.TryGetField("uia.emu_power", Seconds(60), out power), Is.True);
            Assert.That(power.IsKnown, Is.False);
            Assert.That(_link.State, Is.Not.EqualTo(LinkState.Streaming));
        }

        [Test]
        public void Sample_ThatWaitedAcrossALongGap_DoesNotReplaceAFresherBackendSample()
        {
            UiaState fromBackend = new UiaState(
                OnOff.Off, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OnOff.Off);
            using (new TssMissionFeed(_link, new SwitchMapper(), _state))
            {
                _link.Tick(Seconds(0));
                DeliverTelemetry(TssDevice.Uia, 1, 0, 0, 0, 0, 0);
                _state.Apply(fromBackend, MissionSource.Backend, Seconds(60), Seconds(0.35));

                _link.Tick(Seconds(60));
            }

            Assert.That(_state.Uia, Is.EqualTo(fromBackend));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
        }

        [Test]
        public void Dispose_StopsFeeding()
        {
            TssMissionFeed feed = new TssMissionFeed(_link, new SwitchMapper(), _state);

            feed.Dispose();
            DeliverTelemetry(TssDevice.Uia, 1, 0, 0, 0, 0, 0);
            DeliverTelemetry(TssDevice.Dcu, 0, 0, 0, 0, 0, 0);
            _link.Tick(Seconds(20));

            Assert.That(_state.HasData(MissionGroup.Uia), Is.False);
            Assert.That(_state.HasData(MissionGroup.Dcu), Is.False);
        }

        [Test]
        public void Constructor_RejectsNullArguments()
        {
            SwitchMapper mapper = new SwitchMapper();

            Assert.That(() => new TssMissionFeed(null, mapper, _state), Throws.ArgumentNullException);
            Assert.That(() => new TssMissionFeed(_link, null, _state), Throws.ArgumentNullException);
            Assert.That(() => new TssMissionFeed(_link, mapper, null), Throws.ArgumentNullException);
        }
    }
}
