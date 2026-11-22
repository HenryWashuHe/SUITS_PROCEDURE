using System;

namespace Suits.Core.Mission
{
    /// <summary>
    /// EVA status. Immutable; two instances with the same values are equal.
    /// Compare with Equals: the == and != operators compare references, not values.
    /// </summary>
    public sealed class EvaState : IEquatable<EvaState>
    {
        /// <summary>
        /// Creates an EVA state.
        /// </summary>
        /// <param name="started">Whether the EVA has been started in TSS.</param>
        /// <param name="elapsedSeconds">Seconds since the EVA started, on the source's own clock.</param>
        public EvaState(bool started, double elapsedSeconds)
        {
            Started = started;
            ElapsedSeconds = elapsedSeconds;
        }

        /// <summary>
        /// True once the EVA has been started in TSS. Until then suit telemetry holds
        /// placeholders (many read 0), so nothing should alarm on it. Field "eva.started".
        /// </summary>
        public bool Started { get; }

        /// <summary>
        /// Seconds since <see cref="Started"/> turned true, counted by the source's own clock.
        /// It is not TSS's eva_elapsed_time, which counts simulation ticks. Field "eva.elapsed_s".
        /// </summary>
        public double ElapsedSeconds { get; }

        /// <summary>
        /// Compares both values.
        /// </summary>
        /// <param name="other">The state to compare with. Null is never equal.</param>
        /// <returns>True when the started flag and the elapsed seconds are the same.</returns>
        public bool Equals(EvaState other)
        {
            return other != null && Started == other.Started && ElapsedSeconds.Equals(other.ElapsedSeconds);
        }

        /// <summary>
        /// Compares both values when the other object is an <see cref="EvaState"/>.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when it is an EVA state with the same values.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as EvaState);
        }

        /// <summary>
        /// Hash code consistent with <see cref="Equals(EvaState)"/>.
        /// </summary>
        /// <returns>A hash of both values.</returns>
        public override int GetHashCode()
        {
            return (ElapsedSeconds.GetHashCode() * 397) ^ (Started ? 1 : 0);
        }
    }
}
