# Decisions and open questions

Last updated: 2026-12-04. Sources: the repository owner (Henry He, Procedures lead, client side), [ui-client-design.md](../client/ui-client-design.md) sections 5, 8 and 9, [headset-backend-contract.md](../backend/headset-backend-contract.md) section 8, and [nasa-questions.md](../shared/nasa-questions.md).

How to read this page:

- "Decided" means the repository owner has settled it for the work in this repository. No sign-off by the mission leads or the backend owner is recorded here (see milestone M0 in section 3).
- "Open" means nobody has decided. Do not build as if an open row had an answer.
- The backend and computer vision owners are other team members. No name is recorded in this public repository.
- Dates are quoted from the design document, which gives month and day. It is dated 2026-11-22, so November and December are 2026 and January and March are 2027.
- Backend and computer vision readers need sections 1, 2 and 5. Section 3 is the client's milestones. Open items inside those two modules are in [backend/AGENTS.md](../../backend/AGENTS.md), section 7, and [computer-vision/AGENTS.md](../../computer-vision/AGENTS.md), section 7.

Abbreviations: TSS (NASA's Telemetry Stream Server), UIA (Umbilical Interface Assembly, the airlock switch panel), DCU (Display and Control Unit, the switch unit on the suit's chest), EVA (extravehicular activity, the spacewalk), EV (the crew member doing it), POI (point of interest), MVVM (Model-View-ViewModel).

## 1. Decided

| Decision | Reason | Written down in | What would reopen it |
|---|---|---|---|
| The laptop is the primary TSS client. The headset also keeps its own direct TSS link as a fallback ("plan for both"). | A laptop failure must not stop switch verification on the headset. | [ui-client-design.md](../client/ui-client-design.md), sections 1 and 3; [contract](../backend/headset-backend-contract.md#1-roles), section 1 | NASA answers that a team may connect one device only ([question 3](../shared/nasa-questions.md#3-may-a-team-connect-two-devices)). The headset then has no TSS link and every auto step needs confirmation when the laptop is lost. |
| Follow the TSS 2027 binary subscribe protocol as NASA's C source implements it, not its README where they differ. | The README's example Subscribe packet is invalid (TSS does not answer it as printed), and the README contradicts itself on switch polarity. | [tss-reference.md](../shared/tss-reference.md), introduction and section 2 | NASA changes the TSS repository again (it still marks it "not the final version"), or releases the Unity plugin and requires it (question 2). NASA's repository changed on 2026-12-03; the decision stands, and the reference was rechecked against `0fa19a4` on 2026-12-04. |
| No transport is chosen for suit telemetry. It stays behind one abstraction (`ISuitTelemetrySource` in the client design, not written yet). | The stream protocol carries no suit telemetry. The two routes that do (legacy UDP ports, HTTP) are not confirmed as allowed. | [tss-reference.md](../shared/tss-reference.md#1-three-interfaces), section 1; [ui-client-design.md](../client/ui-client-design.md), section 9, risk 1 | NASA names the route ([question 1](../shared/nasa-questions.md#1-how-do-teams-read-suit-telemetry-in-2027)). That ends the decision by choosing the transport. |
| The headset client is MVVM in plain C#. Visual design (colour, type, layout) belongs to a separate UI design team. | Model, view models and links compile without Unity's engine, so they are unit-tested on a Mac without a scene or a headset. | [ui-client-design.md](../client/ui-client-design.md), sections 2, 3 and 5; [ui-kit.md](../client/ui-kit.md), introduction | Design review feedback. The design document still lists its review decision as pending. |
| Procedures are data files, `procedures/*.json`, checked by a JSON Schema. No engine hard-codes steps. | The proposal commits to steps as structured data (part B). A threshold or a step changes by editing a file, and both engines run the same files. NASA's sample procedure "is subject to change", and the 2025-26 Test Week procedure differed from that year's sample. | [contract](../backend/headset-backend-contract.md#5-procedure-definitions), section 5; [README.md](../../README.md), Procedure data | NASA delivers procedures through TSS during the run ([question 4](../shared/nasa-questions.md#4-will-procedures-come-from-tss-during-the-run)). The format might then be NASA's. |
| The repository has one folder per module (`client/`, `backend/`, `computer-vision/`). `docs/` and `procedures/` are shared. | It matches the three tabs of the team's Design Docs file. | [README.md](../../README.md), Modules; [team-workflow.md](team-workflow.md), section 8 | The mission leads restructure the subteams or decide where the Unity project lives (both open, below). |
| The internals of `backend/` and `computer-vision/` are their owners' decisions. The message contract is offered as a proposal. | The repository owner works on the client side only. | [backend/README.md](../../backend/README.md); [computer-vision/README.md](../../computer-vision/README.md) | Nothing known. |
| Client core defaults while NASA has not answered: the DCU battery is reported `UNKNOWN`; on DCU OXY, FAN and CO2 a byte of 0 means PRI or A. Each is one setting in `SwitchMapper`. | Measured on TSS build `7dfc42b`: the battery byte is always 0, and reading it as `LOCAL` would pass a step falsely. A packet does not say which build sent it. NASA's sources disagree on polarity; the default follows the TSS web page, which is what a tester sees. | [tss-reference.md](../shared/tss-reference.md#3-uia-and-dcu-data), section 3; [client/README.md](../../client/README.md), Main types | NASA answers questions 5 and 6, or a TSS build sends a real battery byte. That second condition is met: NASA's `0fa19a4` (2026-12-03) sends `dcu.batt` in byte 0, 0 on the LOCAL side and 1 on the UMB side of the web page switch (measured 2026-12-04). So the battery default is due for the client owner's review; the code is unchanged (section 5). What the physical DCU sends is still question 5. |

## 2. Open

"By" is filled only where a date exists in the repository.

| Question | Who decides | What it blocks | By |
|---|---|---|---|
| Which procedure engine is in charge? Current design: the laptop engine is the authority and the headset holds a fallback engine. Flagged by the repository owner and not decided: a simpler alternative with the headset engine always in charge and the laptop receiving procedure state. Most of the contract's complexity is the handover between two engines. The design document (section 5, dated 2026-11-22) still lists "Engine only on the headset" as "Rejected for now: the assistant and computer vision need its state on the laptop"; the owner has reopened it since, and the document is not updated. | Mission leads; the repository owner will raise it | Contract section 6 (takeover and return), `procedure.takeover`, the two-engine conformance cases, and how much procedure logic the backend carries | |
| Does the backend owner accept contract v1 or change it? What the draft leaves undefined is listed in [backend/AGENTS.md](../../backend/AGENTS.md), section 3. Who settles a disagreement is not written anywhere. | Backend owner, with the Procedures lead | The laptop's WebSocket server, the client's `BackendLink`, and every other subteam's message types | Nov 29 (milestone M0). Date passed; no sign-off is recorded in the repository. |
| NASA's answers to the 17 questions in [nasa-questions.md](../shared/nasa-questions.md). The four that block the most are listed below the table. | NASA, through the mission leads | See below | Dec 10 for questions 1, 3, 5, 6 and 7 |
| Who owns client milestones M1 to M3, the ingress placeholder file and the POI procedure files? | Mission leads | The milestones in section 3 | |
| Where does the team's Unity project live? | Mission leads | The first import of `client/` into Unity and all Unity-side code (app root, views, UI kit) | |
| Should TSS access and the API become one shared module with an owner? The repository owner intends to ask the mission leads for this restructuring of subteams. The design document asks the same of links, mission state and the UI kit. | Mission leads | Who writes and maintains the laptop's TSS link and the WebSocket API | |
| What language is the backend written in? Not known to the repository owner. | Backend owner | The start of backend code | |
| Where are cautions and warnings computed? The proposal names no machine. The client design computes them on the headset (`AlertService`, not written). `alert.*` is reserved for UI and empty. No document puts alert computation on the backend, and none rules it out. | Not written. | The proposal's first milestone (telemetry and cautions and warnings working on the TSS, Dec 13), and what the backend builds for NASA requirements 4a.6.a and 4a.6.b | |
| How do the two client design documents fit together? [constants-and-alerts-design.md](../client/constants-and-alerts-design.md) (UI subteam) plans its own `TssClient`, `TelemetryHub` and `AlertManager` and reads suit values from UDP 14141. [ui-client-design.md](../client/ui-client-design.md) and the client core already have `TssLink` and `MissionState` and plan `IAlertService`. Measured: the stream on UDP 14141 carries switch states and one payload device, not suit telemetry ([tss-reference.md](../shared/tss-reference.md), section 1; NASA question 1). | UI subteam and the client owner, at design review | Which TSS client and which alert service the headset app uses, and the proposal's Dec 13 milestone | Dec 6 (the review date in the UI subteam's document) |
| Who builds a mock TSS or mock mission data? The proposal's schedule has "Mock TSS" in the Procedures column for sprint 1. The client design plans a scripted mock mission feed inside the client core (milestone M1, not written). | Not written. | Rehearsing the four egress wait steps. On the TSS builds checked, two cannot complete and the two fill waits pass for the first 128 ticks after EVA start whatever the switches say ([tss-reference.md](../shared/tss-reference.md), section 4). | |
| Which WebSocket port (8765 in the draft contract), and is the laptop address typed in or discovered? | Backend owner and UI lead | The headset's connection settings | Nov 29. Date passed; not recorded as answered. |
| Do `UdpClient`, `ClientWebSocket` and Newtonsoft JSON work in the headset build? Is pinch usable in gloves? | Build owners (the students who build to the headset) | Milestone M2, and whether hand input can be relied on | Dec 13 |
| The Backend and Computer Vision tabs of the Design Docs file are empty templates. | Each module's owner | Design review of those modules | |
| Message shapes for `cv.*`, `aia.*`, `nav.*`, `geo.*`, `alert.*` and `ui.*` | The owning subteams, following contract section 3 | Those features' links to the headset | |
| Should `goto` be reachable by the EV at all? Should a step ended by `override` or `goto` set the expected position of its control? | Procedures lead | Details of the engine rules in contract sections 4.4 and 5 | |
| Three handover cases in contract section 8: the laptop cannot adopt the headset's state (missing definition or different hash); a procedure ended while the headset had authority and the socket was closed; whether `sys.hello` should carry the headset's state on every reconnect. | Procedures lead and backend owner | Contract section 6. All three depend on the first row of this table. | |

The four NASA questions that block the most (the page orders its questions by how much they block):

| Question | Blocks |
|---|---|
| [1. How do teams read suit telemetry in 2027?](../shared/nasa-questions.md#1-how-do-teams-read-suit-telemetry-in-2027) | Suit data on the display, cautions and warnings on real data, and the four "wait until" egress steps. The suit telemetry transport on the laptop and on the headset. |
| [2. The Unity plugin](../shared/nasa-questions.md#2-the-unity-plugin) | Whether a TSS client of our own stands, on either machine. NASA's mission description promises a Unity/Unreal plugin; the TSS repository contains none. |
| [3. May a team connect two devices?](../shared/nasa-questions.md#3-may-a-team-connect-two-devices) | The headset's direct TSS link, and with it switch verification after a laptop failure. |
| [4. Will procedures come from TSS during the run?](../shared/nasa-questions.md#4-will-procedures-come-from-tss-during-the-run) | Whether the procedure format is ours to define and whether the app can ship with the procedure files inside. |

Questions 5 to 8 concern the DCU and UIA hardware (battery byte, polarity, which DCU, "BOTH DCU"). Questions 9 to 12 block testing. Questions 13 to 17 (XRF and comm tower data, position, the 2026-27 procedures, telemetry ranges, the Test Week network) are needed before those features are built.

## 3. Milestones of the client design

From [ui-client-design.md](../client/ui-client-design.md), section 8. The acceptance criteria are in its section 7. These are the client's milestones; the backend and computer vision have none written down yet. The team-wide sprint schedule is in [proposal.md](proposal.md#11-project-management-and-schedule), section 11.

| Milestone | Date | Deliverable | Done when | Owner |
|---|---|---|---|---|
| M0, design review | Nov 29, 2026 | Agreed contract and architecture | Mission leads and backend owner sign off | Henry He |
| M1, working prototype | Dec 13, 2026 | In the Mac editor: egress on the headset engine from a mock mission feed; UIA and DCU positions from a real TSS through `TssLink`; alert banner from mock suit values | A teammate completes egress by keyboard; a switch flipped on the TSS web page changes on screen; criterion 4 passes | To assign |
| M2, integration | Jan 24, 2027 | Headset build with a real TSS; laptop engine as authority if it is ready, headset engine otherwise | Criterion 1 passes | To assign |
| M3, validation and handoff | Mar 14, 2027 | Takeover and return; alerts from real suit telemetry if NASA has named the route; tests; UI kit documentation | Criteria 2 and 3 pass; another subteam uses the kit | To assign |

Related dates in the same document: the team's egress and ingress test on a cardboard UIA is Jan 25, 2027, and the team's network test is Mar 28, 2027.

State on 2026-12-04:

- M0: the date has passed. The design document's review fields still read "pending" (last updated 2026-11-22). The repository holds no record of a sign-off.
- M1: of its deliverable, the TSS link and the mission state store exist with tests ([client/README.md](../../client/README.md)). The headset engine, the mock mission feed, the view models and the alert banner are not written.

## 4. Keeping this page current

Suggestion, not an agreed team rule:

- A decision about the client or the shared documents: change the document that owns it, then add a row here in the same pull request.
- A decision inside the backend or computer vision module: it belongs in that module's tab of the Design Docs file and in its folder. Add a row here only if it changes something shared (the contract, `procedures/`, ports).
- An answer from NASA: record it in [nasa-questions.md](../shared/nasa-questions.md) under the question, then move or reopen the rows here that depended on it.

## 5. Corrections waiting on the existing documents

Found on 2026-12-04 while the context files were checked. The first part below was resolved the same day, except for the rows in its table. The documents named under "Other points" are owned by the repository owner and were not changed. Until they are, read them with these notes.

### The TSS documents were rechecked against NASA's `0fa19a4`

- Done on 2026-12-04: [tss-reference.md](../shared/tss-reference.md) and [nasa-questions.md](../shared/nasa-questions.md) describe NASA's commit `0fa19a4` (2026-12-03, 11 commits after `7dfc42b`). The facts they mark measured were taken on a build of it. `7dfc42b` is an ancestor, so `git checkout 7dfc42b` still works for a comparison.
- What changed in TSS, all measured: DCU byte 0 follows `dcu.batt`; SPM telemetry is 32 data bytes; legacy commands 2001 to 2004 and 2009 to 2016 write all twelve UIA and DCU switches on a team port, and 2005 to 2008 are removed; the web page's START button works. The README's Ack example has a correct length field (read).
- What did not change: the nine inverted checks that make the simulation ignore every switch (measured); the README's Subscribe example, whose length field is still wrong; the SSU status "complete", still sent as 255 (measured).
- NASA questions 5, 10 and 12 are answered in part by the new code. What is still open is written under each question.

Still waiting. Client code and tests were not changed by the recheck:

| Where | Point |
|---|---|
| `SwitchMapper.BatteryByteTrusted` | Defaults to false, so `dcu.batt` is always `UNKNOWN`. A server at `0fa19a4` or later sends a real byte. Whether the default changes, and how the client learns which build it talks to, is the client owner's decision. |
| Comments in `DcuRaw.cs`, `SwitchMapper.cs` and `SpmTelemetry.cs` | They call the `7dfc42b` behaviour (battery byte always 0, SPM 31 bytes) "the current TSS". |
| Unit tests | No test uses a packet captured from `0fa19a4`. The reference, section 2, has seven packets captured from that build, among them a 32-byte SPM packet and a DCU packet with BATT set. |
| [backend/AGENTS.md](../../backend/AGENTS.md), section 5 | The commands and the output shown there were run on `7dfc42b`. They were not repeated as printed on `0fa19a4`. |

Measured on 2026-12-04: the client's 379 unit tests pass, and its three integration tests passed against a build of `0fa19a4`.

### Other points

| Document | Point | Note |
|---|---|---|
| [headset-backend-contract.md](../backend/headset-backend-contract.md), sections 4.1 and 4.2 | `tss.team`, several `sys.*` fields, a second client | Not defined. List: [backend/AGENTS.md](../../backend/AGENTS.md), section 3. |
| [headset-backend-contract.md](../backend/headset-backend-contract.md), sections 1, 5, 6 and 7 | Evaluation model, "in CI", components placed on the laptop | These reach inside the backend. They are part of the proposal, for the backend owner to accept or change. |
| [ui-client-design.md](../client/ui-client-design.md), section 5 | "Engine only on the headset. Rejected for now" | Reopened by the owner; see the first row of section 2. |
| [ui-client-design.md](../client/ui-client-design.md) and [README.md](../../README.md) | Link to an interactive architecture page | The page is private to its owner. The image in the design document shows the same structure. |
