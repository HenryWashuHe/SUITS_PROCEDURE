using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Suits.Core.Mission
{
    /// <summary>
    /// Suit telemetry as a read-only map from field name to number. The names are the keys of
    /// the "telemetry" section of TSS's EVA.json except eva_elapsed_time, for example
    /// "oxy_pri_pressure" (psi) or "heart_rate" (bpm); units are those of the headset-backend
    /// contract, section 4.2. A source may send only some of the fields. Immutable; two
    /// instances with the same names and numbers are equal.
    /// Compare with Equals: the == and != operators compare references, not values.
    /// </summary>
    public sealed class SuitState : IEquatable<SuitState>
    {
        private readonly Dictionary<string, double> _values;

        /// <summary>
        /// Creates a suit state from a copy of the given values.
        /// </summary>
        /// <param name="values">Field names and their numbers. Later changes to it do not affect this object.</param>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public SuitState(IEnumerable<KeyValuePair<string, double>> values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }
            _values = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, double> pair in values)
            {
                _values[pair.Key] = pair.Value;
            }
            Values = new ReadOnlyDictionary<string, double>(_values);
        }

        /// <summary>The numbers by field name. The field "suit.NAME" reads the entry NAME.</summary>
        public IReadOnlyDictionary<string, double> Values { get; }

        /// <summary>
        /// Compares the two maps.
        /// </summary>
        /// <param name="other">The state to compare with. Null is never equal.</param>
        /// <returns>True when both hold the same names with the same numbers.</returns>
        public bool Equals(SuitState other)
        {
            if (other == null || _values.Count != other._values.Count)
            {
                return false;
            }
            foreach (KeyValuePair<string, double> pair in _values)
            {
                double otherValue;
                if (!other._values.TryGetValue(pair.Key, out otherValue) || !pair.Value.Equals(otherValue))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Compares the two maps when the other object is a <see cref="SuitState"/>.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when it is a suit state with the same names and numbers.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as SuitState);
        }

        /// <summary>
        /// Hash code consistent with <see cref="Equals(SuitState)"/>.
        /// </summary>
        /// <returns>A hash that does not depend on the order of the entries.</returns>
        public override int GetHashCode()
        {
            int hash = _values.Count;
            foreach (KeyValuePair<string, double> pair in _values)
            {
                hash ^= pair.Key.GetHashCode() ^ pair.Value.GetHashCode();
            }
            return hash;
        }
    }
}
