using System;
using Suits.Core.Tss;

namespace Suits.Core.Mission
{
    /// <summary>
    /// Feeds the UIA and DCU telemetry of a <see cref="TssLink"/> into a
    /// <see cref="MissionState"/> as source <see cref="MissionSource.TssDirect"/>, through a
    /// <see cref="SwitchMapper"/>. Samples are applied inside <see cref="TssLink.Tick"/>, on
    /// its thread, with the time of that Tick and an age of <see cref="TssLink.ReceiveWindow"/>:
    /// the link cannot tell when between two Ticks a packet arrived, so the sample counts as
    /// old as it can be. That is about one frame in normal running; after a long gap between
    /// Ticks the backlog is stored as old, and goes stale, instead of passing for fresh.
    /// </summary>
    public sealed class TssMissionFeed : IDisposable
    {
        private readonly TssLink _link;
        private readonly SwitchMapper _mapper;
        private readonly MissionState _state;

        /// <summary>
        /// Starts feeding. The link and the mission state must be ticked with the same clock.
        /// </summary>
        /// <param name="link">The link whose telemetry to follow. Not disposed by the feed.</param>
        /// <param name="mapper">Turns raw switch bytes into positions.</param>
        /// <param name="state">The store that receives the samples.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TssMissionFeed(TssLink link, SwitchMapper mapper, MissionState state)
        {
            if (link == null)
            {
                throw new ArgumentNullException(nameof(link));
            }
            if (mapper == null)
            {
                throw new ArgumentNullException(nameof(mapper));
            }
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            _link = link;
            _mapper = mapper;
            _state = state;
            _link.UiaReceived += OnUia;
            _link.DcuReceived += OnDcu;
        }

        /// <summary>
        /// Stops feeding. What the mission state already holds stays, and goes stale in time.
        /// </summary>
        public void Dispose()
        {
            _link.UiaReceived -= OnUia;
            _link.DcuReceived -= OnDcu;
        }

        private void OnUia(UiaRaw raw)
        {
            _state.Apply(_mapper.MapUia(raw), MissionSource.TssDirect, _link.Now, _link.ReceiveWindow);
        }

        private void OnDcu(DcuRaw raw)
        {
            _state.Apply(_mapper.MapDcu(raw), MissionSource.TssDirect, _link.Now, _link.ReceiveWindow);
        }
    }
}
