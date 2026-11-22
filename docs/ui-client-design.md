# Technical design document: UI/Client

Project: Lunar Lions, NASA SUITS 2026-27    Subteam: Procedures and UI    Feature / Component: HoloLens client (procedure client and shared UI kit)

Owner: Henry He    Reviewers: mission leads, UI lead, Backend owner    Last updated: 2026-11-22

Status: Draft    Code / task link: https://github.com/HenryWashuHe/SUITS_PROCEDURE

Companion pages: [interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB), [UI kit](ui-kit.md), [headset ↔ backend contract](headset-backend-contract.md), [TSS reference](tss-reference.md), [questions for NASA](nasa-questions.md).

## 1. Overview & Problem

**One-sentence summary:** We are building the HoloLens client as MVVM layers over two data links and a shared UI kit, so that the crew member is guided through procedures that are verified against TSS, and every subteam builds its screens from the same parts.

**Problem / motivation:**

- The mission description requires correct procedures at each station, suit data on demand, and cautions and warnings. The proposal promises that safety functions keep working without the laptop.
- Every subteam (procedures, navigation, geology, assistant) needs the same things on the headset: TSS data, a connection to the laptop, panels, buttons, voice, speech. Built separately, these would be written four times and behave four ways.
- The team has one HoloLens, and it is unreliable. Most code has to be testable on a Mac without it.

**Context:**

- The laptop backend runs the procedure engine, the voice assistant and computer vision (Backend and Computer Vision tabs). It is the primary TSS client.
- The headset shows state and takes input. It also keeps its own TSS link, so it can carry on if the laptop is lost.
- What exists today: the MRTK3 sample project and the beginner project, the egress procedure as data ([`procedures/egress.json`](../procedures/egress.json)), and a draft contract with the backend. There is no client code yet.

## 2. Goals, Requirements & Scope

**Primary goal:** A client structure in which the procedure feature works end to end, and other subteams add features without touching networking or MRTK3 directly.

**Must-have behavior:**

1. Show the current procedure step, progress, and live values on wait steps; advance when the engine verifies the step from TSS; let the crew member confirm steps that TSS cannot verify.
2. Keep working when the laptop is lost: within 5 s the headset runs the procedure itself, from its own TSS link if it has one, by manual confirmation if not.
3. Provide a kit of reusable parts that work by pinch, finger press, far ray and voice from one component: tappable button, hold-to-confirm, floating panel, alert banner, confirm dialog, voice commands, speech output.
4. Raise cautions and warnings from NASA's telemetry ranges on the headset, and never from stale data.

**Constraints:**

| Constraint | Value |
|---|---|
| Platform | HoloLens 2, Unity 2022.3.62f2, MRTK3 (XR Interaction Toolkit 2.x), UWP ARM64 |
| Frame rate | 60 fps on device |
| TSS update period | About 1.2 s, fixed by TSS |
| Switch flip to step advancing on screen | 2.0 s or less |
| Laptop loss detected | 4 s of silence |
| Development | Mac editor with the MRTK3 input simulator; voice input does not run on macOS |
| Input | Thick gloves, low light, 43° × 29° field of view: voice first, large targets |
| Schedule | Telemetry and alerts by Dec 13; egress and ingress test Jan 25; all SHALL requirements by Mar 28 |

**Out of scope:**

- Visual design: colours, type, layout, iconography. The UI design team owns these and supplies them as theme tokens and prefab variants.
- Navigation, geology and assistant screens. They get the kit and the shared layers, and write their own views and view models.
- The laptop procedure engine, the voice assistant and computer vision.
- Payload procedures with branches (for example the SSU overheat loop). The procedure format gets branching in a later version.

**Definition of success:** The 26-step egress procedure runs on the headset against TSS with the laptop engine; unplugging the laptop mid-procedure does not lose the crew member's place; and one other subteam ships a panel using only the kit and the shared interfaces.

## 3. Proposed Architecture & Data Flow

**Architecture diagram:** [interactive version](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB) (pick a failure, click a part, step through a flow).

![Client architecture](img/client-architecture.png)

**How it works:**

1. TSS sends the full state of the UIA and DCU about every 1.2 s. The laptop receives it; so does the headset's `TssLink`.
2. The laptop engine checks the current step's condition against that state and sends `procedure.state` over the WebSocket. `BackendLink` delivers it to `ProcedureSession` on the main thread.
3. `ProcedureSession` raises a change event. `ProcedureViewModel` recomputes what the panel shows: step text, "6 of 26", live values, any wrong-switch warning.
4. The view redraws from the view model. The view model asks `SpeechOut` to chime and read the next step.
5. Input runs the other way: voice or pinch on a kit `Tappable` calls a view model command, which calls `ProcedureSession`, which sends `procedure.command` to whichever engine has authority.

**Main modules / responsibilities:**

| Layer | Modules | Owns | Depends on Unity |
|---|---|---|---|
| View | Procedure panel, DCU mirror, alert banner; the UI kit | Drawing and forwarding input. No logic. | Yes (MRTK3) |
| ViewModel | `ProcedureViewModel`, `DcuMirrorViewModel`, `AlertsViewModel` | What a screen shows and the commands it offers | No |
| Model | `MissionState`, `ProcedureSession`, fallback engine, `AlertRules` | Truth about the mission; procedure state from laptop or fallback | No |
| Services | `BackendLink`, `TssLink`, `SpeechOut`, `VoiceCommands` | Sockets, speech, anything platform-specific, each behind an interface | Only the speech and voice implementations |

- The split is enforced by the compiler. Model and ViewModel live in an assembly with engine references switched off, so they cannot touch a GameObject and can be unit-tested in the Mac editor.
- One `AppRoot` object builds the services, model and view models at start and hands each view its view model. No singletons, no scene searches.
- Views bind through C# events. We do not use MRTK3's data-binding package: its own manifest marks it experimental and not for production, and the Canvas prefabs are not wired for it.

**Key assumptions:**

- NASA allows two devices per team. If not, `TssLink` is switched off and the headset depends on the laptop (the "Headset TSS link off" case in the interactive diagram).
- NASA provides a supported way to read suit telemetry. Until then `suit` values are absent and alerts are silent.
- Hand tracking works well enough through gloves for pinch. Voice is the primary input in case it does not.

## 4. Interfaces & Integration Contract

**Inputs:**

| Source | Data | Frequency | Example |
|---|---|---|---|
| Laptop, WebSocket | `state.mission`: normalized switches and suit values with `age_ms` | About 1 Hz and on change | `"uia": {"age_ms": 350, "o2_vent": "OPEN", …}` |
| Laptop, WebSocket | `procedure.state`: full engine state with `rev` | On change and every 2 s | `"step_id": "egress.prep_o2.2", "step_status": "waiting"` |
| TSS, UDP 14141 | Binary telemetry packets for DCU, UIA, one payload device | About every 1.2 s | `691b90a700110002000300000000000055` (UIA, all off) |
| Crew member | Voice phrase, pinch, finger press, far ray | | "confirm" |

**Outputs:**

| Destination | Data | Example |
|---|---|---|
| Laptop | `procedure.command` | `{"cmd": "confirm", "step_id": "egress.connect.1", "rev": 12}` |
| TSS | Subscribe and Unsubscribe only | `691b90a7000d000f0001000244` (Subscribe UIA) |
| Crew member | Panels, alert banner, speech, chimes | "UIA. Oxygen vent, open." |

Message formats are specified in [headset-backend-contract.md](headset-backend-contract.md); packet formats in [tss-reference.md](tss-reference.md).

**Interface / API** for other subteams (C#, names final at design review):

```csharp
public interface IMissionState {            // read TSS-derived values
    MissionSnapshot Current { get; }
    event Action<MissionSnapshot> Changed;
}
public interface IBackendLink {             // talk to your part of the backend
    LinkState State { get; }
    event Action<LinkState> StateChanged;
    IDisposable Subscribe(string typePrefix, Action<Envelope> handler);   // e.g. "nav."
    void Send(string type, object payload);
}
public interface IProcedureSession {        // procedure state and commands
    ProcedureState State { get; }
    event Action<ProcedureState> Changed;
    void Start(string procedureId);
    void Confirm(string stepId, int rev);
    void Pause(); void Resume(); void Abort();
}
public interface IAlertService {            // raise a caution or warning
    IReadOnlyList<Alert> Active { get; }
    event Action Changed;
    void Raise(Alert alert); void Clear(string id); void Acknowledge(string id);
}
public interface IVoiceCommands { IDisposable Register(string phrase, Action handler); }
public interface ISpeechOut     { void Say(string text, SpeechPriority priority); void Stop(); }
```

A feature team's whole integration is: read `IMissionState`, subscribe to its own message prefix on `IBackendLink`, build views from kit prefabs, register phrases with `IVoiceCommands`.

**Failure behavior:**

| Condition | Behavior |
|---|---|
| Laptop silent for 4 s | Headset takes over the procedure; banner shows the laptop link is down |
| No TSS data for a group for 4 s | Values shown as stale; steps that need them become `blocked` and ask for manual confirmation |
| Switch value `UNKNOWN` (DCU battery today) | Never treated as a match; the step asks for confirmation |
| Malformed packet or message | Dropped and counted; nothing shown to the crew member |
| Stale `rev` on confirm | Backend rejects it; the panel already shows the newer state |
| Hand tracking lost during a press | No click (MRTK3 behavior); every action also has a voice phrase |

**Performance budget:** 60 fps; a received message reaches the screen within 200 ms; switch flip to visible step change within 2.0 s; takeover after laptop loss within 5 s.

## 5. Implementation Approach & Trade-offs

**Proposed approach:**

- **MVVM with plain C#.** A small `ViewBase<T>` handles binding and unbinding; view models expose properties, a `Changed` event and command methods.
- **Kit wraps MRTK3 once.** Each kit part is a thin component over an MRTK3 class that the source confirms: `StatefulInteractable` and `PressableButton` for tap and press, `Follow` for floating panels, `DialogPool` for dialogs, the keyword and text-to-speech subsystems for voice. See [ui-kit.md](ui-kit.md).
- **Links off the main thread.** `System.Net.Sockets.UdpClient` for TSS and `System.Net.WebSockets.ClientWebSocket` for the laptop, each receiving on a background task and delivering through a main-thread queue. Messages are parsed with Newtonsoft JSON into plain classes.
- **Procedures as data.** The engine and the fallback engine both run [`procedures/*.json`](../procedures/). A shared set of test cases keeps the two in agreement.
- **Mock first.** A scripted mission-state feed stands in for TSS and the laptop, because the current TSS build cannot complete an egress (its simulation ignores switches).

**Reuse vs. build:**

| Reuse | Build |
|---|---|
| MRTK3 rig, input simulator, Action Button, CanvasDialog, HandMenuBase, Follow solver, button sounds | TSS packet codec, both links, mission state store |
| MRTK3 keyword recognition and text-to-speech subsystems (Windows and device only) | View models, fallback engine, alert rules |
| Egress steps from the mission description | Alert banner, progress bar, billboard label (MRTK3 has none of these) |

**Alternatives considered:**

1. *Headset only talks to the laptop.* Simplest, and correct if NASA enforces one device. Rejected as the only path because a laptop failure then stops verification and alerts.
2. *Engine only on the headset.* Removes the second engine. Rejected for now because the proposal puts the engine beside the assistant and computer vision on the laptop, which both need its state.
3. *MRTK3 data binding for views.* Rejected: experimental and unwired for Canvas prefabs.
4. *Logic in MonoBehaviours, no MVVM.* Faster to start. Rejected because nothing could be tested without a scene, and we have one headset.

**Decision & rationale:** Laptop engine as authority, headset fallback, MVVM on the client. It costs a second small engine and some structure up front. In return, safety functions survive a laptop failure, most code is tested on a Mac, and subteams share one set of parts.

## 6. Dependencies & Integration Plan

**Upstream dependencies:**

- Backend owner: the WebSocket server and laptop engine, implementing the contract.
- NASA: answers to the questions in [nasa-questions.md](nasa-questions.md), above all the suit telemetry route and the two-device rule.
- UI design team: theme tokens and the visual design of the procedure panel and DCU mirror.
- Build owners: a Windows VM build path to the headset.

**Downstream consumers:** Navigation, geology and assistant teams (kit and shared interfaces); the computer vision highlight (current step target); the crew member.

**Coordination needed:**

- Contract v1 agreed with the Backend owner, including port and laptop discovery.
- Mission leads decide whether the shared layers (links, mission state, kit) become a common team module, since every subteam depends on them.
- UI lead agrees the list of kit parts and the theme token names.

**Integration plan:**

| When | What |
|---|---|
| By Dec 13 | Editor only: mock feed → model → view models → procedure panel, on Macs |
| By Jan 24 | Headset build with real TSS and the laptop engine; egress on the cardboard UIA |
| Jan 25 | Team egress and ingress test |
| By Mar 28 | Laptop-loss and Wi-Fi-loss runs for the network test |

## 7. Testing & Acceptance Criteria

**Unit / component tests** (EditMode, run on Macs):

- Packet codec: the eight verified packets in the TSS reference encode and decode exactly; wrong length and wrong checksum are rejected.
- Mission state: the fresher source wins per group; `UNKNOWN` never compares equal.
- View models: for a given `procedure.state`, `ProcedureViewModel` reports the right text, progress and status; `Confirm` passes the step id and `rev`.
- Engine: the shared test cases pass on the fallback engine and the laptop engine.

**Edge / failure cases:**

- Laptop link drops mid-step; returns later with an older state.
- TSS restarts and forgets subscriptions.
- A step's condition is already true when the step becomes current.
- Confirm spoken at the moment the step auto-advances.
- Suit values of 0 before the EVA is started must not raise alerts.

**Integration test:** With TSS and the laptop engine running, flip the egress switches in order from the TSS web page. The headset shows each step complete without any confirmation except the two umbilical steps and the two battery steps.

**Metrics / validation:** Frame rate on device; time from switch flip to step change; time to take over after the WebSocket is cut; egress completion time and skipped or wrong steps in the January test.

**Acceptance criteria:**

1. Given TSS and the laptop engine, each UIA switch step is shown complete within 2.0 s of the flip, at 60 fps.
2. Given the laptop is disconnected mid-procedure, the headset shows the same step within 5 s and completes the procedure; on reconnect the laptop adopts the headset's state.
3. Given no network at all, all 26 egress steps can be completed by voice confirmation alone.

## 8. Milestones & Deliverables

| Milestone | Date | Deliverable | Done when | Owner |
|---|---|---|---|---|
| M0, design review | Nov 29 | Agreed contract and architecture | Leads and Backend owner sign off the contract and this document | Henry He |
| M1, working prototype | Dec 13 | Egress checklist in the editor from the mock feed; `Tappable` and `FloatingPanel` | A teammate runs egress on a Mac by keyboard and mouse | To assign |
| M2, integration | Jan 24 | Headset build with TSS and the laptop engine | Acceptance criterion 1 passes | To assign |
| M3, validation and handoff | Mar 28 | Fallback engine, alerts, tests, kit documentation | Acceptance criteria 2 and 3 pass; one other subteam uses the kit | To assign |

## 9. Risks, Open Questions & Decisions

**Top risks:**

1. NASA changes TSS, or does not confirm a suit telemetry route. → Alerts and wait steps cannot be built. → All TSS knowledge sits in one adapter; wait steps have a manual override; the mock covers development.
2. Gloves and low light defeat hand tracking. → Pinch and press become unreliable. → Voice is the primary input and every action has a phrase; test on device with gloves in December.
3. The two engines disagree. → The headset shows a different step after a takeover. → Shared test cases in CI; if they prove costly, move to a single engine on the headset.

**Open questions:**

| Question | Who can unblock | By |
|---|---|---|
| Suit telemetry route; two devices per team; DCU battery byte; DCU polarity | NASA, through mission leads | NASA orientation, Dec 10 |
| Does HoloLens 2 track gloved hands well enough for pinch? | Build owners, on device | Dec 13 |
| Do `UdpClient` and `ClientWebSocket` work in the headset build? Neither is confirmed on the device yet. | Build owners, with a one-scene test | Dec 13 |
| Port and discovery for the laptop WebSocket | Backend owner | Nov 29 |
| Where the Unity project and the shared layers live | Mission leads | Nov 29 |

**Decisions needed from leads:**

1. Approve the two-link design, with the headset fallback, as the plan.
2. Approve contract v1 as the format every subteam's messages follow.
3. Decide whether links, mission state and the kit become a shared team module with its own owner.

## Design Review Checklist

☑ Problem and scope are clear    ☑ Requirements are measurable

☑ Architecture diagram is included    ☑ Inputs and outputs are explicitly defined

☑ Integration dependencies are identified    ☑ Tests and pass/fail criteria are defined

☐ Milestones have owners and dates (M1 to M3 owners to assign)    ☑ Open questions are surfaced

Reviewer feedback / decision: pending

Review notes: pending

## References & Links

- [Interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB)
- [UI kit: reusable parts and how to build them with MRTK3](ui-kit.md)
- [Headset ↔ backend contract](headset-backend-contract.md)
- [TSS reference](tss-reference.md) and [questions for NASA](nasa-questions.md)
- [Egress procedure as data](../procedures/egress.json) and its [schema](../procedures/procedure.schema.json)
- NASA SUITS FY27 Mission Description; Lunar Lions proposal, sections B and D
- TSS source: https://github.com/SUITS-Techteam/TSS2027
- MRTK3 source: https://github.com/MixedRealityToolkit/MixedRealityToolkit-Unity
