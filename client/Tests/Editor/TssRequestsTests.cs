using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class TssRequestsTests
    {
        private const uint Timestamp = 0x691B90A7;

        [TestCase(TssDevice.Uia, "691b90a7000d000f0001000244")]
        [TestCase(TssDevice.Dcu, "691b90a7000d000f0001000147")]
        [TestCase(TssDevice.Ssu, "691b90a7000d000f0001000442")]
        public void BuildSubscribe_MatchesVerifiedPacket(TssDevice device, string expectedHex)
        {
            Assert.That(Hex.ToText(TssRequests.BuildSubscribe(device, Timestamp)), Is.EqualTo(expectedHex));
        }

        [TestCase(TssDevice.Dcu, 1)]
        [TestCase(TssDevice.Uia, 2)]
        [TestCase(TssDevice.Spm, 3)]
        [TestCase(TssDevice.Ssu, 4)]
        [TestCase(TssDevice.Cts, 5)]
        [TestCase(TssDevice.Xrf, 6)]
        public void BuildSubscribe_SendsFromTeamDeviceWithTargetAsTwoBytes(TssDevice device, int wireId)
        {
            byte[] datagram = TssRequests.BuildSubscribe(device, 42);
            TssPacket packet;
            PacketError error;

            Assert.That(PacketCodec.TryDecode(datagram, datagram.Length, out packet, out error), Is.True);
            Assert.That(packet.Timestamp, Is.EqualTo(42u));
            Assert.That(packet.DeviceId, Is.EqualTo(15));
            Assert.That(packet.MessageCode, Is.EqualTo(1));
            Assert.That(packet.Data, Is.EqualTo(new byte[] { 0, (byte)wireId }));
        }

        [Test]
        public void BuildUnsubscribe_MatchesVerifiedPacket()
        {
            Assert.That(Hex.ToText(TssRequests.BuildUnsubscribe(Timestamp)), Is.EqualTo("691b90a7000b000f000243"));
        }
    }
}
