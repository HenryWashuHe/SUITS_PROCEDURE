using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class SpmTelemetryTests
    {
        // power on, status orienting, mode ORIENT, level, level locked, truss locked,
        // not aligned, orientation locked; tilt x 1.5, tilt y -2.25, truss height 0.5,
        // azimuth 123.25, voltage 29.5; then the sun azimuth hint.
        private const string Head =
            "0104010101040001" + "3fc00000" + "c0100000" + "3f000000" + "42f68000" + "41ec0000";

        [Test]
        public void TryParse_ReadsEveryOffsetOfAFullPayload()
        {
            // Sun azimuth 123.456 has a nonzero last byte, so this proves byte 31 is used.
            SpmTelemetry spm;

            Assert.That(SpmTelemetry.TryParse(Hex.ToBytes(Head + "42f6e979"), out spm), Is.True);

            Assert.That(spm.Power, Is.True);
            Assert.That(spm.Status, Is.EqualTo(SpmStatus.Orienting));
            Assert.That(spm.Mode, Is.EqualTo(SpmMode.Orient));
            Assert.That(spm.Level, Is.True);
            Assert.That(spm.LevelLocked, Is.True);
            Assert.That(spm.Truss, Is.EqualTo(SpmTrussState.Locked));
            Assert.That(spm.AzimuthAligned, Is.False);
            Assert.That(spm.OrientationLocked, Is.True);
            Assert.That(spm.TiltXDeg, Is.EqualTo(1.5f));
            Assert.That(spm.TiltYDeg, Is.EqualTo(-2.25f));
            Assert.That(spm.TrussHeight, Is.EqualTo(0.5f));
            Assert.That(spm.AzimuthDeg, Is.EqualTo(123.25f));
            Assert.That(spm.Voltage, Is.EqualTo(29.5f));
            Assert.That(spm.SunAzimuthApproxDeg, Is.EqualTo(123.456f));
            Assert.That(spm.SunAzimuthTruncated, Is.False);
        }

        [Test]
        public void TryParse_31Bytes_RebuildsSunAzimuthWithAZeroLastByte()
        {
            // What the current TSS sends: sun azimuth 120 (42 f0 00 00) without its last byte.
            byte[] data = Hex.ToBytes(Head + "42f000");
            Assert.That(data.Length, Is.EqualTo(31));
            SpmTelemetry spm;

            Assert.That(SpmTelemetry.TryParse(data, out spm), Is.True);

            Assert.That(spm.SunAzimuthApproxDeg, Is.EqualTo(120.0f));
            Assert.That(spm.SunAzimuthTruncated, Is.True);
            Assert.That(spm.Status, Is.EqualTo(SpmStatus.Orienting));
            Assert.That(spm.Voltage, Is.EqualTo(29.5f));
        }

        [TestCase("42700000", 60.0f)]
        [TestCase("43960000", 300.0f)]
        [TestCase("00000000", 0.0f)]
        public void TryParse_31Bytes_RecoversEveryMultipleOfTenExactly(string sunHex, float expected)
        {
            SpmTelemetry spm;

            Assert.That(SpmTelemetry.TryParse(Hex.ToBytes(Head + sunHex.Substring(0, 6)), out spm), Is.True);

            Assert.That(spm.SunAzimuthApproxDeg, Is.EqualTo(expected));
        }

        [Test]
        public void TryParse_ReadsEachFlagFromItsOwnByte()
        {
            Assert.That(ParseWithByte(0, 1).Power, Is.True);
            Assert.That(ParseWithByte(3, 1).Level, Is.True);
            Assert.That(ParseWithByte(4, 1).LevelLocked, Is.True);
            Assert.That(ParseWithByte(6, 1).AzimuthAligned, Is.True);
            Assert.That(ParseWithByte(7, 1).OrientationLocked, Is.True);

            SpmTelemetry onlyAligned = ParseWithByte(6, 1);
            Assert.That(onlyAligned.Power, Is.False);
            Assert.That(onlyAligned.Level, Is.False);
            Assert.That(onlyAligned.LevelLocked, Is.False);
            Assert.That(onlyAligned.OrientationLocked, Is.False);
        }

        [TestCase(0, SpmStatus.Off)]
        [TestCase(1, SpmStatus.Booting)]
        [TestCase(2, SpmStatus.Leveling)]
        [TestCase(3, SpmStatus.Deploying)]
        [TestCase(4, SpmStatus.Orienting)]
        [TestCase(5, SpmStatus.Complete)]
        public void TryParse_ReadsStatusTable(int value, SpmStatus expected)
        {
            Assert.That(ParseWithByte(1, value).Status, Is.EqualTo(expected));
        }

        [TestCase(0, SpmMode.Level)]
        [TestCase(1, SpmMode.Orient)]
        public void TryParse_ReadsModeTable(int value, SpmMode expected)
        {
            Assert.That(ParseWithByte(2, value).Mode, Is.EqualTo(expected));
        }

        [TestCase(0, SpmTrussState.Stowed)]
        [TestCase(1, SpmTrussState.Unlocked)]
        [TestCase(2, SpmTrussState.Raising)]
        [TestCase(3, SpmTrussState.Deployed)]
        [TestCase(4, SpmTrussState.Locked)]
        public void TryParse_ReadsTrussTable(int value, SpmTrussState expected)
        {
            Assert.That(ParseWithByte(5, value).Truss, Is.EqualTo(expected));
        }

        [TestCase(255)]
        [TestCase(100)]
        public void TryParse_UnknownEnumByte_IsUnknownForEveryEnum(int value)
        {
            Assert.That(ParseWithByte(1, value).Status, Is.EqualTo(SpmStatus.Unknown));
            Assert.That(ParseWithByte(2, value).Mode, Is.EqualTo(SpmMode.Unknown));
            Assert.That(ParseWithByte(5, value).Truss, Is.EqualTo(SpmTrussState.Unknown));
        }

        [Test]
        public void TryParse_FirstValueAboveEachTable_IsUnknown()
        {
            Assert.That(ParseWithByte(1, 6).Status, Is.EqualTo(SpmStatus.Unknown));
            Assert.That(ParseWithByte(2, 2).Mode, Is.EqualTo(SpmMode.Unknown));
            Assert.That(ParseWithByte(5, 5).Truss, Is.EqualTo(SpmTrussState.Unknown));
        }

        [TestCase(0)]
        [TestCase(30)]
        [TestCase(33)]
        public void TryParse_RejectsWrongSize(int size)
        {
            SpmTelemetry spm;

            Assert.That(SpmTelemetry.TryParse(new byte[size], out spm), Is.False);
            Assert.That(spm, Is.Null);
        }

        [Test]
        public void TryParse_RejectsNull()
        {
            SpmTelemetry spm;

            Assert.That(SpmTelemetry.TryParse(null, out spm), Is.False);
            Assert.That(spm, Is.Null);
        }

        [Test]
        public void Sizes_Are32And31Bytes()
        {
            Assert.That(SpmTelemetry.FullSize, Is.EqualTo(32));
            Assert.That(SpmTelemetry.TruncatedSize, Is.EqualTo(31));
        }

        private static SpmTelemetry ParseWithByte(int offset, int value)
        {
            byte[] data = new byte[31];
            data[offset] = (byte)value;
            SpmTelemetry spm;
            Assert.That(SpmTelemetry.TryParse(data, out spm), Is.True);
            return spm;
        }
    }
}
