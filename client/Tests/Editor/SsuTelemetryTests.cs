using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class SsuTelemetryTests
    {
        // The Telemetry packet from the "Example Packets" section of the TSS README.
        private const string ReadmePacket =
            "691b90a7002d0004000301020001010041480000c04000004316000000000000000000c1c800000000000000b9";

        // power on, status ready, mode BB;
        // SP: deployed, deployed, nominal, 52.75 cm, -25 C, 0 rpm;
        // BB: primed, overheated, critical, 80 cm, 35.5 C, 600 rpm;
        // keep-out breached.
        private const string HandBuilt =
            "010201" +
            "020500" + "42530000" + "c1c80000" + "00000000" +
            "010202" + "42a00000" + "420e0000" + "44160000" +
            "03";

        [Test]
        public void TryParse_ReadsTheReadmeExamplePacket()
        {
            byte[] datagram = Hex.ToBytes(ReadmePacket);
            TssPacket packet;
            PacketError error;
            Assert.That(PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error), Is.True);
            Assert.That(packet.DeviceId, Is.EqualTo((ushort)TssDevice.Ssu));
            Assert.That(packet.MessageCode, Is.EqualTo((ushort)TssMessage.Telemetry));
            SsuTelemetry ssu;

            Assert.That(SsuTelemetry.TryParse(packet.Data, out ssu), Is.True);

            Assert.That(ssu.Power, Is.True);
            Assert.That(ssu.Status, Is.EqualTo(SsuStatus.Ready));
            Assert.That(ssu.Mode, Is.EqualTo(SsuMode.ShortPeriod));
            Assert.That(ssu.ShortPeriod.Sensor, Is.EqualTo(SsuSensorState.Primed));
            Assert.That(ssu.ShortPeriod.State, Is.EqualTo(SsuDrillState.Drilling));
            Assert.That(ssu.ShortPeriod.Thermal, Is.EqualTo(SsuThermalState.Nominal));
            Assert.That(ssu.ShortPeriod.DepthCm, Is.EqualTo(12.5f));
            Assert.That(ssu.ShortPeriod.TemperatureC, Is.EqualTo(-3.0f));
            Assert.That(ssu.ShortPeriod.Rpm, Is.EqualTo(150.0f));
            Assert.That(ssu.Broadband.Sensor, Is.EqualTo(SsuSensorState.Stowed));
            Assert.That(ssu.Broadband.State, Is.EqualTo(SsuDrillState.Idle));
            Assert.That(ssu.Broadband.Thermal, Is.EqualTo(SsuThermalState.Nominal));
            Assert.That(ssu.Broadband.DepthCm, Is.EqualTo(0.0f));
            Assert.That(ssu.Broadband.TemperatureC, Is.EqualTo(-25.0f));
            Assert.That(ssu.Broadband.Rpm, Is.EqualTo(0.0f));
            Assert.That(ssu.Keepout, Is.EqualTo(SsuKeepout.Inactive));
        }

        [Test]
        public void TryParse_ReadsEveryOffsetOfAHandBuiltPayload()
        {
            SsuTelemetry ssu;

            Assert.That(SsuTelemetry.TryParse(Hex.ToBytes(HandBuilt), out ssu), Is.True);

            Assert.That(ssu.Power, Is.True);
            Assert.That(ssu.Status, Is.EqualTo(SsuStatus.Ready));
            Assert.That(ssu.Mode, Is.EqualTo(SsuMode.Broadband));
            Assert.That(ssu.ShortPeriod.Sensor, Is.EqualTo(SsuSensorState.Deployed));
            Assert.That(ssu.ShortPeriod.State, Is.EqualTo(SsuDrillState.Deployed));
            Assert.That(ssu.ShortPeriod.Thermal, Is.EqualTo(SsuThermalState.Nominal));
            Assert.That(ssu.ShortPeriod.DepthCm, Is.EqualTo(52.75f));
            Assert.That(ssu.ShortPeriod.TemperatureC, Is.EqualTo(-25.0f));
            Assert.That(ssu.ShortPeriod.Rpm, Is.EqualTo(0.0f));
            Assert.That(ssu.Broadband.Sensor, Is.EqualTo(SsuSensorState.Primed));
            Assert.That(ssu.Broadband.State, Is.EqualTo(SsuDrillState.Overheated));
            Assert.That(ssu.Broadband.Thermal, Is.EqualTo(SsuThermalState.Critical));
            Assert.That(ssu.Broadband.DepthCm, Is.EqualTo(80.0f));
            Assert.That(ssu.Broadband.TemperatureC, Is.EqualTo(35.5f));
            Assert.That(ssu.Broadband.Rpm, Is.EqualTo(600.0f));
            Assert.That(ssu.Keepout, Is.EqualTo(SsuKeepout.Breached));
        }

        [Test]
        public void TryParse_AllZero_IsOffAndIdle()
        {
            SsuTelemetry ssu;

            Assert.That(SsuTelemetry.TryParse(new byte[34], out ssu), Is.True);

            Assert.That(ssu.Power, Is.False);
            Assert.That(ssu.Status, Is.EqualTo(SsuStatus.Off));
            Assert.That(ssu.Mode, Is.EqualTo(SsuMode.ShortPeriod));
            Assert.That(ssu.ShortPeriod.Sensor, Is.EqualTo(SsuSensorState.Stowed));
            Assert.That(ssu.ShortPeriod.State, Is.EqualTo(SsuDrillState.Idle));
            Assert.That(ssu.Keepout, Is.EqualTo(SsuKeepout.Inactive));
        }

        [TestCase(0, SsuStatus.Off)]
        [TestCase(1, SsuStatus.Booting)]
        [TestCase(2, SsuStatus.Ready)]
        [TestCase(3, SsuStatus.Complete)]
        public void TryParse_ReadsStatusTable(int value, SsuStatus expected)
        {
            Assert.That(ParseWithByte(1, value).Status, Is.EqualTo(expected));
        }

        [TestCase(0, SsuSensorState.Stowed)]
        [TestCase(1, SsuSensorState.Primed)]
        [TestCase(2, SsuSensorState.Deployed)]
        public void TryParse_ReadsSensorTable(int value, SsuSensorState expected)
        {
            Assert.That(ParseWithByte(3, value).ShortPeriod.Sensor, Is.EqualTo(expected));
            Assert.That(ParseWithByte(18, value).Broadband.Sensor, Is.EqualTo(expected));
        }

        [TestCase(0, SsuDrillState.Idle)]
        [TestCase(1, SsuDrillState.Drilling)]
        [TestCase(2, SsuDrillState.Overheated)]
        [TestCase(3, SsuDrillState.Retracting)]
        [TestCase(4, SsuDrillState.Retracted)]
        [TestCase(5, SsuDrillState.Deployed)]
        public void TryParse_ReadsDrillStateTable(int value, SsuDrillState expected)
        {
            Assert.That(ParseWithByte(4, value).ShortPeriod.State, Is.EqualTo(expected));
            Assert.That(ParseWithByte(19, value).Broadband.State, Is.EqualTo(expected));
        }

        [TestCase(0, SsuThermalState.Nominal)]
        [TestCase(1, SsuThermalState.Warning)]
        [TestCase(2, SsuThermalState.Critical)]
        public void TryParse_ReadsThermalTable(int value, SsuThermalState expected)
        {
            Assert.That(ParseWithByte(5, value).ShortPeriod.Thermal, Is.EqualTo(expected));
            Assert.That(ParseWithByte(20, value).Broadband.Thermal, Is.EqualTo(expected));
        }

        [TestCase(0, SsuMode.ShortPeriod)]
        [TestCase(1, SsuMode.Broadband)]
        public void TryParse_ReadsModeTable(int value, SsuMode expected)
        {
            Assert.That(ParseWithByte(2, value).Mode, Is.EqualTo(expected));
        }

        [TestCase(0, SsuKeepout.Inactive)]
        [TestCase(1, SsuKeepout.Arming)]
        [TestCase(2, SsuKeepout.Active)]
        [TestCase(3, SsuKeepout.Breached)]
        public void TryParse_ReadsKeepoutTable(int value, SsuKeepout expected)
        {
            Assert.That(ParseWithByte(33, value).Keepout, Is.EqualTo(expected));
        }

        [TestCase(255)]
        [TestCase(100)]
        public void TryParse_UnknownEnumByte_IsUnknownForEveryEnum(int value)
        {
            Assert.That(ParseWithByte(1, value).Status, Is.EqualTo(SsuStatus.Unknown));
            Assert.That(ParseWithByte(2, value).Mode, Is.EqualTo(SsuMode.Unknown));
            Assert.That(ParseWithByte(3, value).ShortPeriod.Sensor, Is.EqualTo(SsuSensorState.Unknown));
            Assert.That(ParseWithByte(4, value).ShortPeriod.State, Is.EqualTo(SsuDrillState.Unknown));
            Assert.That(ParseWithByte(5, value).ShortPeriod.Thermal, Is.EqualTo(SsuThermalState.Unknown));
            Assert.That(ParseWithByte(18, value).Broadband.Sensor, Is.EqualTo(SsuSensorState.Unknown));
            Assert.That(ParseWithByte(19, value).Broadband.State, Is.EqualTo(SsuDrillState.Unknown));
            Assert.That(ParseWithByte(20, value).Broadband.Thermal, Is.EqualTo(SsuThermalState.Unknown));
            Assert.That(ParseWithByte(33, value).Keepout, Is.EqualTo(SsuKeepout.Unknown));
        }

        [Test]
        public void TryParse_FirstValueAboveEachTable_IsUnknown()
        {
            Assert.That(ParseWithByte(1, 4).Status, Is.EqualTo(SsuStatus.Unknown));
            Assert.That(ParseWithByte(2, 2).Mode, Is.EqualTo(SsuMode.Unknown));
            Assert.That(ParseWithByte(3, 3).ShortPeriod.Sensor, Is.EqualTo(SsuSensorState.Unknown));
            Assert.That(ParseWithByte(4, 6).ShortPeriod.State, Is.EqualTo(SsuDrillState.Unknown));
            Assert.That(ParseWithByte(5, 3).ShortPeriod.Thermal, Is.EqualTo(SsuThermalState.Unknown));
            Assert.That(ParseWithByte(33, 4).Keepout, Is.EqualTo(SsuKeepout.Unknown));
        }

        [TestCase(0)]
        [TestCase(33)]
        [TestCase(35)]
        public void TryParse_RejectsWrongSize(int size)
        {
            SsuTelemetry ssu;

            Assert.That(SsuTelemetry.TryParse(new byte[size], out ssu), Is.False);
            Assert.That(ssu, Is.Null);
        }

        [Test]
        public void TryParse_RejectsNull()
        {
            SsuTelemetry ssu;

            Assert.That(SsuTelemetry.TryParse(null, out ssu), Is.False);
            Assert.That(ssu, Is.Null);
        }

        [Test]
        public void Size_Is34Bytes()
        {
            Assert.That(SsuTelemetry.Size, Is.EqualTo(34));
        }

        private static SsuTelemetry ParseWithByte(int offset, int value)
        {
            byte[] data = new byte[34];
            data[offset] = (byte)value;
            SsuTelemetry ssu;
            Assert.That(SsuTelemetry.TryParse(data, out ssu), Is.True);
            return ssu;
        }
    }
}
