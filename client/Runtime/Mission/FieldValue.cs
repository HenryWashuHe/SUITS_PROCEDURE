namespace Suits.Core.Mission
{
    /// <summary>
    /// One field of the mission state as read by path, for example "uia.emu_power".
    /// Check <see cref="IsKnown"/> first: a value that is not known must never satisfy a
    /// condition, whatever it holds.
    /// </summary>
    public readonly struct FieldValue
    {
        /// <summary>The text of a switch whose position cannot be told.</summary>
        public const string UnknownText = "UNKNOWN";

        private FieldValue(FieldKind kind, bool isKnown, string text, double number, bool flag)
        {
            Kind = kind;
            IsKnown = isKnown;
            Text = text;
            Number = number;
            Bool = flag;
        }

        /// <summary>Which of <see cref="Text"/>, <see cref="Number"/> and <see cref="Bool"/> holds the value.</summary>
        public FieldKind Kind { get; }

        /// <summary>
        /// True only when the value can be trusted: the group has data, the data is not stale,
        /// a switch is not Unknown, and a number is finite.
        /// </summary>
        public bool IsKnown { get; }

        /// <summary>
        /// For <see cref="FieldKind.Text"/>: the switch position in upper case, one of ON, OFF,
        /// OPEN, CLOSED, PRI, SEC, A, B, UMB, LOCAL, or UNKNOWN. A stale group still gives its
        /// last position here. Null for other kinds.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// For <see cref="FieldKind.Number"/>: the number. A stale group still gives its last
        /// number; with no data at all it is NaN. 0 for other kinds.
        /// </summary>
        public double Number { get; }

        /// <summary>
        /// For <see cref="FieldKind.Bool"/>: the flag. A stale group still gives its last flag;
        /// with no data at all it is false. False for other kinds.
        /// </summary>
        public bool Bool { get; }

        /// <summary>
        /// Makes a switch value.
        /// </summary>
        /// <param name="text">The position in upper case, or <see cref="UnknownText"/>.</param>
        /// <param name="isKnown">Whether the value can be trusted.</param>
        /// <returns>A value of kind Text.</returns>
        public static FieldValue OfText(string text, bool isKnown)
        {
            return new FieldValue(FieldKind.Text, isKnown, text, 0.0, false);
        }

        /// <summary>
        /// Makes a number value. A NaN or infinite number is never known.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <param name="isKnown">Whether the value can be trusted.</param>
        /// <returns>A value of kind Number.</returns>
        public static FieldValue OfNumber(double number, bool isKnown)
        {
            bool finite = !double.IsNaN(number) && !double.IsInfinity(number);
            return new FieldValue(FieldKind.Number, isKnown && finite, null, number, false);
        }

        /// <summary>
        /// Makes a flag value.
        /// </summary>
        /// <param name="flag">The flag.</param>
        /// <param name="isKnown">Whether the value can be trusted.</param>
        /// <returns>A value of kind Bool.</returns>
        public static FieldValue OfBool(bool flag, bool isKnown)
        {
            return new FieldValue(FieldKind.Bool, isKnown, null, 0.0, flag);
        }
    }
}
