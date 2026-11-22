using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using Suits.Core.Mission;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    /// <summary>
    /// Talks to a real TSS over UDP. Explicit: these never run in a normal test run.
    /// Set TSS_HOST to the address TSS prints at start and assign this machine's device to a
    /// group with a team on the TSS web page. Then:
    /// <c>dotnet test --filter Category=Integration</c> runs the two tests that need nobody
    /// at TSS; <c>dotnet test --filter Category=IntegrationManual</c> runs the one during
    /// which somebody must flip a switch. The tests only send Subscribe; they never write to TSS.
    /// </summary>
    [TestFixture]
    public class TssIntegrationTests
    {
        private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ResumeTimeout = TimeSpan.FromSeconds(6);

        private string _host;

        [SetUp]
        public void SetUp()
        {
            _host = Environment.GetEnvironmentVariable("TSS_HOST");
            if (string.IsNullOrEmpty(_host))
            {
                Assert.Ignore("Set the environment variable TSS_HOST to the TSS address, for example 192.168.1.20.");
            }
        }

        [Test]
        [Category("Integration")]
        [Explicit("Needs a running TSS; set TSS_HOST.")]
        public void SubscribeUia_IsAckedAndUiaTelemetryArrivesWithinFiveSeconds()
        {
            Inbox inbox = new Inbox();
            using (UdpTssTransport transport = new UdpTssTransport(_host, UdpTssTransport.DefaultPort))
            {
                transport.Received += inbox.OnDatagram;
                uint unixTime = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                transport.Send(TssRequests.BuildSubscribe(TssDevice.Uia, unixTime));

                TssPacket ack = inbox.WaitFor(
                    packet => packet.DeviceId == (ushort)TssDevice.Team && packet.MessageCode == (ushort)TssMessage.Ack,
                    ReplyTimeout);
                Assert.That(ack, Is.Not.Null, "No Ack from " + _host + " within 5 s. Is TSS running at that address?");
                Assert.That(ack.Data.Length, Is.EqualTo(1));
                Assert.That((AckResult)ack.Data[0], Is.EqualTo(AckResult.Ok),
                    "TSS answered, but this device is not assigned to a group with a team (TSS web page, Groups).");

                TssPacket telemetry = inbox.WaitFor(
                    packet => packet.DeviceId == (ushort)TssDevice.Uia && packet.MessageCode == (ushort)TssMessage.Telemetry,
                    ReplyTimeout);
                Assert.That(telemetry, Is.Not.Null, "No UIA telemetry within 5 s of the Ack.");
                UiaRaw uia;
                Assert.That(UiaRaw.TryParse(telemetry.Data, out uia), Is.True, "UIA telemetry was not 6 bytes.");
                TestContext.WriteLine("UIA data: " + Hex.ToText(telemetry.Data));
            }
        }

        /// <summary>
        /// The resume path: with UIA telemetry flowing through the whole stack, does what the
        /// app does after a suspension (Reopen, Reset, Clear) and waits for fresh UIA telemetry
        /// on the new socket.
        /// </summary>
        [Test]
        [Category("Integration")]
        [Explicit("Needs a running TSS; set TSS_HOST.")]
        public void AfterReopenResetAndClear_UiaTelemetryArrivesAgainWithinSixSeconds()
        {
            MissionState mission = new MissionState();
            Stopwatch clock = Stopwatch.StartNew();
            using (UdpTssTransport transport = new UdpTssTransport(_host, UdpTssTransport.DefaultPort))
            using (TssLink link = new TssLink(transport, () => (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
            using (new TssMissionFeed(link, new SwitchMapper(), mission))
            {
                int uiaPackets = 0;
                link.UiaReceived += uia => uiaPackets++;
                link.StateChanged += state => TestContext.WriteLine(clock.Elapsed.TotalSeconds.ToString("F1") + " s  link " + state);

                Assert.That(WaitForFreshUia(link, mission, clock, ReplyTimeout + ReplyTimeout), Is.True,
                    "No UIA telemetry from " + _host + " within 10 s. Link state: " + link.State + ".");
                TestContext.WriteLine(clock.Elapsed.TotalSeconds.ToString("F1") + " s  UIA telemetry, then Reopen, Reset and Clear");

                transport.Reopen();
                link.Reset();
                mission.Clear();
                TimeSpan resumedAt = clock.Elapsed;
                int uiaPacketsBefore = uiaPackets;
                Assert.That(link.State, Is.EqualTo(LinkState.Unregistered));
                Assert.That(link.IsAnswering, Is.False);
                Assert.That(mission.HasData(MissionGroup.Uia), Is.False);

                Assert.That(WaitForFreshUia(link, mission, clock, ResumeTimeout), Is.True,
                    "No UIA telemetry within 6 s of Reopen, Reset and Clear. Link state: " + link.State + ".");
                TestContext.WriteLine(clock.Elapsed.TotalSeconds.ToString("F1") + " s  UIA telemetry again, "
                    + (clock.Elapsed - resumedAt).TotalSeconds.ToString("F1") + " s after the reset");
                Assert.That(uiaPackets, Is.GreaterThan(uiaPacketsBefore));
                Assert.That(mission.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
                Assert.That(link.State, Is.EqualTo(LinkState.Streaming));
                Assert.That(link.IsAnswering, Is.True);
                Assert.That(transport.ReceiveErrors, Is.EqualTo(0));
                Assert.That(transport.SendErrors, Is.EqualTo(0));
            }
        }

        /// <summary>
        /// Runs the whole stack (UDP transport, link, mapper, mission state) and waits for the
        /// UIA EMU PWR switch to change. While it waits, flip EMU PWR on the TSS web page.
        /// TSS_FLIP_TIMEOUT_S sets how long it waits; the default is 30 seconds.
        /// </summary>
        [Test]
        [Category("IntegrationManual")]
        [Explicit("Needs a running TSS and somebody to flip EMU PWR; set TSS_HOST.")]
        public void EmuPowerFlip_ReachesMissionState()
        {
            double timeoutSeconds = 30;
            string timeoutText = Environment.GetEnvironmentVariable("TSS_FLIP_TIMEOUT_S");
            if (!string.IsNullOrEmpty(timeoutText))
            {
                timeoutSeconds = double.Parse(timeoutText, System.Globalization.CultureInfo.InvariantCulture);
            }

            MissionState mission = new MissionState();
            List<string> seen = new List<string>();
            Stopwatch clock = Stopwatch.StartNew();
            using (UdpTssTransport transport = new UdpTssTransport(_host, UdpTssTransport.DefaultPort))
            using (TssLink link = new TssLink(transport, () => (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
            using (new TssMissionFeed(link, new SwitchMapper(), mission))
            {
                link.StateChanged += state => TestContext.WriteLine(clock.Elapsed.TotalSeconds.ToString("F1") + " s  link " + state);
                while (clock.Elapsed.TotalSeconds < timeoutSeconds && seen.Count < 2)
                {
                    link.Tick(clock.Elapsed);
                    mission.Tick(clock.Elapsed);

                    FieldValue power;
                    Assert.That(mission.TryGetField("uia.emu_power", clock.Elapsed, out power), Is.True);
                    if (power.IsKnown && (seen.Count == 0 || seen[seen.Count - 1] != power.Text))
                    {
                        seen.Add(power.Text);
                        TestContext.WriteLine(clock.Elapsed.TotalSeconds.ToString("F1") + " s  uia.emu_power " + power.Text);
                    }
                    Thread.Sleep(20);
                }

                Assert.That(seen.Count, Is.GreaterThan(0),
                    "No UIA telemetry from " + _host + ". Link state: " + link.State + ".");
                Assert.That(seen.Count, Is.EqualTo(2),
                    "uia.emu_power stayed " + seen[0] + " for " + timeoutSeconds + " s. Flip EMU PWR on the TSS web page while the test runs.");
                Assert.That(mission.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
                Assert.That(link.State, Is.EqualTo(LinkState.Streaming));
                Assert.That(link.IsAnswering, Is.True);
            }
        }

        // Ticks the link and the mission state, as an app does every frame, until the mission
        // state holds a UIA sample that is not stale.
        private static bool WaitForFreshUia(TssLink link, MissionState mission, Stopwatch clock, TimeSpan timeout)
        {
            TimeSpan deadline = clock.Elapsed + timeout;
            while (clock.Elapsed < deadline)
            {
                link.Tick(clock.Elapsed);
                mission.Tick(clock.Elapsed);
                if (!mission.IsStale(MissionGroup.Uia, clock.Elapsed))
                {
                    return true;
                }
                Thread.Sleep(20);
            }
            return false;
        }

        /// <summary>
        /// Collects valid packets on the transport's receive thread and lets the test thread
        /// wait for one that matches.
        /// </summary>
        private sealed class Inbox
        {
            private readonly object _lock = new object();
            private readonly List<TssPacket> _packets = new List<TssPacket>();

            public void OnDatagram(byte[] buffer, int length)
            {
                TssPacket packet;
                PacketError error;
                if (!PacketCodec.TryDecode(buffer, length, out packet, out error))
                {
                    return;
                }
                lock (_lock)
                {
                    _packets.Add(packet);
                    Monitor.PulseAll(_lock);
                }
            }

            public TssPacket WaitFor(Predicate<TssPacket> match, TimeSpan timeout)
            {
                Stopwatch waited = Stopwatch.StartNew();
                lock (_lock)
                {
                    while (true)
                    {
                        TssPacket found = _packets.Find(match);
                        if (found != null)
                        {
                            return found;
                        }
                        TimeSpan left = timeout - waited.Elapsed;
                        if (left <= TimeSpan.Zero)
                        {
                            return null;
                        }
                        Monitor.Wait(_lock, left);
                    }
                }
            }
        }
    }
}
