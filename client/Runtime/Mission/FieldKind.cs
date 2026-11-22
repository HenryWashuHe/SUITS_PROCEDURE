namespace Suits.Core.Mission
{
    /// <summary>
    /// The type of a mission state field, which says which member of <see cref="FieldValue"/> to read.
    /// </summary>
    public enum FieldKind
    {
        /// <summary>A switch position as upper-case text, read from <see cref="FieldValue.Text"/>.</summary>
        Text = 0,

        /// <summary>A number, read from <see cref="FieldValue.Number"/>.</summary>
        Number = 1,

        /// <summary>A flag, read from <see cref="FieldValue.Bool"/>.</summary>
        Bool = 2
    }
}
