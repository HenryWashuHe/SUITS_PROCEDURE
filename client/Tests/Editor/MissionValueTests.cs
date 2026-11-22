using System;
using System.Collections.Generic;
using NUnit.Framework;
using Suits.Core.Mission;

namespace Suits.Core.Tests
{
    /// <summary>
    /// The immutable state classes and FieldValue: construction, value equality, hashing.
    /// </summary>
    [TestFixture]
    public class MissionValueTests
    {
        [Test]
        public void SwitchEnums_DefaultToUnknown()
        {
            Assert.That(default(OnOff), Is.EqualTo(OnOff.Unknown));
            Assert.That(default(OpenClosed), Is.EqualTo(OpenClosed.Unknown));
            Assert.That(default(PriSec), Is.EqualTo(PriSec.Unknown));
            Assert.That(default(ChannelAB), Is.EqualTo(ChannelAB.Unknown));
            Assert.That(default(BatterySource), Is.EqualTo(BatterySource.Unknown));
        }

        [Test]
        public void UiaState_KeepsEachSwitch()
        {
            UiaState uia = new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Closed, OnOff.Off);

            Assert.That(uia.EmuPower, Is.EqualTo(OnOff.On));
            Assert.That(uia.WaterSupply, Is.EqualTo(OpenClosed.Open));
            Assert.That(uia.WaterWaste, Is.EqualTo(OpenClosed.Closed));
            Assert.That(uia.O2Supply, Is.EqualTo(OpenClosed.Open));
            Assert.That(uia.O2Vent, Is.EqualTo(OpenClosed.Closed));
            Assert.That(uia.DepressPump, Is.EqualTo(OnOff.Off));
        }

        [Test]
        public void UiaState_EqualityIsByValue()
        {
            UiaState a = new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Closed, OnOff.Off);
            UiaState same = new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Closed, OnOff.Off);

            Assert.That(a.Equals(same), Is.True);
            Assert.That(a.Equals((object)same), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(a.Equals((UiaState)null), Is.False);
            Assert.That(a.Equals("ON"), Is.False);
        }

        [Test]
        public void UiaState_AChangeInAnySwitchBreaksEquality()
        {
            UiaState a = new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On);
            UiaState[] others =
            {
                new UiaState(OnOff.Off, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On),
                new UiaState(OnOff.On, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.On),
                new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OpenClosed.Open, OnOff.On),
                new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Closed, OpenClosed.Open, OnOff.On),
                new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Closed, OnOff.On),
                new UiaState(OnOff.On, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OpenClosed.Open, OnOff.Off),
            };

            foreach (UiaState other in others)
            {
                Assert.That(a.Equals(other), Is.False);
                Assert.That(a.GetHashCode(), Is.Not.EqualTo(other.GetHashCode()));
            }
        }

        [Test]
        public void UiaState_Unknown_HasEverySwitchUnknown()
        {
            Assert.That(UiaState.Unknown, Is.EqualTo(new UiaState(
                OnOff.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OpenClosed.Unknown, OnOff.Unknown)));
        }

        [Test]
        public void DcuState_KeepsEachSwitch()
        {
            DcuState dcu = new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Pri, OpenClosed.Open, ChannelAB.A);

            Assert.That(dcu.Batt, Is.EqualTo(BatterySource.Umb));
            Assert.That(dcu.Oxy, Is.EqualTo(PriSec.Sec));
            Assert.That(dcu.Comm, Is.EqualTo(ChannelAB.B));
            Assert.That(dcu.Fan, Is.EqualTo(PriSec.Pri));
            Assert.That(dcu.Pump, Is.EqualTo(OpenClosed.Open));
            Assert.That(dcu.Co2, Is.EqualTo(ChannelAB.A));
        }

        [Test]
        public void DcuState_EqualityIsByValue()
        {
            DcuState a = new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Pri, OpenClosed.Open, ChannelAB.A);
            DcuState same = new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.B, PriSec.Pri, OpenClosed.Open, ChannelAB.A);

            Assert.That(a.Equals(same), Is.True);
            Assert.That(a.Equals((object)same), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(a.Equals((DcuState)null), Is.False);
            Assert.That(a.Equals(new object()), Is.False);
        }

        [Test]
        public void DcuState_AChangeInAnySwitchBreaksEquality()
        {
            DcuState a = new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Open, ChannelAB.A);
            DcuState[] others =
            {
                new DcuState(BatterySource.Local, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Open, ChannelAB.A),
                new DcuState(BatterySource.Umb, PriSec.Sec, ChannelAB.A, PriSec.Pri, OpenClosed.Open, ChannelAB.A),
                new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.B, PriSec.Pri, OpenClosed.Open, ChannelAB.A),
                new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.A, PriSec.Sec, OpenClosed.Open, ChannelAB.A),
                new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Closed, ChannelAB.A),
                new DcuState(BatterySource.Umb, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Open, ChannelAB.B),
            };

            foreach (DcuState other in others)
            {
                Assert.That(a.Equals(other), Is.False);
                Assert.That(a.GetHashCode(), Is.Not.EqualTo(other.GetHashCode()));
            }
        }

        [Test]
        public void DcuState_Unknown_HasEverySwitchUnknown()
        {
            Assert.That(DcuState.Unknown, Is.EqualTo(new DcuState(
                BatterySource.Unknown, PriSec.Unknown, ChannelAB.Unknown, PriSec.Unknown, OpenClosed.Unknown, ChannelAB.Unknown)));
        }

        [Test]
        public void ErrorState_KeepsEachFlagAndComparesByValue()
        {
            ErrorState a = new ErrorState(true, false, true, false);

            Assert.That(a.FanError, Is.True);
            Assert.That(a.OxyError, Is.False);
            Assert.That(a.PowerError, Is.True);
            Assert.That(a.ScrubberError, Is.False);
            Assert.That(a.Equals(new ErrorState(true, false, true, false)), Is.True);
            Assert.That(a.Equals((object)new ErrorState(true, false, true, false)), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(new ErrorState(true, false, true, false).GetHashCode()));
            Assert.That(a.Equals(new ErrorState(false, false, true, false)), Is.False);
            Assert.That(a.Equals(new ErrorState(true, true, true, false)), Is.False);
            Assert.That(a.Equals(new ErrorState(true, false, false, false)), Is.False);
            Assert.That(a.Equals(new ErrorState(true, false, true, true)), Is.False);
            Assert.That(a.Equals((ErrorState)null), Is.False);
        }

        [Test]
        public void EvaState_KeepsItsValuesAndComparesByValue()
        {
            EvaState a = new EvaState(true, 412.5);

            Assert.That(a.Started, Is.True);
            Assert.That(a.ElapsedSeconds, Is.EqualTo(412.5));
            Assert.That(a.Equals(new EvaState(true, 412.5)), Is.True);
            Assert.That(a.Equals((object)new EvaState(true, 412.5)), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(new EvaState(true, 412.5).GetHashCode()));
            Assert.That(a.Equals(new EvaState(false, 412.5)), Is.False);
            Assert.That(a.Equals(new EvaState(true, 413)), Is.False);
            Assert.That(a.Equals((EvaState)null), Is.False);
        }

        [Test]
        public void SuitState_ExposesItsValues()
        {
            SuitState suit = new SuitState(new Dictionary<string, double> { { "heart_rate", 92 }, { "temperature", 21.1 } });

            Assert.That(suit.Values.Count, Is.EqualTo(2));
            Assert.That(suit.Values["heart_rate"], Is.EqualTo(92.0));
            Assert.That(suit.Values["temperature"], Is.EqualTo(21.1));
            Assert.That(suit.Values.ContainsKey("Heart_Rate"), Is.False, "names are case-sensitive");
        }

        [Test]
        public void SuitState_IsNotAffectedByLaterChangesToItsInput()
        {
            Dictionary<string, double> input = new Dictionary<string, double> { { "heart_rate", 92 } };
            SuitState suit = new SuitState(input);

            input["heart_rate"] = 150;
            input["temperature"] = 30;

            Assert.That(suit.Values.Count, Is.EqualTo(1));
            Assert.That(suit.Values["heart_rate"], Is.EqualTo(92.0));
        }

        [Test]
        public void SuitState_ValuesCannotBeChangedThroughACast()
        {
            SuitState suit = new SuitState(new Dictionary<string, double> { { "heart_rate", 92 } });

            Assert.That(suit.Values, Is.Not.InstanceOf<Dictionary<string, double>>());
            IDictionary<string, double> writable = suit.Values as IDictionary<string, double>;
            if (writable != null)
            {
                Assert.That(() => writable["heart_rate"] = 1, Throws.InstanceOf<NotSupportedException>());
            }
            Assert.That(suit.Values["heart_rate"], Is.EqualTo(92.0));
        }

        [Test]
        public void SuitState_EqualityIsByNamesAndNumbers_WhateverTheOrder()
        {
            SuitState a = new SuitState(new[]
            {
                new KeyValuePair<string, double>("heart_rate", 92),
                new KeyValuePair<string, double>("temperature", 21.1),
            });
            SuitState sameOtherOrder = new SuitState(new[]
            {
                new KeyValuePair<string, double>("temperature", 21.1),
                new KeyValuePair<string, double>("heart_rate", 92),
            });

            Assert.That(a.Equals(sameOtherOrder), Is.True);
            Assert.That(a.Equals((object)sameOtherOrder), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(sameOtherOrder.GetHashCode()));
        }

        [Test]
        public void SuitState_DifferentNumberNameOrCountBreaksEquality()
        {
            SuitState a = new SuitState(new Dictionary<string, double> { { "heart_rate", 92 }, { "temperature", 21.1 } });

            Assert.That(a.Equals(new SuitState(new Dictionary<string, double> { { "heart_rate", 93 }, { "temperature", 21.1 } })), Is.False);
            Assert.That(a.Equals(new SuitState(new Dictionary<string, double> { { "heart_rate", 92 }, { "coolant_storage", 21.1 } })), Is.False);
            Assert.That(a.Equals(new SuitState(new Dictionary<string, double> { { "heart_rate", 92 } })), Is.False);
            Assert.That(a.Equals((SuitState)null), Is.False);
            Assert.That(a.Equals("suit"), Is.False);
        }

        [Test]
        public void SuitState_RejectsNullInput()
        {
            Assert.That(() => new SuitState(null), Throws.ArgumentNullException);
        }

        [Test]
        public void FieldValue_OfText()
        {
            FieldValue value = FieldValue.OfText("OPEN", true);

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Text));
            Assert.That(value.Text, Is.EqualTo("OPEN"));
            Assert.That(value.IsKnown, Is.True);
            Assert.That(FieldValue.OfText("OPEN", false).IsKnown, Is.False);
        }

        [Test]
        public void FieldValue_OfNumber()
        {
            FieldValue value = FieldValue.OfNumber(3.5, true);

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Number));
            Assert.That(value.Number, Is.EqualTo(3.5));
            Assert.That(value.IsKnown, Is.True);
            Assert.That(value.Text, Is.Null);
            Assert.That(FieldValue.OfNumber(3.5, false).IsKnown, Is.False);
            Assert.That(FieldValue.OfNumber(double.NaN, true).IsKnown, Is.False);
            Assert.That(FieldValue.OfNumber(double.PositiveInfinity, true).IsKnown, Is.False);
        }

        [Test]
        public void FieldValue_OfBool()
        {
            FieldValue value = FieldValue.OfBool(true, true);

            Assert.That(value.Kind, Is.EqualTo(FieldKind.Bool));
            Assert.That(value.Bool, Is.True);
            Assert.That(value.IsKnown, Is.True);
            Assert.That(FieldValue.OfBool(true, false).IsKnown, Is.False);
            Assert.That(FieldValue.OfBool(false, true).Bool, Is.False);
        }

        [Test]
        public void FieldValue_Default_IsNotKnown()
        {
            Assert.That(default(FieldValue).IsKnown, Is.False);
        }
    }
}
