using System;

namespace Suits.Core.Mission
{
    /// <summary>
    /// The store of normalized mission state: for each group, the freshest sample from any
    /// source, with where it came from and how old it is. Nothing above this class sees TSS
    /// bytes.
    /// <para>
    /// Not thread-safe, by design: call every member on the main thread. Events are raised
    /// on the calling thread.
    /// </para>
    /// <para>
    /// Time: the store has no clock. All times are values of one steady clock (for example
    /// time since app start) passed in by the caller.
    /// </para>
    /// </summary>
    public sealed class MissionState
    {
        private const int GroupCount = 5;

        private readonly Slot[] _slots = new Slot[GroupCount];

        /// <summary>
        /// Creates an empty store. Every group starts without data, which counts as stale.
        /// Stale limits start at 4 s for Uia and Dcu and 8 s for Suit, Error and Eva.
        /// </summary>
        public MissionState()
        {
            _slots[(int)MissionGroup.Uia] = new Slot(TimeSpan.FromSeconds(4));
            _slots[(int)MissionGroup.Dcu] = new Slot(TimeSpan.FromSeconds(4));
            _slots[(int)MissionGroup.Suit] = new Slot(TimeSpan.FromSeconds(8));
            _slots[(int)MissionGroup.Error] = new Slot(TimeSpan.FromSeconds(8));
            _slots[(int)MissionGroup.Eva] = new Slot(TimeSpan.FromSeconds(8));
        }

        /// <summary>
        /// Raised when the stored value of a group changes, including its first sample and
        /// its removal by <see cref="Clear"/>. Not raised for a sample that repeats the
        /// stored value, nor when only the source or the age changes.
        /// </summary>
        public event Action<MissionGroup> Changed;

        /// <summary>
        /// Raised from <see cref="Tick"/> when a group becomes stale (true) or fresh again
        /// (false). A group without data counts as stale, so its first sample reports false.
        /// <see cref="Clear"/> raises it with true for each group that was last reported fresh.
        /// </summary>
        public event Action<MissionGroup, bool> StaleChanged;

        /// <summary>The newest UIA switch positions, or null when none have arrived. May be stale.</summary>
        public UiaState Uia
        {
            get { return (UiaState)_slots[(int)MissionGroup.Uia].Value; }
        }

        /// <summary>The newest DCU switch positions, or null when none have arrived. May be stale.</summary>
        public DcuState Dcu
        {
            get { return (DcuState)_slots[(int)MissionGroup.Dcu].Value; }
        }

        /// <summary>The newest suit telemetry, or null when none has arrived. May be stale.</summary>
        public SuitState Suit
        {
            get { return (SuitState)_slots[(int)MissionGroup.Suit].Value; }
        }

        /// <summary>The newest error flags, or null when none have arrived. May be stale.</summary>
        public ErrorState Error
        {
            get { return (ErrorState)_slots[(int)MissionGroup.Error].Value; }
        }

        /// <summary>The newest EVA status, or null when none has arrived. May be stale.</summary>
        public EvaState Eva
        {
            get { return (EvaState)_slots[(int)MissionGroup.Eva].Value; }
        }

        /// <summary>
        /// Offers a UIA sample. It is stored when it was measured no earlier than the stored
        /// one, where measured time is <paramref name="receivedAt"/> minus <paramref name="age"/>;
        /// an older sample is ignored. So with two sources, the fresher one wins.
        /// One exception: a stored sample measured after <paramref name="receivedAt"/> claims
        /// to come from the future, so it cannot be trusted and the new sample replaces it.
        /// </summary>
        /// <param name="state">The sample. Null means the source has nothing for this group and is ignored.</param>
        /// <param name="source">Where the sample came from.</param>
        /// <param name="receivedAt">When it arrived here.</param>
        /// <param name="age">How old it already was on arrival: zero from TSS directly, age_ms from the laptop. A negative age counts as zero.</param>
        public void Apply(UiaState state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            Store(MissionGroup.Uia, state, source, receivedAt, age);
        }

        /// <summary>
        /// Offers a DCU sample, under the same rules as the UIA overload.
        /// </summary>
        /// <param name="state">The sample. Null means the source has nothing for this group and is ignored.</param>
        /// <param name="source">Where the sample came from.</param>
        /// <param name="receivedAt">When it arrived here.</param>
        /// <param name="age">How old it already was on arrival. A negative age counts as zero.</param>
        public void Apply(DcuState state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            Store(MissionGroup.Dcu, state, source, receivedAt, age);
        }

        /// <summary>
        /// Offers a suit telemetry sample, under the same rules as the UIA overload.
        /// </summary>
        /// <param name="state">The sample. Null means the source has nothing for this group and is ignored.</param>
        /// <param name="source">Where the sample came from.</param>
        /// <param name="receivedAt">When it arrived here.</param>
        /// <param name="age">How old it already was on arrival. A negative age counts as zero.</param>
        public void Apply(SuitState state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            Store(MissionGroup.Suit, state, source, receivedAt, age);
        }

        /// <summary>
        /// Offers an error flags sample, under the same rules as the UIA overload.
        /// </summary>
        /// <param name="state">The sample. Null means the source has nothing for this group and is ignored.</param>
        /// <param name="source">Where the sample came from.</param>
        /// <param name="receivedAt">When it arrived here.</param>
        /// <param name="age">How old it already was on arrival. A negative age counts as zero.</param>
        public void Apply(ErrorState state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            Store(MissionGroup.Error, state, source, receivedAt, age);
        }

        /// <summary>
        /// Offers an EVA status sample, under the same rules as the UIA overload.
        /// </summary>
        /// <param name="state">The sample. Null means the source has nothing for this group and is ignored.</param>
        /// <param name="source">Where the sample came from.</param>
        /// <param name="receivedAt">When it arrived here.</param>
        /// <param name="age">How old it already was on arrival. A negative age counts as zero.</param>
        public void Apply(EvaState state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            Store(MissionGroup.Eva, state, source, receivedAt, age);
        }

        /// <summary>
        /// Tells whether a group has ever received a sample.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <returns>True when the group holds a value, fresh or stale.</returns>
        public bool HasData(MissionGroup group)
        {
            return SlotOf(group).Value != null;
        }

        /// <summary>
        /// Tells where a group's stored sample came from.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <returns>The source of the stored sample, or null when the group has no data.</returns>
        public MissionSource? SourceOf(MissionGroup group)
        {
            Slot slot = SlotOf(group);
            return slot.Value == null ? (MissionSource?)null : slot.Source;
        }

        /// <summary>
        /// Tells how old a group's stored sample is: time since it was measured, which
        /// includes the age it arrived with.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <param name="now">The current time.</param>
        /// <returns>
        /// The age, or null when the group has no data. Negative when the sample is dated
        /// after <paramref name="now"/>, which <see cref="IsStale"/> treats as stale.
        /// </returns>
        public TimeSpan? Age(MissionGroup group, TimeSpan now)
        {
            Slot slot = SlotOf(group);
            return slot.Value == null ? (TimeSpan?)null : now - slot.MeasuredAt;
        }

        /// <summary>
        /// Tells whether a group must not be relied on: it has no data, its sample is older
        /// than the group's stale limit, or its sample is dated after <paramref name="now"/>.
        /// The last case means that two callers use different clocks; the sample cannot be
        /// trusted, so the group reads as stale rather than as fresh.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <param name="now">The current time.</param>
        /// <returns>True when the group has no data, or its age is negative or greater than <see cref="GetStaleAfter"/>.</returns>
        public bool IsStale(MissionGroup group, TimeSpan now)
        {
            Slot slot = SlotOf(group);
            if (slot.Value == null)
            {
                return true;
            }
            TimeSpan age = now - slot.MeasuredAt;
            return age < TimeSpan.Zero || age > slot.StaleAfter;
        }

        /// <summary>
        /// Reads a group's stale limit.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <returns>The age beyond which the group is stale.</returns>
        public TimeSpan GetStaleAfter(MissionGroup group)
        {
            return SlotOf(group).StaleAfter;
        }

        /// <summary>
        /// Sets a group's stale limit.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <param name="staleAfter">The age beyond which the group is stale. Greater than zero.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="staleAfter"/> is zero or negative.</exception>
        public void SetStaleAfter(MissionGroup group, TimeSpan staleAfter)
        {
            if (staleAfter <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(staleAfter), "The limit must be greater than zero.");
            }
            SlotOf(group).StaleAfter = staleAfter;
        }

        /// <summary>
        /// Forgets every stored sample, so that every group is without data again. Call it
        /// when the app resumes after a suspension: nothing from before may be shown as
        /// current. Raises <see cref="Changed"/> for each group that had a value and
        /// <see cref="StaleChanged"/> (true) for each group that was last reported fresh.
        /// Stale limits are kept.
        /// </summary>
        public void Clear()
        {
            // Forget everything before raising any event, so that the store is empty even
            // when a handler throws.
            bool[] hadValue = new bool[GroupCount];
            for (int i = 0; i < GroupCount; i++)
            {
                hadValue[i] = _slots[i].Value != null;
                _slots[i].Value = null;
            }
            for (int i = 0; i < GroupCount; i++)
            {
                if (!hadValue[i])
                {
                    continue;
                }
                MissionGroup group = (MissionGroup)i;
                Action<MissionGroup> changed = Changed;
                if (changed != null)
                {
                    changed(group);
                }
                if (!_slots[i].ReportedStale)
                {
                    _slots[i].ReportedStale = true;
                    Action<MissionGroup, bool> staleChanged = StaleChanged;
                    if (staleChanged != null)
                    {
                        staleChanged(group, true);
                    }
                }
            }
        }

        /// <summary>
        /// Checks every group against its stale limit and raises <see cref="StaleChanged"/>
        /// for each one that crossed it since the last call. Call it every frame.
        /// </summary>
        /// <param name="now">The current time.</param>
        public void Tick(TimeSpan now)
        {
            for (int i = 0; i < GroupCount; i++)
            {
                MissionGroup group = (MissionGroup)i;
                bool stale = IsStale(group, now);
                if (stale == _slots[i].ReportedStale)
                {
                    continue;
                }
                _slots[i].ReportedStale = stale;
                Action<MissionGroup, bool> handler = StaleChanged;
                if (handler != null)
                {
                    handler(group, stale);
                }
            }
        }

        /// <summary>
        /// Reads one field by its path in the normalized mission state, as procedure
        /// definitions name them. Paths: "uia.emu_power", "uia.water_supply", "uia.water_waste",
        /// "uia.o2_supply", "uia.o2_vent", "uia.depress_pump"; "dcu.batt", "dcu.oxy", "dcu.comm",
        /// "dcu.fan", "dcu.pump", "dcu.co2" (all text); "suit.NAME" for any telemetry name
        /// (number); "error.fan_error", "error.oxy_error", "error.power_error",
        /// "error.scrubber_error" (flag); "eva.started" (flag); "eva.elapsed_s" (number).
        /// </summary>
        /// <param name="path">The field path. Case-sensitive.</param>
        /// <param name="now">The current time, used to judge staleness.</param>
        /// <param name="value">
        /// The field. Its IsKnown is false when the group has no data or is stale, when a
        /// switch is Unknown, or when the latest suit sample lacks the name.
        /// </param>
        /// <returns>
        /// False when the path names no field. Any "suit.NAME" is accepted, because the set of
        /// suit fields depends on the source; a misspelt name is therefore never known.
        /// </returns>
        public bool TryGetField(string path, TimeSpan now, out FieldValue value)
        {
            // One switch over the whole path, so that reading a fixed field allocates nothing:
            // the procedure engine reads fields every frame.
            UiaState uia = Uia ?? UiaState.Unknown;
            DcuState dcu = Dcu ?? DcuState.Unknown;
            ErrorState error = Error;
            EvaState eva = Eva;
            switch (path)
            {
                case "uia.emu_power": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.EmuPower)); return true;
                case "uia.water_supply": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.WaterSupply)); return true;
                case "uia.water_waste": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.WaterWaste)); return true;
                case "uia.o2_supply": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.O2Supply)); return true;
                case "uia.o2_vent": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.O2Vent)); return true;
                case "uia.depress_pump": value = Switch(MissionGroup.Uia, now, SwitchText.Of(uia.DepressPump)); return true;
                case "dcu.batt": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Batt)); return true;
                case "dcu.oxy": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Oxy)); return true;
                case "dcu.comm": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Comm)); return true;
                case "dcu.fan": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Fan)); return true;
                case "dcu.pump": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Pump)); return true;
                case "dcu.co2": value = Switch(MissionGroup.Dcu, now, SwitchText.Of(dcu.Co2)); return true;
                case "error.fan_error": value = Flag(MissionGroup.Error, now, error != null && error.FanError); return true;
                case "error.oxy_error": value = Flag(MissionGroup.Error, now, error != null && error.OxyError); return true;
                case "error.power_error": value = Flag(MissionGroup.Error, now, error != null && error.PowerError); return true;
                case "error.scrubber_error": value = Flag(MissionGroup.Error, now, error != null && error.ScrubberError); return true;
                case "eva.started": value = Flag(MissionGroup.Eva, now, eva != null && eva.Started); return true;
                case "eva.elapsed_s":
                    value = FieldValue.OfNumber(eva != null ? eva.ElapsedSeconds : double.NaN, !IsStale(MissionGroup.Eva, now));
                    return true;
                default: return TryGetSuitField(path, now, out value);
            }
        }

        private bool TryGetSuitField(string path, TimeSpan now, out FieldValue value)
        {
            const string prefix = "suit.";
            if (path == null || path.Length <= prefix.Length || !path.StartsWith(prefix, StringComparison.Ordinal))
            {
                value = default(FieldValue);
                return false;
            }
            SuitState suit = Suit;
            double number;
            if (suit != null && suit.Values.TryGetValue(path.Substring(prefix.Length), out number))
            {
                value = FieldValue.OfNumber(number, !IsStale(MissionGroup.Suit, now));
            }
            else
            {
                value = FieldValue.OfNumber(double.NaN, false);
            }
            return true;
        }

        private FieldValue Switch(MissionGroup group, TimeSpan now, string text)
        {
            return FieldValue.OfText(text, text != FieldValue.UnknownText && !IsStale(group, now));
        }

        private FieldValue Flag(MissionGroup group, TimeSpan now, bool flag)
        {
            return FieldValue.OfBool(flag, !IsStale(group, now));
        }

        private void Store(MissionGroup group, object state, MissionSource source, TimeSpan receivedAt, TimeSpan age)
        {
            if (state == null)
            {
                return;
            }
            Slot slot = SlotOf(group);
            TimeSpan measuredAt = receivedAt - (age < TimeSpan.Zero ? TimeSpan.Zero : age);
            // The fresher sample wins, unless the stored one is dated after this arrival:
            // then it was stamped with another clock and must not shut out later samples.
            bool storedIsFromTheFuture = slot.MeasuredAt > receivedAt;
            if (slot.Value != null && measuredAt < slot.MeasuredAt && !storedIsFromTheFuture)
            {
                return;
            }
            bool valueChanged = !state.Equals(slot.Value);
            slot.Value = state;
            slot.Source = source;
            slot.MeasuredAt = measuredAt;
            if (valueChanged)
            {
                Action<MissionGroup> handler = Changed;
                if (handler != null)
                {
                    handler(group);
                }
            }
        }

        private Slot SlotOf(MissionGroup group)
        {
            int index = (int)group;
            if (index < 0 || index >= GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(group));
            }
            return _slots[index];
        }

        private sealed class Slot
        {
            public object Value;
            public MissionSource Source;
            public TimeSpan MeasuredAt;
            public TimeSpan StaleAfter;
            public bool ReportedStale = true;

            public Slot(TimeSpan staleAfter)
            {
                StaleAfter = staleAfter;
            }
        }
    }
}
