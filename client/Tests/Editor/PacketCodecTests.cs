using System;
using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class PacketCodecTests
    {
        private const uint Timestamp = 0x691B90A7;

        // The verified packets of docs/shared/tss-reference.md: hex, device ID, message code, data hex.
        private static readonly object[] VerifiedPackets =
        {
            new object[] { "691b90a7000d000f0001000244", 15, 1, "0002" },
            new object[] { "691b90a7000d000f0001000147", 15, 1, "0001" },
            new object[] { "691b90a7000d000f0001000442", 15, 1, "0004" },
            new object[] { "691b90a7000b000f000243", 15, 2, "" },
            new object[] { "691b90a7000c000f00040042", 15, 4, "00" },
            new object[] { "691b90a7000c000f00040143", 15, 4, "01" },
            new object[] { "691b90a7000c000f00040240", 15, 4, "02" },
            new object[] { "691b90a700110002000300000000000055", 2, 3, "000000000000" },
        };

        [TestCaseSource(nameof(VerifiedPackets))]
        public void Encode_ProducesVerifiedPacket(string packetHex, int deviceId, int messageCode, string dataHex)
        {
            TssPacket packet = new TssPacket(Timestamp, (ushort)deviceId, (ushort)messageCode, Hex.ToBytes(dataHex));

            Assert.That(Hex.ToText(PacketCodec.Encode(packet)), Is.EqualTo(packetHex));
        }

        [TestCaseSource(nameof(VerifiedPackets))]
        public void TryDecode_ReadsVerifiedPacket(string packetHex, int deviceId, int messageCode, string dataHex)
        {
            byte[] datagram = Hex.ToBytes(packetHex);
            TssPacket packet;
            PacketError error;

            bool ok = PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error);

            Assert.That(ok, Is.True);
            Assert.That(error, Is.EqualTo(PacketError.None));
            Assert.That(packet.Timestamp, Is.EqualTo(Timestamp));
            Assert.That(packet.DeviceId, Is.EqualTo((ushort)deviceId));
            Assert.That(packet.MessageCode, Is.EqualTo((ushort)messageCode));
            Assert.That(Hex.ToText(packet.Data), Is.EqualTo(dataHex));
        }

        [Test]
        public void RoundTrip_KeepsEveryField()
        {
            byte[] data = new byte[300];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)(i * 7);
            }
            TssPacket original = new TssPacket(0xFEDCBA98, 0x1234, 0xABCD, data);

            byte[] datagram = PacketCodec.Encode(original);
            TssPacket decoded;
            PacketError error;
            bool ok = PacketCodec.TryDecode(datagram, datagram.Length, out decoded, out error);

            Assert.That(ok, Is.True);
            Assert.That(datagram.Length, Is.EqualTo(311));
            Assert.That(decoded.Timestamp, Is.EqualTo(0xFEDCBA98));
            Assert.That(decoded.DeviceId, Is.EqualTo(0x1234));
            Assert.That(decoded.MessageCode, Is.EqualTo(0xABCD));
            Assert.That(decoded.Data, Is.EqualTo(data));
        }

        [Test]
        public void Encode_WritesLengthBigEndianAndXorChecksum()
        {
            byte[] datagram = PacketCodec.Encode(new TssPacket(1, 2, 3, new byte[] { 0x10, 0x20 }));

            Assert.That(Hex.ToText(datagram), Is.EqualTo("00000001" + "000d" + "0002" + "0003" + "1020" + "3d"));
        }

        [Test]
        public void TryDecode_ReadsOnlyTheGivenLengthOfALargerBuffer()
        {
            byte[] buffer = new byte[64];
            byte[] datagram = Hex.ToBytes("691b90a7000c000f00040143");
            Array.Copy(datagram, buffer, datagram.Length);
            TssPacket packet;
            PacketError error;

            bool ok = PacketCodec.TryDecode(buffer, datagram.Length, out packet, out error);

            Assert.That(ok, Is.True);
            Assert.That(packet.Data, Is.EqualTo(new byte[] { 1 }));
        }

        [Test]
        public void TryDecode_CopiesTheData()
        {
            byte[] datagram = Hex.ToBytes("691b90a7000c000f00040143");
            TssPacket packet;
            PacketError error;
            PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error);

            datagram[10] = 0x77;

            Assert.That(packet.Data[0], Is.EqualTo(1));
        }

        [Test]
        public void TryDecode_RejectsTheTssReadmeExampleSubscribe()
        {
            // The TSS README's own example: 13 bytes whose length field says 12.
            AssertRejected(Hex.ToBytes("691b90a7000c000f0001000442"), 13, PacketError.LengthMismatch);
        }

        [Test]
        public void TryDecode_RejectsEmptyDatagram()
        {
            AssertRejected(new byte[0], 0, PacketError.TooShort);
        }

        [Test]
        public void TryDecode_RejectsFourByteStatusWord()
        {
            AssertRejected(new byte[] { 1, 0, 0, 0 }, 4, PacketError.TooShort);
        }

        [Test]
        public void TryDecode_RejectsTenBytes()
        {
            AssertRejected(Hex.ToBytes("691b90a7000a000f0002"), 10, PacketError.TooShort);
        }

        [Test]
        public void TryDecode_RejectsLengthFieldLargerThanReceived()
        {
            AssertRejected(Hex.ToBytes("691b90a7000d000f00040042"), 12, PacketError.LengthMismatch);
        }

        [Test]
        public void TryDecode_RejectsLengthFieldSmallerThanReceived()
        {
            AssertRejected(Hex.ToBytes("691b90a7000b000f00040042"), 12, PacketError.LengthMismatch);
        }

        [Test]
        public void TryDecode_RejectsTruncatedPacket()
        {
            // A valid 13-byte Subscribe of which only 12 bytes arrived.
            AssertRejected(Hex.ToBytes("691b90a7000d000f0001000244"), 12, PacketError.LengthMismatch);
        }

        [Test]
        public void TryDecode_RejectsWrongChecksum()
        {
            AssertRejected(Hex.ToBytes("691b90a7000c000f00040043"), 12, PacketError.BadChecksum);
        }

        [Test]
        public void TryDecode_RejectsOneFlippedDataBit()
        {
            AssertRejected(Hex.ToBytes("691b90a700110002000300000100000055"), 17, PacketError.BadChecksum);
        }

        [Test]
        public void TryDecode_RejectsNullBuffer()
        {
            AssertRejected(null, 0, PacketError.BadBuffer);
        }

        [Test]
        public void TryDecode_RejectsLengthBeyondBuffer()
        {
            AssertRejected(Hex.ToBytes("691b90a7000c000f00040042"), 13, PacketError.BadBuffer);
        }

        [Test]
        public void TryDecode_RejectsNegativeLength()
        {
            AssertRejected(Hex.ToBytes("691b90a7000c000f00040042"), -1, PacketError.BadBuffer);
        }

        [Test]
        public void TryDecode_NeverThrowsOnAnyShortInput()
        {
            for (int length = 0; length < 24; length++)
            {
                byte[] buffer = new byte[length];
                for (int i = 0; i < length; i++)
                {
                    buffer[i] = 0xFF;
                }
                TssPacket packet;
                PacketError error;

                Assert.That(PacketCodec.TryDecode(buffer, length, out packet, out error), Is.False, "length " + length);
            }
        }

        [Test]
        public void Encode_TreatsNullDataAsEmpty()
        {
            TssPacket packet = new TssPacket(Timestamp, 15, 2, null);

            Assert.That(packet.Data, Is.Empty);
            Assert.That(Hex.ToText(PacketCodec.Encode(packet)), Is.EqualTo("691b90a7000b000f000243"));
        }

        [Test]
        public void Encode_AcceptsTheLargestData()
        {
            byte[] datagram = PacketCodec.Encode(new TssPacket(0, 15, 3, new byte[PacketCodec.MaxDataSize]));

            Assert.That(datagram.Length, Is.EqualTo(65535));
            Assert.That(datagram[4], Is.EqualTo(0xFF));
            Assert.That(datagram[5], Is.EqualTo(0xFF));
        }

        [Test]
        public void Encode_RejectsDataTooLongForTheLengthField()
        {
            TssPacket packet = new TssPacket(0, 15, 3, new byte[PacketCodec.MaxDataSize + 1]);

            Assert.That(() => PacketCodec.Encode(packet), Throws.ArgumentException);
        }

        [Test]
        public void Encode_RejectsNullPacket()
        {
            Assert.That(() => PacketCodec.Encode(null), Throws.ArgumentNullException);
        }

        [Test]
        public void WireConstants_MatchTheProtocol()
        {
            Assert.That(PacketCodec.HeaderSize, Is.EqualTo(10));
            Assert.That(PacketCodec.MinPacketSize, Is.EqualTo(11));
            Assert.That((ushort)TssDevice.Dcu, Is.EqualTo(1));
            Assert.That((ushort)TssDevice.Uia, Is.EqualTo(2));
            Assert.That((ushort)TssDevice.Spm, Is.EqualTo(3));
            Assert.That((ushort)TssDevice.Ssu, Is.EqualTo(4));
            Assert.That((ushort)TssDevice.Cts, Is.EqualTo(5));
            Assert.That((ushort)TssDevice.Xrf, Is.EqualTo(6));
            Assert.That((ushort)TssDevice.Team, Is.EqualTo(15));
            Assert.That((ushort)TssMessage.Subscribe, Is.EqualTo(1));
            Assert.That((ushort)TssMessage.Unsubscribe, Is.EqualTo(2));
            Assert.That((ushort)TssMessage.Telemetry, Is.EqualTo(3));
            Assert.That((ushort)TssMessage.Ack, Is.EqualTo(4));
            Assert.That((byte)AckResult.Ok, Is.EqualTo(0));
            Assert.That((byte)AckResult.NotAssigned, Is.EqualTo(1));
            Assert.That((byte)AckResult.BadSubscribe, Is.EqualTo(2));
        }

        private static void AssertRejected(byte[] buffer, int length, PacketError expected)
        {
            TssPacket packet;
            PacketError error;

            bool ok = PacketCodec.TryDecode(buffer, length, out packet, out error);

            Assert.That(ok, Is.False);
            Assert.That(packet, Is.Null);
            Assert.That(error, Is.EqualTo(expected));
        }
    }
}
