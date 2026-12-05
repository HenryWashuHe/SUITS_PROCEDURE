# Technical design document: UI/Client

Project: Lunar Lions, NASA SUITS 2026-27    Subteam: Procedures and UI    Feature / Component: HoloLens client (procedure client and shared UI kit)

Owner: Henry He    Reviewers: mission leads, UI lead, Backend owner    Last updated: 2026-11-22

Status: Draft    Code / task link: https://github.com/HenryWashuHe/SUITS_PROCEDURE

Companion pages: [interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB) (private until its owner shares it; the static image in section 3 shows the same structure), [client API](client-api.md), [UI kit](ui-kit.md), [headset ↔ backend contract](../backend/headset-backend-contract.md), [TSS reference](../shared/tss-reference.md), [questions for NASA](../shared/nasa-questions.md).

## 1. Overview & Problem

**One-sentence summary:** We are building the HoloLens client as MVVM (Model-View-ViewModel) layers over two data links and a shared UI kit, so that the crew member follows procedures verified against TSS (NASA's Telemetry Stream Server) and every subteam builds from the same parts.

**Problem / motivation:**

- The mission requires correct procedures, suit data, and cautions and warnings. The proposal promises safety functions without the laptop.
- Every subteam needs the same headset parts, and with one unreliable HoloLens the code must be testable on a Mac.

**Context:**

- The laptop backend runs the procedure engine, voice assistant and computer vision. It is the primary TSS client.
- The headset shows state and takes input. It keeps its own TSS link and a copy of the engine.
- Exists today: egress as data, the draft contract, the tested client core in `client/`.

## 2. Goals, Requirements & Scope

**Primary goal:** The procedure feature works end to end, and other subteams add features without touching networking or MRTK3 (Mixed Reality Toolkit 3).

**Must-have behavior:**

1. Show the current step, progress, and live values on wait steps (steps that watch a value). Advance when the engine verifies a step from TSS. The crew member confirms a step TSS cannot verify and overrides one whose data never matches.
2. Survive laptop loss: within 5 s the headset runs the procedure itself, from its own TSS link if it has one, by confirmation if not.
3. Provide the reusable kit parts ([ui-kit.md](ui-kit.md)). The tappable button takes pinch, finger press, far ray and voice through one component; the other parts state their own inputs.
4. Raise cautions and warnings from NASA's ranges wherever suit telemetry reaches the headset, never from stale data and never before the EVA (the spacewalk) is started.
5. On DCU steps, mirror the DCU (the suit's chest switch unit): each switch position and the target switch, laid out from a file because NASA's photos and TSS disagree.

**Constraints:**

| Constraint | Value |
|---|---|
| Platform | HoloLens 2, Unity 2022.3.62f2, MRTK3 on XR Interaction Toolkit 2.x, UWP (Universal Windows Platform) ARM64 |
| Timing | 60 fps; TSS sends about every 1.2 s; laptop loss detected after 4 s |
| Input | Gloves, low light, 43° × 29° view: voice first, large targets |
| Development | Mac editor, without voice input |
| Schedule | Telemetry and alerts Dec 13; egress and ingress test Jan 25; network test Mar 28 |

**Out of scope**, or living elsewhere:

| Item | Where it lives |
|---|---|
| Visual design | UI design team: theme tokens, prefab variants |
| Always-on suit data strip | UI team's view on `IMissionState` |
| Other screens; laptop engine, assistant, computer vision | Their subteams |
| POI (point of interest) procedures | Same panel and data format; files added when NASA publishes them. Branching comes in a later format version. |
| Ingress | No NASA steps for 2026-27 yet; the Jan 25 test uses the 2025-26 steps as a placeholder file, to be written |

**Definition of success:** Egress runs on the headset against TSS, unplugging the laptop does not lose the crew member's place, and another subteam ships a panel from the kit and the shared interfaces.

## 3. Proposed Architecture & Data Flow

**Architecture diagram:** [interactive version](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB), with four cases: Nominal, Laptop lost, No headset TSS, Cut off. The image below shows the main parts only.

![Client architecture](img/client-architecture.png)

**How it works:**

1. TSS sends the states of the DCU and the UIA (the airlock's umbilical switch panel) to the laptop and to the headset's `TssLink`.
2. The laptop engine checks the current step and sends `procedure.state`. `ProcedureViewModel` recomputes step text, progress, live values and any wrong-switch warning. The view redraws; `SpeechOut` chimes and reads the next step.
3. Input runs back through a view model command to `ProcedureSession`, which sends `procedure.command` to the laptop, or to the headset engine when the headset has authority.

**Main modules / responsibilities:**

| Layer | Modules | Owns |
|---|---|---|
| View | Procedure panel, DCU mirror, alert banner, UI kit | Drawing, forwarding input |
| ViewModel | `ProcedureViewModel`, `DcuMirrorViewModel`, `AlertsViewModel` | What a screen shows; its commands |
| Model | `MissionState`, `ProcedureSession`, headset engine, `AlertService` | Mission truth, procedure state, alerts |
| Services | `BackendLink`, `TssLink`, `ISuitTelemetrySource`, `SpeechOut`, `VoiceCommands` | Sockets, speech, voice |

Model, view models and links compile in an assembly that has no reference to Unity's engine and are unit-tested on a Mac. Time reaches them only through `Tick(now)`, called by `AppRoot` once per frame.

**Key assumptions:**

- NASA allows two devices per team (question 3). If not, the "No headset TSS" case applies.
- NASA names a suit telemetry route (question 1). The headset's own TSS link carries no suit telemetry, so alerts without the laptop depend on that answer.

## 4. Interfaces & Integration Contract

**Inputs:**

| Source | Data | Frequency | Units |
|---|---|---|---|
| Laptop | `state.mission`: switches, suit values, `age_ms` | About 1 Hz and on change | psi, %, rpm, °C, bpm |
| Laptop | `procedure.state` | On change and every 2 s | Per `live` value |
| TSS, UDP 14141 | DCU and UIA packets | About every 1.2 s | One byte per switch |
| Crew member | Voice, pinch, finger press, far ray | | |

**Outputs:**

| Destination | Data | Example |
|---|---|---|
| Laptop | `procedure.command`, `procedure.get`, `procedure.takeover`, `sys.hello`, heartbeats | `{"cmd": "confirm", "step_id": "egress.connect.1"}` |
| TSS | Subscribe for DCU and UIA | |
| Crew member | Panels, alert banner, speech, chimes | "UIA. Oxygen vent, open." |

The headset does not change the payload-device subscription while the laptop is reachable: the group shares its subscriptions.

**Interface / API:**

- C# interfaces and feature installers: [client-api.md](client-api.md).
- Messages: [headset-backend-contract.md](../backend/headset-backend-contract.md).
- TSS packets: [tss-reference.md](../shared/tss-reference.md).

**Failure behavior:**

| Condition | Behavior |
|---|---|
| Laptop silent for 4 s, or without TSS for 4 s while the headset has it | Headset engine takes over; a banner says why |
| Group data past its limit (4 s UIA, DCU; 8 s suit, error, EVA) | Shown stale, with a caution; steps that need it become `blocked` and ask for confirmation |
| Switch `UNKNOWN` (DCU battery today) | Never a match; the step asks for confirmation |
| No `procedure.ack` in 2 s, or `stale_step` | Command dropped, not retried |
| Malformed packet or message | Dropped and counted |
| Contract versions differ | Headset runs standalone and says so |
| Hand tracking lost mid-press | No click; voice still works |

**Performance budget:** 60 fps; message to screen in 200 ms; switch flip to step change in 2.0 s; takeover within 5 s.

## 5. Implementation Approach & Trade-offs

**Proposed approach:**

- **Links off the main thread:** sockets receive on background tasks and deliver from `Tick`; Newtonsoft parses JSON.
- **Procedures as data:** both engines run the same files; shared test cases keep them in agreement.
- **Mock first:** a scripted mission feed stands in where the current TSS cannot (section 7).
- **Alert thresholds as data:** outside NASA's range is a warning; the caution margin is ours until NASA answers question 16.

**Reuse vs. build:**

| Reuse | Build |
|---|---|
| MRTK3 rig, simulator, controls, solvers, speech subsystems; Newtonsoft JSON | Kit parts, TSS codec, links, mission state, view models, headset engine, alert rules |

**Alternatives considered:**

1. *Headset talks only to the laptop.* Rejected as the only path: a laptop failure stops verification.
2. *Engine only on the headset.* Rejected for now: the assistant and computer vision need its state on the laptop.
3. *MRTK3 data binding; logic in MonoBehaviours.* Rejected: the first is marked experimental, the second untestable without a scene.

**Decision & rationale:** Laptop engine as authority, headset engine as fallback, MVVM in plain C# with events on the client. It costs a second small engine. In return, switch verification survives a laptop failure, suit alerts survive wherever suit telemetry reaches the headset, and most code is tested on a Mac.

## 6. Dependencies & Integration Plan

**Upstream dependencies:**

- Backend owner: WebSocket server and laptop engine, to the contract.
- NASA: answers, above all to questions 1 and 3.
- UI design team: theme tokens; panel and DCU mirror design.
- Build owners (the students who build to the headset): a Windows VM build path.

**Downstream consumers:** Navigation, geology and assistant teams; the computer vision highlight; the crew member.

**Coordination needed:**

- Backend owner: contract v1.
- Mission leads: where the shared layers live.
- UI lead: kit parts and theme token names.

**Integration plan:**

| When | What |
|---|---|
| Dec 13, Jan 24 | Milestones M1 and M2 (section 8) |
| Jan 25 | Team egress and ingress test on the cardboard UIA |
| Mar 14 to 28 | Laptop-loss and Wi-Fi-loss rehearsals; team network test |

## 7. Testing & Acceptance Criteria

**Unit / component tests** (on Macs, time passed in by hand):

- Packet codec and mission state (in `client/` today): `UNKNOWN` and stale values never match.
- `ProcedureViewModel`: text, progress, live values and wrong-switch warning for a given `procedure.state`.
- `DcuMirrorViewModel`: each switch position, the target switch, `UNKNOWN` for the battery.
- Engines: both pass the shared conformance cases.

**Edge / failure cases:**

- The laptop returns with an older state.
- TSS restarts and forgets subscriptions.
- "Confirm" is spoken as the step advances.
- Zero suit values before the EVA starts raise no alert and pass no wait step.

**Integration test:** With a real TSS, flip the egress switches in order on its web page. The UIA switch steps and the DCU steps TSS can report complete without confirmation. The four wait steps and the battery steps cannot be verified against the current TSS (its stream protocol carries no suit telemetry, its simulation ignores switches, and the client does not trust the DCU battery byte, which was always 0 before TSS commit `0fa19a4`), so they are exercised with the mock feed.

**Metrics / validation:** Frame rate on device; flip-to-step, message-to-redraw and takeover times; egress time and wrong steps in the January test.

**Acceptance criteria:**

1. With a real TSS, each UIA switch step shows complete within 2.0 s of the flip, at 60 fps on device.
2. Takeover: disconnect the laptop at a known step and flip the next UIA switch. The headset alone shows that step complete within 5 s of the disconnect plus one TSS update. On reconnect the laptop adopts the headset's state.
3. With no network, all 26 egress steps complete by voice confirmation alone.
4. Alerts: with the mock feed and the EVA started, a suit value outside its NASA range raises a banner and a spoken alert within 2 s. A value in range, a stale group, or an EVA not started raises none.

## 8. Milestones & Deliverables

| Milestone | Date | Deliverable | Done when | Owner |
|---|---|---|---|---|
| M0, design review | Nov 29 | Agreed contract and architecture | Leads and Backend owner sign off | Henry He |
| M1, working prototype | Dec 13 | Mac editor: egress on the headset engine (the fallback engine's code, built first so the client does not wait on the backend) from a mock mission feed; UIA and DCU positions from a real TSS through `TssLink`; alert banner from mock suit values | A teammate completes egress by keyboard; a switch flipped on the TSS web page changes on screen; criterion 4 passes | To assign |
| M2, integration | Jan 24 | Headset build with real TSS; laptop engine as authority if it is ready, headset engine otherwise | Criterion 1 passes | To assign |
| M3, validation and handoff | Mar 14, two weeks before the Mar 28 network test | Takeover and return; alerts from real suit telemetry if NASA has named the route; tests; kit documentation | Criteria 2 and 3 pass; another subteam uses the kit | To assign |

## 9. Risks, Open Questions & Decisions

**Top risks** (risk → impact → mitigation):

1. NASA changes TSS or names no suit telemetry route. → Alerts and wait steps cannot run on real data. → One TSS adapter; suit data behind `ISuitTelemetrySource`; `override` ends a stuck step; the mock covers development.
2. The path to the device is unproven: one unreliable headset, builds only through a Windows VM, `UdpClient` and `ClientWebSocket` unconfirmed on device, gloves and low light may defeat hand tracking. → No headset build for Jan 25, or no usable pinch. → Socket and glove test on device by Dec 13; logic testable on a Mac; voice first.
3. The two engines disagree. → A different step after a takeover. → Shared conformance cases in CI.

**Open questions:**

| Question | Who can unblock | By |
|---|---|---|
| NASA questions 1, 3, 5, 6, 7: suit telemetry route, two devices, DCU battery, polarity, which DCU | NASA, through mission leads | Dec 10 |
| Sockets and Newtonsoft JSON in the headset build; pinch in gloves | Build owners | Dec 13 |
| Laptop WebSocket port (8765 in the draft contract) and discovery | Backend owner and UI lead | Nov 29 |

**Decisions needed from leads:**

1. Approve the two-link design with the headset fallback, and contract v1 for every subteam's messages.
2. Decide whether links, mission state and kit become a shared module with an owner, and where the Unity project lives.
3. Name owners for M1 to M3, the ingress placeholder file and the POI procedure files.

## Design Review Checklist

☑ Problem and scope are clear    ☑ Requirements are measurable

☑ Architecture diagram is included    ☑ Inputs and outputs are explicitly defined

☑ Integration dependencies are identified    ☑ Tests and pass/fail criteria are defined

☐ Milestones have owners and dates (M1 to M3 owners to assign)    ☑ Open questions are surfaced

Reviewer feedback / decision: pending

Review notes: pending

## References & Links

- [Interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB)
- [Client API: shared interfaces and how a feature plugs in](client-api.md)
- [UI kit: reusable parts and how to build them with MRTK3](ui-kit.md)
- [Headset ↔ backend contract](../backend/headset-backend-contract.md)
- [TSS reference](../shared/tss-reference.md) and [questions for NASA](../shared/nasa-questions.md)
- [Egress procedure as data](../../procedures/egress.json) and its [schema](../../procedures/procedure.schema.json)
- [Client core package](../../client/README.md)
- NASA SUITS FY27 Mission Description; Lunar Lions proposal, sections B, D, E and F
- TSS source: https://github.com/SUITS-Techteam/TSS2027
- MRTK3 source: https://github.com/MixedRealityToolkit/MixedRealityToolkit-Unity
