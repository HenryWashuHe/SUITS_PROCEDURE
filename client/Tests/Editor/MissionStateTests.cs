using System;
using System.Collections.Generic;
using NUnit.Framework;
using Suits.Core.Mission;

namespace Suits.Core.Tests
{
    [TestFixture]
    public class MissionStateTests
    {
        private static readonly UiaState UiaOff = new UiaState(
            OnOff.Off, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OnOff.Off);

        private static readonly UiaState UiaPowerOn = new UiaState(
            OnOff.On, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OnOff.Off);

        private static readonly DcuState DcuDefault = new DcuState(
            BatterySource.Unknown, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Closed, ChannelAB.A);

        private MissionState _state;
        private List<MissionGroup> _changed;
        private List<string> _staleEvents;

        [SetUp]
        public void SetUp()
        {
            _state = new MissionState();
            _changed = new List<MissionGroup>();
            _staleEvents = new List<string>();
            _state.Changed += group => _changed.Add(group);
            _state.StaleChanged += (group, stale) => _staleEvents.Add(group + (stale ? " stale" : " fresh"));
        }

        private static TimeSpan Seconds(double seconds)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        private static SuitState Suit(double oxyPriPressure)
        {
            return new SuitState(new Dictionary<string, double> { { "oxy_pri_pressure", oxyPriPressure } });
        }

        // ---- empty store ----

        [Test]
        public void NewStore_HasNoDataAndEveryGroupIsStale()
        {
            foreach (MissionGroup group in Enum.GetValues(typeof(MissionGroup)))
            {
                Assert.That(_state.HasData(group), Is.False, group.ToString());
                Assert.That(_state.SourceOf(group), Is.Null, group.ToString());
                Assert.That(_state.Age(group, Seconds(5)), Is.Null, group.ToString());
                Assert.That(_state.IsStale(group, Seconds(0)), Is.True, group.ToString());
            }
            Assert.That(_state.Uia, Is.Null);
            Assert.That(_state.Dcu, Is.Null);
            Assert.That(_state.Suit, Is.Null);
            Assert.That(_state.Error, Is.Null);
            Assert.That(_state.Eva, Is.Null);
        }

        [Test]
        public void NewStore_HasTheDefaultStaleLimits()
        {
            Assert.That(_state.GetStaleAfter(MissionGroup.Uia), Is.EqualTo(Seconds(4)));
            Assert.That(_state.GetStaleAfter(MissionGroup.Dcu), Is.EqualTo(Seconds(4)));
            Assert.That(_state.GetStaleAfter(MissionGroup.Suit), Is.EqualTo(Seconds(8)));
            Assert.That(_state.GetStaleAfter(MissionGroup.Error), Is.EqualTo(Seconds(8)));
            Assert.That(_state.GetStaleAfter(MissionGroup.Eva), Is.EqualTo(Seconds(8)));
        }

        // ---- storing ----

        [Test]
        public void Apply_StoresValueSourceAndAge()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);

            Assert.That(_state.Uia, Is.SameAs(UiaOff));
            Assert.That(_state.HasData(MissionGroup.Uia), Is.True);
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(11.5)), Is.EqualTo(Seconds(1.5)));
            Assert.That(_state.HasData(MissionGroup.Dcu), Is.False);
        }

        [Test]
        public void Apply_StoresEachGroupSeparately()
        {
            ErrorState error = new ErrorState(true, false, false, false);
            EvaState eva = new EvaState(true, 12);
            SuitState suit = Suit(1432);

            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Apply(DcuDefault, MissionSource.Backend, Seconds(2), TimeSpan.Zero);
            _state.Apply(suit, MissionSource.Mock, Seconds(3), TimeSpan.Zero);
            _state.Apply(error, MissionSource.Backend, Seconds(4), TimeSpan.Zero);
            _state.Apply(eva, MissionSource.Backend, Seconds(5), TimeSpan.Zero);

            Assert.That(_state.Uia, Is.SameAs(UiaOff));
            Assert.That(_state.Dcu, Is.SameAs(DcuDefault));
            Assert.That(_state.Suit, Is.SameAs(suit));
            Assert.That(_state.Error, Is.SameAs(error));
            Assert.That(_state.Eva, Is.SameAs(eva));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.SourceOf(MissionGroup.Dcu), Is.EqualTo(MissionSource.Backend));
            Assert.That(_state.SourceOf(MissionGroup.Suit), Is.EqualTo(MissionSource.Mock));
            Assert.That(_changed, Is.EqualTo(new[]
            {
                MissionGroup.Uia, MissionGroup.Dcu, MissionGroup.Suit, MissionGroup.Error, MissionGroup.Eva
            }));
        }

        [Test]
        public void Age_IncludesTheAgeTheSampleArrivedWith()
        {
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10), Seconds(0.35));

            Assert.That(_state.Age(MissionGroup.Uia, Seconds(10)), Is.EqualTo(Seconds(0.35)));
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(12)), Is.EqualTo(Seconds(2.35)));
        }

        [Test]
        public void Apply_NegativeAgeCountsAsZero()
        {
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10), Seconds(-5));

            Assert.That(_state.Age(MissionGroup.Uia, Seconds(10)), Is.EqualTo(TimeSpan.Zero));
        }

        [Test]
        public void Apply_NullSampleIsIgnored()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply((UiaState)null, MissionSource.Backend, Seconds(2), TimeSpan.Zero);
            _state.Apply((DcuState)null, MissionSource.Backend, Seconds(2), TimeSpan.Zero);
            _state.Apply((SuitState)null, MissionSource.Backend, Seconds(2), TimeSpan.Zero);
            _state.Apply((ErrorState)null, MissionSource.Backend, Seconds(2), TimeSpan.Zero);
            _state.Apply((EvaState)null, MissionSource.Backend, Seconds(2), TimeSpan.Zero);

            Assert.That(_state.Uia, Is.SameAs(UiaOff));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.HasData(MissionGroup.Dcu), Is.False);
            Assert.That(_state.HasData(MissionGroup.Suit), Is.False);
            Assert.That(_state.HasData(MissionGroup.Error), Is.False);
            Assert.That(_state.HasData(MissionGroup.Eva), Is.False);
            Assert.That(_changed, Is.Empty);
        }

        // ---- freshest wins ----

        [Test]
        public void Apply_OlderMeasurementFromAnotherSourceIsIgnored()
        {
            // TSS direct: measured at 9.8. Backend: arrives later (10.0) but was measured at 9.5.
            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(9.8), TimeSpan.Zero);
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10.0), Seconds(0.5));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(10.0)), Is.EqualTo(Seconds(0.2)));
        }

        [Test]
        public void Apply_NewerMeasurementFromAnotherSourceReplaces()
        {
            // Backend: measured at 9.5. TSS direct: measured at 9.8.
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10.0), Seconds(0.5));
            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(9.8), TimeSpan.Zero);

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
        }

        [Test]
        public void Apply_BackendWinsWhenItsSampleIsFresher()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10.0), TimeSpan.Zero);
            _state.Apply(UiaPowerOn, MissionSource.Backend, Seconds(10.6), Seconds(0.35));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
        }

        [Test]
        public void Apply_EqualMeasurementTime_LaterArrivalReplaces()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10.0), TimeSpan.Zero);
            _state.Apply(UiaPowerOn, MissionSource.Backend, Seconds(10.5), Seconds(0.5));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
        }

        [Test]
        public void Apply_ASlowerSourceTakesOverWhenTheFasterOneStops()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10.0), TimeSpan.Zero);
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10.2), Seconds(0.9));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));

            _state.Apply(UiaPowerOn, MissionSource.Backend, Seconds(11.4), Seconds(0.9));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
        }

        [Test]
        public void Apply_AStoredSampleDatedAfterTheNextArrival_GivesWay()
        {
            // A source stamped its sample with another clock: it claims to be from 1000 s.
            // The next sample, stamped correctly at 10 s, must not be shut out until then.
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(1000), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(10), Seconds(0.1));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(10)), Is.EqualTo(Seconds(0.1)));
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(10)), Is.False);
            Assert.That(_changed, Is.EqualTo(new[] { MissionGroup.Uia }));
        }

        [Test]
        public void Apply_AStoredSampleDatedExactlyAtTheNextArrival_StillWinsOverAnOlderOne()
        {
            // Stored: measured at 10.0. Incoming: arrives at 10.0 but was measured at 9.5.
            // The stored sample is not from the future, so the fresher one stays.
            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);

            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10), Seconds(0.5));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.TssDirect));
        }

        [Test]
        public void Apply_FreshnessIsJudgedPerGroup()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);

            _state.Apply(DcuDefault, MissionSource.Backend, Seconds(5), TimeSpan.Zero);

            Assert.That(_state.Dcu, Is.EqualTo(DcuDefault));
        }

        // ---- Changed ----

        [Test]
        public void Changed_IsRaisedForTheFirstSample()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);

            Assert.That(_changed, Is.EqualTo(new[] { MissionGroup.Uia }));
        }

        [Test]
        public void Changed_IsNotRaisedForAnIdenticalSample()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            UiaState sameValues = new UiaState(
                OnOff.Off, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OpenClosed.Closed, OnOff.Off);
            _state.Apply(sameValues, MissionSource.TssDirect, Seconds(2.2), TimeSpan.Zero);

            Assert.That(_changed, Is.Empty);
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(2.2)), Is.EqualTo(TimeSpan.Zero), "the age is still refreshed");
        }

        [Test]
        public void Changed_IsNotRaisedWhenOnlyTheSourceChanges()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply(UiaOff, MissionSource.Backend, Seconds(2), TimeSpan.Zero);

            Assert.That(_changed, Is.Empty);
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
        }

        [Test]
        public void Changed_IsRaisedWhenAValueChanges()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(2), TimeSpan.Zero);

            Assert.That(_changed, Is.EqualTo(new[] { MissionGroup.Uia }));
        }

        [Test]
        public void Changed_IsNotRaisedForAnIgnoredOlderSample()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply(UiaPowerOn, MissionSource.Backend, Seconds(10.1), Seconds(2));

            Assert.That(_changed, Is.Empty);
        }

        [Test]
        public void Changed_FollowsValueEqualityInEveryGroup()
        {
            _state.Apply(DcuDefault, MissionSource.Mock, Seconds(1), TimeSpan.Zero);
            _state.Apply(Suit(1432), MissionSource.Mock, Seconds(1), TimeSpan.Zero);
            _state.Apply(new ErrorState(false, false, false, false), MissionSource.Mock, Seconds(1), TimeSpan.Zero);
            _state.Apply(new EvaState(true, 10), MissionSource.Mock, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            _state.Apply(new DcuState(BatterySource.Unknown, PriSec.Pri, ChannelAB.A, PriSec.Pri, OpenClosed.Closed, ChannelAB.A),
                MissionSource.Mock, Seconds(2), TimeSpan.Zero);
            _state.Apply(Suit(1432), MissionSource.Mock, Seconds(2), TimeSpan.Zero);
            _state.Apply(new ErrorState(false, false, false, false), MissionSource.Mock, Seconds(2), TimeSpan.Zero);
            _state.Apply(new EvaState(true, 10), MissionSource.Mock, Seconds(2), TimeSpan.Zero);
            Assert.That(_changed, Is.Empty);

            _state.Apply(new DcuState(BatterySource.Unknown, PriSec.Sec, ChannelAB.A, PriSec.Pri, OpenClosed.Closed, ChannelAB.A),
                MissionSource.Mock, Seconds(3), TimeSpan.Zero);
            _state.Apply(Suit(1431), MissionSource.Mock, Seconds(3), TimeSpan.Zero);
            _state.Apply(new ErrorState(false, true, false, false), MissionSource.Mock, Seconds(3), TimeSpan.Zero);
            _state.Apply(new EvaState(true, 11), MissionSource.Mock, Seconds(3), TimeSpan.Zero);
            Assert.That(_changed, Is.EqualTo(new[]
            {
                MissionGroup.Dcu, MissionGroup.Suit, MissionGroup.Error, MissionGroup.Eva
            }));
        }

        // ---- staleness ----

        [Test]
        public void IsStale_OnlyBeyondTheLimit()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(10)), Is.False);
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(14)), Is.False, "exactly 4 s old is not stale");
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(14.001)), Is.True);
        }

        [Test]
        public void IsStale_CountsTheAgeTheSampleArrivedWith()
        {
            _state.Apply(UiaOff, MissionSource.Backend, Seconds(10), Seconds(3));

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(11)), Is.False);
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(11.5)), Is.True);
        }

        [Test]
        public void IsStale_ASampleDatedAfterNow_IsStale_NotFresh()
        {
            // A source stamped its sample with another clock. It must read as unknown, not
            // as a fresh value, until the clock passes it.
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(1000), TimeSpan.Zero);
            FieldValue power;

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(10)), Is.True);
            Assert.That(_state.Age(MissionGroup.Uia, Seconds(10)), Is.EqualTo(Seconds(-990)));
            Assert.That(_state.TryGetField("uia.emu_power", Seconds(10), out power), Is.True);
            Assert.That(power.IsKnown, Is.False);

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(1000)), Is.False);
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(1004.1)), Is.True);
        }

        [Test]
        public void Tick_ASampleDatedAfterNow_IsNotReportedFresh()
        {
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(1000), TimeSpan.Zero);

            _state.Tick(Seconds(10));

            Assert.That(_staleEvents, Is.Empty);
        }

        [Test]
        public void IsStale_UsesEachGroupsOwnLimit()
        {
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(0), TimeSpan.Zero);
            _state.Apply(Suit(1), MissionSource.Mock, Seconds(0), TimeSpan.Zero);

            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(6)), Is.True);
            Assert.That(_state.IsStale(MissionGroup.Suit, Seconds(6)), Is.False);
            Assert.That(_state.IsStale(MissionGroup.Suit, Seconds(8.5)), Is.True);
        }

        [Test]
        public void SetStaleAfter_ChangesTheLimitOfOneGroup()
        {
            _state.SetStaleAfter(MissionGroup.Uia, Seconds(1));
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(0), TimeSpan.Zero);
            _state.Apply(DcuDefault, MissionSource.Mock, Seconds(0), TimeSpan.Zero);

            Assert.That(_state.GetStaleAfter(MissionGroup.Uia), Is.EqualTo(Seconds(1)));
            Assert.That(_state.IsStale(MissionGroup.Uia, Seconds(2)), Is.True);
            Assert.That(_state.IsStale(MissionGroup.Dcu, Seconds(2)), Is.False);
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        public void SetStaleAfter_RejectsZeroAndNegative(double seconds)
        {
            Assert.That(() => _state.SetStaleAfter(MissionGroup.Uia, Seconds(seconds)),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_state.GetStaleAfter(MissionGroup.Uia), Is.EqualTo(Seconds(4)));
        }

        [Test]
        public void StaleChanged_IsRaisedFromTick_NotFromApply()
        {
            _state.Tick(Seconds(0));
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            Assert.That(_staleEvents, Is.Empty);

            _state.Tick(Seconds(1));

            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia fresh" }));
        }

        [Test]
        public void StaleChanged_IsRaisedOncePerCrossing()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Tick(Seconds(1));
            _state.Tick(Seconds(2));
            _state.Tick(Seconds(5));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia fresh" }));

            _state.Tick(Seconds(5.1));
            _state.Tick(Seconds(6));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia fresh", "Uia stale" }));

            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(7), TimeSpan.Zero);
            _state.Tick(Seconds(7));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia fresh", "Uia stale", "Uia fresh" }));
        }

        [Test]
        public void StaleChanged_ReportsEachGroupOnItsOwn()
        {
            _state.Apply(UiaOff, MissionSource.Mock, Seconds(0), TimeSpan.Zero);
            _state.Apply(Suit(1), MissionSource.Mock, Seconds(0), TimeSpan.Zero);
            _state.Tick(Seconds(0));
            _staleEvents.Clear();

            _state.Tick(Seconds(5));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia stale" }));

            _state.Tick(Seconds(9));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia stale", "Suit stale" }));
        }

        [Test]
        public void StaleChanged_IsNotRaisedForGroupsThatNeverHadData()
        {
            _state.Tick(Seconds(0));
            _state.Tick(Seconds(100));

            Assert.That(_staleEvents, Is.Empty);
        }

        // ---- Clear ----

        [Test]
        public void Clear_ForgetsEverySample()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Apply(DcuDefault, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Apply(Suit(1432), MissionSource.Backend, Seconds(1), TimeSpan.Zero);
            _state.Apply(new ErrorState(true, false, false, false), MissionSource.Backend, Seconds(1), TimeSpan.Zero);
            _state.Apply(new EvaState(true, 12), MissionSource.Backend, Seconds(1), TimeSpan.Zero);

            _state.Clear();

            foreach (MissionGroup group in Enum.GetValues(typeof(MissionGroup)))
            {
                Assert.That(_state.HasData(group), Is.False, group.ToString());
                Assert.That(_state.SourceOf(group), Is.Null, group.ToString());
                Assert.That(_state.Age(group, Seconds(1)), Is.Null, group.ToString());
                Assert.That(_state.IsStale(group, Seconds(1)), Is.True, group.ToString());
            }
            Assert.That(_state.Uia, Is.Null);
            Assert.That(_state.Dcu, Is.Null);
            Assert.That(_state.Suit, Is.Null);
            Assert.That(_state.Error, Is.Null);
            Assert.That(_state.Eva, Is.Null);
            FieldValue power;
            Assert.That(_state.TryGetField("uia.emu_power", Seconds(1), out power), Is.True);
            Assert.That(power.IsKnown, Is.False);
        }

        [Test]
        public void Clear_RaisesChangedForEachGroupThatHadAValue()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Apply(Suit(1432), MissionSource.Backend, Seconds(1), TimeSpan.Zero);
            _changed.Clear();

            _state.Clear();

            Assert.That(_changed, Is.EqualTo(new[] { MissionGroup.Uia, MissionGroup.Suit }));
        }

        [Test]
        public void Clear_RaisesStaleChangedOnlyWhereTheStaleFlagChanges()
        {
            // At 5 s the UIA sample is fresh and the DCU sample has been reported stale.
            _state.Apply(DcuDefault, MissionSource.TssDirect, Seconds(0), TimeSpan.Zero);
            _state.Tick(Seconds(0));
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(5), TimeSpan.Zero);
            _state.Tick(Seconds(5));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Dcu fresh", "Uia fresh", "Dcu stale" }));
            _staleEvents.Clear();

            _state.Clear();
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia stale" }));

            _state.Tick(Seconds(5));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia stale" }), "Tick does not report it a second time");
        }

        [Test]
        public void Clear_OnAnEmptyStore_RaisesNothing()
        {
            _state.Clear();

            Assert.That(_changed, Is.Empty);
            Assert.That(_staleEvents, Is.Empty);
        }

        [Test]
        public void Clear_TheNextSampleIsStoredAndReportedFresh_EvenIfMeasuredBeforeTheForgottenOne()
        {
            _state.Apply(UiaPowerOn, MissionSource.TssDirect, Seconds(10), TimeSpan.Zero);
            _state.Tick(Seconds(10));
            _state.Clear();
            _changed.Clear();
            _staleEvents.Clear();

            _state.Apply(UiaPowerOn, MissionSource.Backend, Seconds(10.5), Seconds(1));
            _state.Tick(Seconds(10.5));

            Assert.That(_state.Uia, Is.EqualTo(UiaPowerOn));
            Assert.That(_state.SourceOf(MissionGroup.Uia), Is.EqualTo(MissionSource.Backend));
            Assert.That(_changed, Is.EqualTo(new[] { MissionGroup.Uia }));
            Assert.That(_staleEvents, Is.EqualTo(new[] { "Uia fresh" }));
        }

        [Test]
        public void Clear_KeepsTheStaleLimits()
        {
            _state.SetStaleAfter(MissionGroup.Uia, Seconds(1));

            _state.Clear();

            Assert.That(_state.GetStaleAfter(MissionGroup.Uia), Is.EqualTo(Seconds(1)));
        }

        [Test]
        public void Clear_WhenAHandlerThrows_TheStoreIsStillEmpty()
        {
            _state.Apply(UiaOff, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Apply(DcuDefault, MissionSource.TssDirect, Seconds(1), TimeSpan.Zero);
            _state.Changed += group => { throw new InvalidOperationException("handler fault"); };

            Assert.That(() => _state.Clear(), Throws.InvalidOperationException);

            Assert.That(_state.HasData(MissionGroup.Uia), Is.False);
            Assert.That(_state.HasData(MissionGroup.Dcu), Is.False);
        }

        [Test]
        public void UndefinedGroup_IsRejected()
        {
            MissionGroup undefined = (MissionGroup)9;

            Assert.That(() => _state.HasData(undefined), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _state.IsStale(undefined, Seconds(0)), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _state.Age(undefined, Seconds(0)), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _state.SourceOf(undefined), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _state.GetStaleAfter(undefined), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _state.SetStaleAfter(undefined, Seconds(1)), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }
}
