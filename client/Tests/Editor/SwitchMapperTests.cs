using NUnit.Framework;
using Suits.Core.Mission;
using Suits.Core.Tss;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class SwitchMapperTests
    {
        private static readonly DcuRaw DcuAllZero = new DcuRaw(false, false, false, false, false, false);
        private static readonly DcuRaw DcuAllOne = new DcuRaw(true, true, true, true, true, true);

        [Test]
        public void Defaults_AreZeroIsPrimaryAndBatteryNotTrusted()
        {
            SwitchMapper mapper = new SwitchMapper();

            Assert.That(mapper.DcuPolarity, Is.EqualTo(DcuPolarity.ZeroIsPrimary));
            Assert.That(mapper.BatteryByteTrusted, Is.False);
        }

        [Test]
        public void MapUia_AllZero_IsOffAndClosed()
        {
            UiaState uia = new SwitchMapper().MapUia(new UiaRaw(false, false, false, false, false, false));

            Assert.That(uia, Is.EqualTo(new UiaState(
                OnOff.Off, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OnOff.Off)));
        }

        [Test]
        public void MapUia_AllOne_IsOnAndOpen()
        {
            UiaState uia = new SwitchMapper().MapUia(new UiaRaw(true, true, true, true, true, true));

            Assert.That(uia, Is.EqualTo(new UiaState(
                OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On)));
        }

        [Test]
        public void MapUia_KeepsEachSwitchInItsOwnField()
        {
            SwitchMapper mapper = new SwitchMapper();

            Assert.That(mapper.MapUia(new UiaRaw(true, false, false, false, false, false)).EmuPower, Is.EqualTo(OnOff.On));
            Assert.That(mapper.MapUia(new UiaRaw(false, true, false, false, false, false)).WaterSupply, Is.EqualTo(OpenClosed.Open));
            Assert.That(mapper.MapUia(new UiaRaw(false, false, true, false, false, false)).WaterWaste, Is.EqualTo(OpenClosed.Open));
            Assert.That(mapper.MapUia(new UiaRaw(false, false, false, true, false, false)).O2Supply, Is.EqualTo(OpenClosed.Open));
            Assert.That(mapper.MapUia(new UiaRaw(false, false, false, false, true, false)).O2Vent, Is.EqualTo(OpenClosed.Open));
            Assert.That(mapper.MapUia(new UiaRaw(false, false, false, false, false, true)).DepressPump, Is.EqualTo(OnOff.On));
        }

        [Test]
        public void MapUia_IsNotAffectedByDcuSettings()
        {
            UiaRaw raw = new UiaRaw(true, false, true, false, true, false);

            Assert.That(new SwitchMapper(DcuPolarity.OneIsPrimary, true).MapUia(raw), Is.EqualTo(new SwitchMapper().MapUia(raw)));
        }

        [Test]
        public void MapDcu_ZeroIsPrimary_ReadsZeroAsPriAndA()
        {
            DcuState dcu = new SwitchMapper(DcuPolarity.ZeroIsPrimary, false).MapDcu(DcuAllZero);

            Assert.That(dcu.Oxy, Is.EqualTo(PriSec.Pri));
            Assert.That(dcu.Fan, Is.EqualTo(PriSec.Pri));
            Assert.That(dcu.Co2, Is.EqualTo(ChannelAB.A));
        }

        [Test]
        public void MapDcu_ZeroIsPrimary_ReadsOneAsSecAndB()
        {
            DcuState dcu = new SwitchMapper(DcuPolarity.ZeroIsPrimary, false).MapDcu(DcuAllOne);

            Assert.That(dcu.Oxy, Is.EqualTo(PriSec.Sec));
            Assert.That(dcu.Fan, Is.EqualTo(PriSec.Sec));
            Assert.That(dcu.Co2, Is.EqualTo(ChannelAB.B));
        }

        [Test]
        public void MapDcu_OneIsPrimary_ReadsOneAsPriAndA()
        {
            DcuState dcu = new SwitchMapper(DcuPolarity.OneIsPrimary, false).MapDcu(DcuAllOne);

            Assert.That(dcu.Oxy, Is.EqualTo(PriSec.Pri));
            Assert.That(dcu.Fan, Is.EqualTo(PriSec.Pri));
            Assert.That(dcu.Co2, Is.EqualTo(ChannelAB.A));
        }

        [Test]
        public void MapDcu_OneIsPrimary_ReadsZeroAsSecAndB()
        {
            DcuState dcu = new SwitchMapper(DcuPolarity.OneIsPrimary, false).MapDcu(DcuAllZero);

            Assert.That(dcu.Oxy, Is.EqualTo(PriSec.Sec));
            Assert.That(dcu.Fan, Is.EqualTo(PriSec.Sec));
            Assert.That(dcu.Co2, Is.EqualTo(ChannelAB.B));
        }

        [TestCase(DcuPolarity.ZeroIsPrimary)]
        [TestCase(DcuPolarity.OneIsPrimary)]
        public void MapDcu_CommAndPumpDoNotFollowPolarity(DcuPolarity polarity)
        {
            SwitchMapper mapper = new SwitchMapper(polarity, false);

            Assert.That(mapper.MapDcu(DcuAllZero).Comm, Is.EqualTo(ChannelAB.A));
            Assert.That(mapper.MapDcu(DcuAllOne).Comm, Is.EqualTo(ChannelAB.B));
            Assert.That(mapper.MapDcu(DcuAllZero).Pump, Is.EqualTo(OpenClosed.Closed));
            Assert.That(mapper.MapDcu(DcuAllOne).Pump, Is.EqualTo(OpenClosed.Open));
        }

        [Test]
        public void MapDcu_KeepsEachSwitchInItsOwnField()
        {
            SwitchMapper mapper = new SwitchMapper(DcuPolarity.ZeroIsPrimary, true);

            Assert.That(mapper.MapDcu(new DcuRaw(true, false, false, false, false, false)).Batt, Is.EqualTo(BatterySource.Umb));
            Assert.That(mapper.MapDcu(new DcuRaw(false, true, false, false, false, false)).Oxy, Is.EqualTo(PriSec.Sec));
            Assert.That(mapper.MapDcu(new DcuRaw(false, false, true, false, false, false)).Comm, Is.EqualTo(ChannelAB.B));
            Assert.That(mapper.MapDcu(new DcuRaw(false, false, false, true, false, false)).Fan, Is.EqualTo(PriSec.Sec));
            Assert.That(mapper.MapDcu(new DcuRaw(false, false, false, false, true, false)).Pump, Is.EqualTo(OpenClosed.Open));
            Assert.That(mapper.MapDcu(new DcuRaw(false, false, false, false, false, true)).Co2, Is.EqualTo(ChannelAB.B));
        }

        [TestCase(DcuPolarity.ZeroIsPrimary)]
        [TestCase(DcuPolarity.OneIsPrimary)]
        public void MapDcu_BatteryIsUnknownByDefault_NeverLocalFromAZeroByte(DcuPolarity polarity)
        {
            SwitchMapper mapper = new SwitchMapper(polarity, false);

            Assert.That(mapper.MapDcu(DcuAllZero).Batt, Is.EqualTo(BatterySource.Unknown));
            Assert.That(mapper.MapDcu(DcuAllOne).Batt, Is.EqualTo(BatterySource.Unknown));
            Assert.That(new SwitchMapper().MapDcu(DcuAllZero).Batt, Is.EqualTo(BatterySource.Unknown));
        }

        [Test]
        public void MapDcu_TrustedBattery_ReadsZeroAsLocalAndOneAsUmb()
        {
            SwitchMapper mapper = new SwitchMapper(DcuPolarity.ZeroIsPrimary, true);

            Assert.That(mapper.BatteryByteTrusted, Is.True);
            Assert.That(mapper.MapDcu(DcuAllZero).Batt, Is.EqualTo(BatterySource.Local));
            Assert.That(mapper.MapDcu(DcuAllOne).Batt, Is.EqualTo(BatterySource.Umb));
        }

        [Test]
        public void Constructor_RejectsUndefinedPolarity()
        {
            Assert.That(() => new SwitchMapper((DcuPolarity)7, false), Throws.InstanceOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void Map_RejectsNull()
        {
            SwitchMapper mapper = new SwitchMapper();

            Assert.That(() => mapper.MapUia(null), Throws.ArgumentNullException);
            Assert.That(() => mapper.MapDcu(null), Throws.ArgumentNullException);
        }
    }
}
