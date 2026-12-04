using NUnit.Framework;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class UiaRawTests
    {
        [TestCase(0, true, false, false, false, false, false)]
        [TestCase(1, false, true, false, false, false, false)]
        [TestCase(2, false, false, true, false, false, false)]
        [TestCase(3, false, false, false, true, false, false)]
        [TestCase(4, false, false, false, false, true, false)]
        [TestCase(5, false, false, false, false, false, true)]
        public void TryParse_ReadsEachByteIntoItsSwitch(int setByte, bool emuPower, bool waterSupply, bool waterWaste,
            bool o2Supply, bool o2Vent, bool depressPump)
        {
            byte[] data = new byte[6];
            data[setByte] = 1;
            UiaRaw uia;

            Assert.That(UiaRaw.TryParse(data, out uia), Is.True);
            Assert.That(uia.EmuPower, Is.EqualTo(emuPower));
            Assert.That(uia.WaterSupply, Is.EqualTo(waterSupply));
            Assert.That(uia.WaterWaste, Is.EqualTo(waterWaste));
            Assert.That(uia.O2Supply, Is.EqualTo(o2Supply));
            Assert.That(uia.O2Vent, Is.EqualTo(o2Vent));
            Assert.That(uia.DepressPump, Is.EqualTo(depressPump));
        }

        [Test]
        public void TryParse_TreatsAnyNonzeroByteAsTrue()
        {
            UiaRaw uia;

            Assert.That(UiaRaw.TryParse(new byte[] { 2, 0, 255, 0, 0, 0 }, out uia), Is.True);
            Assert.That(uia.EmuPower, Is.True);
            Assert.That(uia.WaterSupply, Is.False);
            Assert.That(uia.WaterWaste, Is.True);
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(7)]
        public void TryParse_RejectsWrongSize(int size)
        {
            UiaRaw uia;

            Assert.That(UiaRaw.TryParse(new byte[size], out uia), Is.False);
            Assert.That(uia, Is.Null);
        }

        [Test]
        public void TryParse_RejectsNull()
        {
            UiaRaw uia;

            Assert.That(UiaRaw.TryParse(null, out uia), Is.False);
            Assert.That(uia, Is.Null);
        }

        [Test]
        public void Size_IsSixBytes()
        {
            Assert.That(UiaRaw.Size, Is.EqualTo(6));
        }
    }
}
