using System;

namespace Suits.Core.Mission
{
    /// <summary>
    /// The four suit error flags of TSS's "error" section. Immutable; two instances with the
    /// same flags are equal.
    /// Compare with Equals: the == and != operators compare references, not values.
    /// </summary>
    public sealed class ErrorState : IEquatable<ErrorState>
    {
        /// <summary>
        /// Creates an error state.
        /// </summary>
        /// <param name="fanError">Fan failure.</param>
        /// <param name="oxyError">Oxygen system failure.</param>
        /// <param name="powerError">Power failure.</param>
        /// <param name="scrubberError">CO2 scrubber failure.</param>
        public ErrorState(bool fanError, bool oxyError, bool powerError, bool scrubberError)
        {
            FanError = fanError;
            OxyError = oxyError;
            PowerError = powerError;
            ScrubberError = scrubberError;
        }

        /// <summary>True while TSS reports a fan failure. Field "error.fan_error".</summary>
        public bool FanError { get; }

        /// <summary>True while TSS reports an oxygen system failure. Field "error.oxy_error".</summary>
        public bool OxyError { get; }

        /// <summary>True while TSS reports a power failure. Field "error.power_error".</summary>
        public bool PowerError { get; }

        /// <summary>True while TSS reports a CO2 scrubber failure. Field "error.scrubber_error".</summary>
        public bool ScrubberError { get; }

        /// <summary>
        /// Compares flag by flag.
        /// </summary>
        /// <param name="other">The state to compare with. Null is never equal.</param>
        /// <returns>True when all four flags are the same.</returns>
        public bool Equals(ErrorState other)
        {
            return other != null
                && FanError == other.FanError
                && OxyError == other.OxyError
                && PowerError == other.PowerError
                && ScrubberError == other.ScrubberError;
        }

        /// <summary>
        /// Compares flag by flag when the other object is an <see cref="ErrorState"/>.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when it is an error state with the same four flags.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as ErrorState);
        }

        /// <summary>
        /// Hash code consistent with <see cref="Equals(ErrorState)"/>.
        /// </summary>
        /// <returns>The four flags as bits 0 to 3.</returns>
        public override int GetHashCode()
        {
            return (FanError ? 1 : 0) | (OxyError ? 2 : 0) | (PowerError ? 4 : 0) | (ScrubberError ? 8 : 0);
        }
    }
}
