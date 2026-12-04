# Client API: shared interfaces for headset features

For every subteam that adds a feature to the HoloLens client. A feature reaches mission data, the laptop backend, alerts, voice and speech through the six interfaces below. It opens no socket and calls no MRTK3 class.

- Architecture: [ui-client-design.md](ui-client-design.md). Messages: [headset-backend-contract.md](../backend/headset-backend-contract.md). Kit parts: [ui-kit.md](ui-kit.md).
- Status: names are final at design review. `MissionState` and `TssLink` exist in [`client/`](../../client/README.md); the other classes are to be written.

## 1. The interfaces

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suits.Core.Mission;   // MissionGroup, FieldValue, the group state classes

namespace Suits.Core
{
    public interface IMissionState                      // normalized TSS data (contract 4.2)
    {
        MissionSnapshot Current { get; }                // the five groups as last stored
        event Action<MissionGroup> Changed;             // a group's stored value changed
        event Action<MissionGroup, bool> StaleChanged;  // a group went stale (true) or fresh (false)
        bool TryGetField(string path, TimeSpan now, out FieldValue value);   // "uia.o2_vent", ClientContext.Now
    }

    public interface IBackendLink                       // the WebSocket to the laptop (contract 2 to 4.1)
    {
        BackendLinkState State { get; }
        event Action<BackendLinkState> StateChanged;
        IDisposable Subscribe(string typePrefix, Action<Envelope> handler);  // "nav." gets every nav.* message
        Task<Envelope> Request(string type, object payload);  // for a command that gets a reply
        void Send(string type, object payload);                // no reply expected
    }

    public interface IProcedureSession                  // procedure state and commands (contract 4.3 to 6)
    {
        ProcedureState State { get; }                   // from whichever engine has authority; idle at start
        ProcedureDefinition Definition { get; }         // hash-checked; null while idle or when the hash differs
        StepDefinition CurrentStep { get; }             // instruction, actor, target, watch; null when none
        event Action<ProcedureState> Changed;
        Task<CommandResult> Start(string procedureId);
        Task<CommandResult> Confirm(string stepId);
        Task<CommandResult> Override(string stepId);    // offer only behind HoldToConfirm or ConfirmDialog
        Task<CommandResult> Pause();
        Task<CommandResult> Resume();
        Task<CommandResult> Abort();
    }

    public interface IAlertService                      // cautions and warnings
    {
        IReadOnlyList<Alert> Active { get; }
        event Action Changed;
        void Raise(Alert alert);
        void Clear(string id);
        void Acknowledge(string id);
    }

    public interface IVoiceCommands
    {
        IDisposable Register(string phrase, Action handler);   // a global phrase; dispose to remove the handler
    }

    public interface ISpeechOut
    {
        void Say(string text, SpeechPriority priority);
        void Chime(ChimeKind kind);
        void Stop();
    }
}
```

| Type | Holds |
|---|---|
| `MissionSnapshot` | `Uia`, `Dcu`, `Suit`, `Error`, `Eva` (the `Suits.Core.Mission` state classes, each null until its first sample) and `IsStale(group)` |
| `FieldValue` | `IsKnown`, then `Text`, `Number` or `Bool`. A missing, stale or `UNKNOWN` value is not known and never satisfies a condition. |
| `BackendLinkState` | `Connecting`, `Connected`, `VersionMismatch`. The TSS link has its own `Suits.Core.Tss.LinkState`. |
| `Envelope` | `Type`, `Seq`, `ReplyTo` and `Payload` of one contract message |
| `ProcedureState`, `ProcedureDefinition`, `StepDefinition` | The `procedure.state` payload and the procedure file as plain classes |
| `CommandResult` | `Ok` and `Error`: an error code from contract 4.1, or `no_ack` |
| `Alert` | `Id`, `Level` (`Caution` or `Warning`) and `Text` |
| `SpeechPriority`, `ChimeKind` | `Routine` or `Alert`; `StepDone`, `Caution` or `Warning` |

- **Threading.** Every event, handler and task completion happens on the main thread. Model events are raised inside `Tick`.
- **Requests.** `Request` completes with the message whose `reply_to` names the request. It completes with null when no reply arrives within 2 s or the link drops. Nothing is retried.
- **Commands.** While the laptop has authority, `ProcedureSession` sends `procedure.command` and completes the task from `procedure.ack`; a missing ack gives `no_ack`. While the headset has authority, it applies the command to the headset engine, which answers with the same codes.

## 2. Time comes in through Tick

Model classes read no clock. `AppRoot` calls `Tick(now)` once per frame, in the order of the table, where `now` is a `TimeSpan` on one steady clock such as time since app start.

| Class | What its `Tick` drives |
|---|---|
| `TssLink` | Queued datagrams; Subscribe re-sent every 3 s; `Streaming` drops to `Subscribed` after 4 s without telemetry |
| `BackendLink` | Queued messages; heartbeat after 1 s of sending nothing; link lost after 4 s of silence; reconnect after 0.5 s, 1 s, 2 s, then every 2 s |
| `MissionState` | A group goes stale: 4 s for UIA and DCU, 8 s for suit, error and EVA |
| `ProcedureSession` | Ack wait of 2 s; takeover and return; `hold_ms` and stale groups in the headset engine |
| `AlertService` | Range alerts from `AlertRules`; none from a stale group or before the EVA is started |

The model stays free of Unity types, and a test passes time in by hand: `mission.Tick(TimeSpan.FromSeconds(5))`.

## 3. How a feature plugs in

`AppRoot` is the one object that builds things. In `Start` (MRTK3's subsystems are not running earlier) it builds the services and the model, puts the six interfaces into one `ClientContext`, and passes it to each feature's installer. There are no singletons and no scene searches.

```csharp
using System;

namespace Suits.Core
{
    public sealed class ClientContext
    {
        private readonly Func<TimeSpan> _now;

        public ClientContext(IMissionState mission, IBackendLink backend, IProcedureSession procedure,
            IAlertService alerts, IVoiceCommands voice, ISpeechOut speech, Func<TimeSpan> now)
        {
            Mission = mission; Backend = backend; Procedure = procedure;
            Alerts = alerts; Voice = voice; Speech = speech; _now = now;
        }

        public IMissionState Mission { get; }
        public IBackendLink Backend { get; }
        public IProcedureSession Procedure { get; }
        public IAlertService Alerts { get; }
        public IVoiceCommands Voice { get; }
        public ISpeechOut Speech { get; }
        public TimeSpan Now => _now();   // the time of the current Tick
    }

    public interface IFeatureInstaller
    {
        void Install(ClientContext context);
    }
}
```

A feature adds one installer component to the scene and lists it on `AppRoot`. The installer builds the feature's view models and binds its views, including views it creates later from prefabs. A view derives from the kit's `ViewBase<T>`: `Bind` stores the view model, and the view subscribes to its `Changed` event while enabled and unsubscribes when disabled.

```csharp
using Suits.Core;
using UnityEngine;

public sealed class NavInstaller : MonoBehaviour, IFeatureInstaller   // NavPanelView, NavViewModel: the feature's own
{
    [SerializeField] private NavPanelView panel;

    public void Install(ClientContext context)
    {
        var viewModel = new NavViewModel(context.Mission, context.Backend, context.Speech);
        panel.Bind(viewModel);
        context.Backend.Subscribe("nav.", viewModel.OnMessage);
        context.Voice.Register("show map", viewModel.Show);
    }
}
```

## 4. Which class owns each interface

| Interface | Implemented by | Assembly | Notes |
|---|---|---|---|
| `IMissionState` | `MissionState` | `Suits.Core`, engine references off | Keeps the fresher sample per group from the headset's `TssLink` (through `TssMissionFeed`), the laptop's `state.mission` or a mock feed. It has `Changed`, `StaleChanged` and `TryGetField` today; `Current` is to be added. |
| `IBackendLink` | `BackendLink` | `Suits.Core` | `ClientWebSocket`; hello and welcome, heartbeat, time-out, reconnect |
| `IProcedureSession` | `ProcedureSession` | `Suits.Core` | Follows `procedure.state`; owns the headset engine and the takeover of contract section 6 |
| `IAlertService` | `AlertService` | `Suits.Core` | `AlertRules` raises range alerts from `IMissionState`; a feature may raise its own |
| `IVoiceCommands` | `MrtkVoiceCommands`, and `KeyboardVoiceCommands` on a Mac | UI kit | [ui-kit.md](ui-kit.md), VoiceCommands |
| `ISpeechOut` | `MrtkSpeechOut`, and `LogSpeechOut` on a Mac | UI kit | [ui-kit.md](ui-kit.md), SpeechOut |
