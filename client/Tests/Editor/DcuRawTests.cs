using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class DcuRawTests
    {
        [TestCase(0, true, false, false, false, false, false)]
        [TestCase(1, false, true, false, false, false, false)]
        [TestCase(2, false, false, true, false, false, false)]
        [TestCase(3, false, false, false, true, false, false)]
        [TestCase(4, false, false, false, false, true, false)]
        [TestCase(5, false, false, false, false, false, true)]
        public void TryParse_ReadsEachByteIntoItsSwitch(int setByte, bool battery, bool oxygen, bool comm, bool fan,
            bool pump, bool co2)
        {
            byte[] data = new byte[6];
            data[setByte] = 1;
            DcuRaw dcu;

            Assert.That(DcuRaw.TryParse(data, out dcu), Is.True);
            Assert.That(dcu.Battery, Is.EqualTo(battery));
            Assert.That(dcu.Oxygen, Is.EqualTo(oxygen));
            Assert.That(dcu.Comm, Is.EqualTo(comm));
            Assert.That(dcu.Fan, Is.EqualTo(fan));
            Assert.That(dcu.Pump, Is.EqualTo(pump));
            Assert.That(dcu.Co2, Is.EqualTo(co2));
        }

        [Test]
        public void TryParse_TreatsAnyNonzeroByteAsTrue()
        {
            DcuRaw dcu;

            Assert.That(DcuRaw.TryParse(new byte[] { 0, 9, 0, 0, 0, 128 }, out dcu), Is.True);
            Assert.That(dcu.Battery, Is.False);
            Assert.That(dcu.Oxygen, Is.True);
            Assert.That(dcu.Co2, Is.True);
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(7)]
        public void TryParse_RejectsWrongSize(int size)
        {
            DcuRaw dcu;

            Assert.That(DcuRaw.TryParse(new byte[size], out dcu), Is.False);
            Assert.That(dcu, Is.Null);
        }

        [Test]
        public void TryParse_RejectsNull()
        {
            DcuRaw dcu;

            Assert.That(DcuRaw.TryParse(null, out dcu), Is.False);
            Assert.That(dcu, Is.Null);
        }

        [Test]
        public void Size_IsSixBytes()
        {
            Assert.That(DcuRaw.Size, Is.EqualTo(6));
        }
    }
}
