using System;
using System.Collections.Generic;
using NUnit.Framework;
using Suits.Core.Mission;

namespace Suits.Core.Tests
{
    /// <summary>
    /// MissionState.TryGetField: the field paths the procedure engine uses.
    /// </summary>
    [TestFixture]
    public class MissionFieldTests
    {
        private static readonly TimeSpan Now = TimeSpan.FromSeconds(10);

        private MissionState _state;

        [SetUp]
        public void SetUp()
        {
            _state = new MissionState();
        }

        private FieldValue Get(string path)
        {
            return Get(path, Now);
        }

        private FieldValue Get(string path, TimeSpan now)
        {
            FieldValue value;
            Assert.That(_state.TryGetField(path, now, out value), Is.True, path);
            return value;
        }

        private void ApplyUia(UiaState uia)
        {
            _state.Apply(uia, MissionSource.TssDirect, Now, TimeSpan.Zero);
        }

        private void ApplyDcu(DcuState dcu)
        {
            _state.Apply(dcu, MissionSource.TssDirect, Now, TimeSpan.Zero);
        }

        private static void AssertText(FieldValue value, string text, bool known)
        {
            Assert.That(value.Kind, Is.EqualTo(FieldKind.Text));
            Assert.That(value.Text, Is.EqualTo(text));
            Assert.That(value.IsKnown, Is.EqualTo(known));
        }

        // ---- switches ----

        [Test]
        public void Uia_EveryPathReadsItsOwnSwitch_OffAndClosed()
        {
            // One switch differs from the rest in each state, so a crossed path would show.
            ApplyUia(new UiaState(OnOff.Off, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On));
            AssertText(Get("uia.emu_power"), "OFF", true);

            ApplyUia(new UiaState(OnOff.On, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On));
            AssertText(Get("uia.water_supply"), "CLOSED", true);

            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Open, OnOff.On));
            AssertText(Get("uia.water_waste"), "CLOSED", true);

            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OnOff.On));
            AssertText(Get("uia.o2_supply"), "CLOSED", true);

            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Closed, OnOff.On));
            AssertText(Get("uia.o2_vent"), "CLOSED", true);

            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.Off));
            AssertText(Get("uia.depress_pump"), "OFF", true);
        }

        [Test]
        public void Uia_EveryPathReadsOnAndOpen()
        {
            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On));

            AssertText(Get("uia.emu_power"), "ON", true);
            AssertText(Get("uia.water_supply"), "OPEN", true);
            AssertText(Get("uia.water_waste"), "OPEN", true);
            AssertText(Get("uia.o2_supply"), "OPEN", true);
            AssertText(Get("uia.o2_vent"), "OPEN", true);
            AssertText(Get("uia.depress_pump"), "ON", true);
        }

        [Test]
        public void Dcu_EveryPathReadsItsOwnSwitch_FirstPositions()
        {
            ApplyDcu(new DcuState(BatterySource.Local, PriSec.Sec, ChannelAB.B, PriSec.Sec, OpenClosed.Open, ChannelAB.B));
            AssertText(Get("dcu.batt"), "LOCAL", true);

            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.B, PriSec.Sec, OpenClosed.Open, ChannelAB.B));
            AssertText(Get("dcu.oxy"), "PRI", true);

            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.A, PriSec.Sec, OpenClosed.Open, ChannelAB.B));
            AssertText(Get("dcu.comm"), "A", true);

            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Pri, OpenClosed.Open, ChannelAB.B));
            AssertText(Get("dcu.fan"), "PRI", true);

            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Sec, OpenClosed.Closed, ChannelAB.B));
            AssertText(Get("dcu.pump"), "CLOSED", true);

            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Sec, OpenClosed.Open, ChannelAB.A));
            AssertText(Get("dcu.co2"), "A", true);
        }

        [Test]
        public void Dcu_EveryPathReadsTheSecondPositions()
        {
            ApplyDcu(new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Sec, OpenClosed.Open, ChannelAB.B));

            AssertText(Get("dcu.batt"), "UMB", true);
            AssertText(Get("dcu.oxy"), "SEC", true);
            AssertText(Get("dcu.comm"), "B", true);
            AssertText(Get("dcu.fan"), "SEC", true);
            AssertText(Get("dcu.pump"), "OPEN", true);
            AssertText(Get("dcu.co2"), "B", true);
        }

        [Test]
        public void UnknownSwitch_IsNotKnown_WhileItsNeighboursAre()
        {
            ApplyDcu(new DcuState(BatterySource.Unknown, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Closed, ChannelAB.A));

            AssertText(Get("dcu.batt"), "UNKNOWN", false);
            AssertText(Get("dcu.oxy"), "PRI", true);
        }

        [Test]
        public void UnknownSwitch_OfEveryType_IsNotKnown()
        {
            ApplyUia(UiaState.Unknown);
            ApplyDcu(DcuState.Unknown);

            foreach (string path in new[]
            {
                "uia.emu_power", "uia.water_supply", "uia.water_waste", "uia.o2_supply", "uia.o2_vent", "uia.depress_pump",
                "dcu.batt", "dcu.oxy", "dcu.comm", "dcu.fan", "dcu.pump", "dcu.co2"
            })
            {
                AssertText(Get(path), "UNKNOWN", false);
            }
            Assert.That(FieldValue.UnknownText, Is.EqualTo("UNKNOWN"));
        }

        [Test]
        public void NoData_SwitchesAreUnknownAndNotKnown()
        {
            AssertText(Get("uia.emu_power"), "UNKNOWN", false);
            AssertText(Get("dcu.pump"), "UNKNOWN", false);
        }

        [Test]
        public void StaleGroup_KeepsItsLastValueButIsNotKnown()
        {
            ApplyUia(new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On));

            AssertText(Get("uia.emu_power", Now + TimeSpan.FromSeconds(4)), "ON", true);
            AssertText(Get("uia.emu_power", Now + TimeSpan.FromSeconds(4.1)), "ON", false);
        }

        // ---- suit ----

        [Test]
        public void Suit_ReadsNumbersByTelemetryName()
        {
            _state.Apply(new SuitState(new Dictionary<string, double>
            {
                { "oxy_pri_pressure", 1432.0 },
                { "suit_pressure_total", 0.0 },
                { "heart_rate", 92.0 },
            }), MissionSource.Backend, Now, TimeSpan.Zero);

            FieldValue pressure = Get("suit.oxy_pri_pressure");
            Assert.That(pressure.Kind, Is.EqualTo(FieldKind.Number));
            Assert.That(pressure.Number, Is.EqualTo(1432.0));
            Assert.That(pressure.IsKnown, Is.True);
            Assert.That(Get("suit.suit_pressure_total").Number, Is.EqualTo(0.0));
            Assert.That(Get("suit.suit_pressure_total").IsKnown, Is.True);
            Assert.That(Get("suit.heart_rate").Number, Is.EqualTo(92.0));
        }

        [Test]
        public void Suit_NameMissingFromTheSample_IsNotKnown()
        {
            _state.Apply(new SuitState(new Dictionary<string, double> { { "heart_rate", 92.0 } }),
                MissionSource.Backend, Now, TimeSpan.Zero);

            FieldValue value = Get("suit.oxy_pri_pressure");

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Number));
            Assert.That(value.IsKnown, Is.False);
            Assert.That(value.Number, Is.NaN);
        }

        [Test]
        public void Suit_NoData_IsNotKnownAndNaN()
        {
            FieldValue value = Get("suit.oxy_pri_pressure");

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Number));
            Assert.That(value.IsKnown, Is.False);
            Assert.That(value.Number, Is.NaN);
        }

        [Test]
        public void Suit_Stale_KeepsItsLastNumberButIsNotKnown()
        {
            _state.Apply(new SuitState(new Dictionary<string, double> { { "heart_rate", 92.0 } }),
                MissionSource.Backend, Now, TimeSpan.Zero);

            FieldValue value = Get("suit.heart_rate", Now + TimeSpan.FromSeconds(8.1));

            Assert.That(value.Number, Is.EqualTo(92.0));
            Assert.That(value.IsKnown, Is.False);
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void Suit_NonFiniteNumber_IsNotKnown(double number)
        {
            _state.Apply(new SuitState(new Dictionary<string, double> { { "heart_rate", number } }),
                MissionSource.Backend, Now, TimeSpan.Zero);

            Assert.That(Get("suit.heart_rate").IsKnown, Is.False);
        }

        // ---- error and eva ----

        [TestCase("error.fan_error", true, false, false, false)]
        [TestCase("error.oxy_error", false, true, false, false)]
        [TestCase("error.power_error", false, false, true, false)]
        [TestCase("error.scrubber_error", false, false, false, true)]
        public void Error_EveryPathReadsItsOwnFlag(string path, bool fan, bool oxy, bool power, bool scrubber)
        {
            _state.Apply(new ErrorState(fan, oxy, power, scrubber), MissionSource.Backend, Now, TimeSpan.Zero);

            foreach (string other in new[] { "error.fan_error", "error.oxy_error", "error.power_error", "error.scrubber_error" })
            {
                FieldValue value = Get(other);
                Assert.That(value.Kind, Is.EqualTo(FieldKind.Bool), other);
                Assert.That(value.IsKnown, Is.True, other);
                Assert.That(value.Bool, Is.EqualTo(other == path), other);
            }
        }

        [Test]
        public void Error_NoData_IsNotKnownAndFalse()
        {
            FieldValue value = Get("error.fan_error");

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Bool));
            Assert.That(value.IsKnown, Is.False);
            Assert.That(value.Bool, Is.False);
        }

        [Test]
        public void Error_Stale_KeepsItsLastFlagButIsNotKnown()
        {
            _state.Apply(new ErrorState(true, false, false, false), MissionSource.Backend, Now, TimeSpan.Zero);

            FieldValue value = Get("error.fan_error", Now + TimeSpan.FromSeconds(9));

            Assert.That(value.Bool, Is.True);
            Assert.That(value.IsKnown, Is.False);
        }

        [Test]
        public void Eva_ReadsStartedAndElapsedSeconds()
        {
            _state.Apply(new EvaState(true, 412), MissionSource.Backend, Now, TimeSpan.Zero);

            FieldValue started = Get("eva.started");
            FieldValue elapsed = Get("eva.elapsed_s");

            Assert.That(started.Kind, Is.EqualTo(FieldKind.Bool));
            Assert.That(started.Bool, Is.True);
            Assert.That(started.IsKnown, Is.True);
            Assert.That(elapsed.Kind, Is.EqualTo(FieldKind.Number));
            Assert.That(elapsed.Number, Is.EqualTo(412.0));
            Assert.That(elapsed.IsKnown, Is.True);
        }

        [Test]
        public void Eva_NotStarted_IsAKnownFalse()
        {
            _state.Apply(new EvaState(false, 0), MissionSource.Backend, Now, TimeSpan.Zero);

            Assert.That(Get("eva.started").Bool, Is.False);
            Assert.That(Get("eva.started").IsKnown, Is.True);
        }

        [Test]
        public void Eva_NoData_IsNotKnown()
        {
            Assert.That(Get("eva.started").IsKnown, Is.False);
            Assert.That(Get("eva.started").Bool, Is.False);
            Assert.That(Get("eva.elapsed_s").IsKnown, Is.False);
            Assert.That(Get("eva.elapsed_s").Number, Is.NaN);
        }

        // ---- paths that name no field ----

        [TestCase(null)]
        [TestCase("")]
        [TestCase("uia")]
        [TestCase("uia.")]
        [TestCase(".emu_power")]
        [TestCase("suit.")]
        [TestCase("uia.nope")]
        [TestCase("uia.EMU_POWER")]
        [TestCase("UIA.emu_power")]
        [TestCase("uia.emu_power.extra")]
        [TestCase("dcu.battery")]
        [TestCase("dcu.emu_power")]
        [TestCase("error.fan")]
        [TestCase("eva.elapsed")]
        [TestCase("nav.heading")]
        [TestCase("tss.link")]
        public void UnknownPath_ReturnsFalse(string path)
        {
            _state.Apply(UiaState.Unknown, MissionSource.Mock, Now, TimeSpan.Zero);
            FieldValue value;

            Assert.That(_state.TryGetField(path, Now, out value), Is.False);
            Assert.That(value.IsKnown, Is.False);
        }
    }
}
