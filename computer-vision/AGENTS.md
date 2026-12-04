# Computer vision module: context for coding agents

Read the root [AGENTS.md](../AGENTS.md) first. This file holds only what is specific to computer vision. Terms such as TSS, UIA, DCU, EVA, EV and HMD are in the root glossary. Others used here: CV (computer vision), EMU (the suit, in NASA's panel labels), HITL (human-in-the-loop test), UWP (Universal Windows Platform, the HoloLens app type), PnP (Perspective-n-Point pose estimation), CAPCOM (the ground operator role in NASA's procedures).

How statements are marked here:

| Mark | Meaning |
|---|---|
| seen | Read from an image on 2026-12-04. Section 3 says which image. |
| measured | Observed on a locally built TSS, as recorded in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md). |
| document | Stated in a document only: the proposal, NASA's mission description, or a repository document. |
| proposal | A draft that its counterpart may accept or change. |
| undecided | Nobody has decided. |

## 1. Purpose and status

- This folder is for the team's computer vision code. In the proposal its job is to find the UIA panel in the headset camera image and locate the switch the current procedure step needs, so the headset can highlight it.
- That split of work (vision is told the step and returns a switch) is the proposal's. It is not a decision of this repository, and the vision owner may propose another.
- Per the proposal it runs on a laptop, not on the headset. Whether that is the backend's laptop is not stated.
- Status: empty, no code. Owner: other team members, not named in this public repository. Language, framework, models and file layout are the vision owner's choice.
- The design belongs in the Computer Vision tab of the team's Design Docs file, which is still an empty template. A component goes through design review before major implementation ([team-workflow.md, section 7](../docs/context/team-workflow.md#7-design-documents)).

The repository owner (Henry He) works on the headset client only and does not prescribe this module's internals.

NASA does not require computer vision. The mission description lists it as one option for egress ("a text checklist, computer vision, voice commands, none of, or a combination of those listed"), and no SHALL requirement names it. The highlight is a commitment of the team's proposal. Two NASA statements bear on it: testing is "under low light conditions" (section 2 of the mission description), and "The UIA’s switch state will be provided by the Telemetry Stream Server (TSS)." The rest of [mission.md](../docs/context/mission.md) is optional reading for this module.

## 2. What the proposal told NASA

The full table, with every part of the proposal that mentions vision, is [proposal.md, section 4](../docs/context/proposal.md#4-computer-vision-every-commitment). In short (proposal part B, "UIA Recognition with Computer Vision"):

- CV highlights the correct UIA switch during egress and ingress. Inference runs on a laptop.
- Camera frames go to the laptop over UDP. Detections return to Unity as JSON over WebSockets.
- Methods named: YOLO26x-seg for the panel, YOLO26 Nano for the switch, OpenCV PnP against a Blender model of the panel, fine-tuning on annotated UIA and DCU images.
- The procedure engine names the switch for the current step, and verifies the switch change in TSS afterwards. Vision does not decide that a step is done.
- The highlight is hidden when tracking is lost. The checklist stays.
- To be measured: panel detection recall, switch identification accuracy, overlay alignment error, end-to-end latency, peak RAM and GPU memory. The proposal states no numeric target.

Whether the named models and methods bind the vision owner is not written anywhere. The proposal is a plan written before development ([proposal.md](../docs/context/proposal.md), "How to read this page"), and this repository leaves the module's internals to its owner. No document says who approves a departure from what NASA was told.

The schedule (proposal part E and Appendix D):

- HITL test 3, "Egress and Ingress", is on January 25. Participants complete the UIA procedures on a cardboard UIA mock-up. Measured: completion time, skipped or incorrect steps, and CV switch identification accuracy.
- The schedule table has no CV column. Two cells concern it: "EV camera capture" in the Geology column for sprint 2 (Nov 8 to 21), and "cardboard UIA" in the Procedures column for the winter break (Dec 24 to Jan 17).
- No CV milestone exists in any document other than the January 25 test.

## 3. The physical panel

Images used, all NASA's. None is in this repository: the TSS repository has no license file (checked at commit `7dfc42b`), so its photos are linked, not copied.

| Image | What it is | How to get it |
|---|---|---|
| `documents/peripherals/uia.jpeg` | Frontal photo of a physical UIA in room light, 2975 × 3444 pixels | Clone the [TSS repository](https://github.com/SUITS-Techteam/TSS2027/tree/main/documents/peripherals) |
| UIA drawing, page 5 of the [FY27 mission description](https://www.nasa.gov/wp-content/uploads/2026/08/fy27-nasa-suits-mission-description.pdf) | Line drawing of the same layout, 468 × 535 pixels | `pdfimages -f 5 -l 5 -png <pdf> out` |
| `documents/peripherals/dcu.jpeg`, `dcu_front_new.jpg`, `dcu_top_new.jpg` | Three photos of a physical DCU | TSS repository, same folder |
| DCU photo, page 8 of the mission description | A different DCU unit, 348 × 265 pixels | `pdfimages -f 8 -l 8 -png <pdf> out` |

### UIA toggles

Ten toggles (seen in the photo and the drawing). TSS models six of them (measured, [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#3-uia-and-dcu-data)): four on the EV-1 side and two in the centre. Every OPEN / CLOSE toggle has one label printed above the lever and one below. Order is left to right within each row.

| Row | Label on the panel | Above / below | Side | TSS key | Normalized name |
|---|---|---|---|---|---|
| Top, WATER band | EMU PWR (far left; "EMU" indicator above, large "PWR" below) | ON / OFF | Left column, above the EV-1 connector | `uia.eva_power` | `uia.emu_power` |
| Top, WATER band | WATER SUPPLY | OPEN / CLOSE | EV-1 | `uia.eva_water_supply` | `uia.water_supply` |
| Top, WATER band | WATER WASTE | OPEN / CLOSE | EV-1 | `uia.eva_water_waste` | `uia.water_waste` |
| Top, WATER band | WATER SUPPLY | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Top, WATER band | WATER WASTE | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Top, WATER band | EMU PWR (far right) | ON / OFF | Right column, above the EV-2 cover | not modelled by TSS | |
| Middle, OXYGEN band | OXYGEN EMU-1 | OPEN / CLOSE | EV-1 | `uia.eva_oxy` | `uia.o2_supply` |
| Middle, OXYGEN band | OXYGEN EMU-2 | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Bottom, centre | O2 VENT (label below the toggle) | OPEN / CLOSE | Centre, under neither EV label | `uia.oxy_vent` | `uia.o2_vent` |
| Bottom, centre | DEPRESS PUMP (label below its box; "PWR" printed to the left of the toggle) | ON / OFF in the drawing; only "OFF" is visible in the photo | Centre, under neither EV label | `uia.depress` | `uia.depress_pump` |

- Label wording differs by source. The procedure text says "DEPRESS PUMP PWR"; the panel prints "DEPRESS PUMP" and "PWR" apart; the TSS reference's table says "DEPRESS PUMP". Our procedure names are `CLOSED` and `OFF`; the panel prints "CLOSE".
- TSS reports 1 for OPEN or ON and 0 for CLOSED or OFF. All UIA toggles are up for OPEN or ON (reference section 7).
- Reset position: NASA's 2025-26 EV procedure has CAPCOM "Reset all UIA switches to Down Position" and "Reset all DCU switches to Back Position" before the run. [procedures/egress.json](../procedures/egress.json) takes its `initial` values from that: every UIA control `CLOSED` or `OFF`.

Other features on the panel face (seen in both images unless noted):

- A wide title plate across the top with "UIA" in large letters and a yellow and black CAUTION label to its left.
- A round "WASTE WATER PORT" between the EV-1 and EV-2 water toggles.
- Between the two OXYGEN toggles: a red ring with a hatched red tag that reads "EMERGENCY USE FIRE PORT" (photo), and below it a gauge labelled "EMU O2 SUPPLY PRESS".
- Under each "PWR" label: a grey plate with a black square.
- Bottom left, labelled EV-1: a dark connector block with a multi-pin connector and round ports. Bottom right, labelled EV-2: a covered plate.
- Indicators: one labelled "EMU" above each EMU PWR toggle, and two labelled "FAULT" and "ENABLE" beside the DEPRESS PUMP toggle. In the photo both EMU indicators and the FAULT indicator are lit green.
- Four small dots around each OPEN / CLOSE toggle. The three ON / OFF toggles have none.

What the photo shows about the physical unit (seen):

- The face is a flat printed graphic. The toggles are real levers set in oval cut-outs.
- A clear sheet covers the face. It shows reflections and scratches.
- The panel is mounted on a black truss. A metal bracket at the bottom centre covers most of the "O2 VENT" label and part of that toggle's "CLOSE" label. The drawing shows both in full.

What could not be read from the images:

- The lever position of any toggle. The photo is frontal.
- The gauge scale, beyond "PSI X 100" in the photo.
- Any dimension. No source opened for this file gives the panel's size, the spacing of the switches, or the length and throw of a lever. A reference model needs a measurement or NASA's answer.

The January test uses a cardboard mock-up of the UIA (proposal part E), not NASA's unit. No document says who builds it, from which drawing, at what scale, or when it will exist. The only trace is the "cardboard UIA" cell in the Procedures column of the schedule (section 2).

Open question that changes the target: the scenario has two crews and the UIA has an EV-1 and an EV-2 side. Whether a team may be on the EV-2 side is question 8 in [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md).

### DCU

What the TSS repository photos show (seen):

- A white trapezoid housing with three toggles on each slanted side, six in all.
- Front face: a round NASA SUITS badge, slanted vent slots under it, and a round clear push button at the lower right. `dcu_front_new.jpg` also shows a round socket at the lower left and the unit strapped to a black chest harness.
- `dcu_top_new.jpg` is a view from above with labels printed beside the levers. One side: "PRI CO2 SEC", "OPEN PUMP CLOSE", "PRI FAN SEC". Other side: "SEC BATT PRI", "SEC OXY PRI", "LOCAL BATT UMB".
- In `dcu.jpeg` the levers carry paper flags. Readable: "FAN" and "PUM" on one side, "BAT" and "OXY" on the other. The third flag on each side is not readable.

The DCU photo in the mission description (page 8) is of a different unit (seen):

- Paper flags "BATT", "OXY", "COMMS" on one side and "PUMP", "CO2" on the other. The sixth flag is not readable.
- Labels printed on the face beside the levers: "LOCAL", "SEC", "B" on the first side and "SEC", "CLOSE", "B" on the other.
- It has a COMMS switch and one BATT switch, as TSS does.

The DCU in the TSS repository photos and TSS disagree about the switches:

| Switch | DCU in the TSS repository photos | TSS, its web page and the FY27 mission description |
|---|---|---|
| BATT | Two switches: LOCAL / UMB and PRI / SEC | One switch: LOCAL / UMB |
| OXY | PRI / SEC | PRI / SEC |
| COMM | None | A / B |
| FAN | PRI / SEC | PRI / SEC |
| PUMP | OPEN / CLOSE | OPEN / CLOSE |
| CO2 | PRI / SEC | Mission description: A / B. TSS web page: PRI / SEC. |

The DCU photo in the FY27 mission description matches the right-hand column for BATT and COMM.

Which DCU is used at Test Week is question 7 in [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md). For that reason the client draws its DCU mirror from a layout file, not from a fixed picture ([docs/client/ui-client-design.md](../docs/client/ui-client-design.md), section 2).

What could not be established from the photos: which side is the wearer's left, which lever direction is "back", and which of the two BATT switches TSS would report.

## 4. What the procedure system gives vision

Procedures are data files. Each step may carry a `target` naming the physical control it is about ([procedures/procedure.schema.json](../procedures/procedure.schema.json)):

```json
{ "id": "egress.prep_o2.1", "actor": "UIA", "instruction": "OXYGEN O2 VENT – OPEN",
  "target": { "device": "uia", "control": "o2_vent", "position": "OPEN" } }
```

The step's `verify` part is left out of this excerpt.

- `device` is `uia` or `dcu`. `control` is the normalized name without the group. `position` is the position to move the control to.
- On the headset, the current step is `step_id` in `procedure.state`, a message from the laptop to the headset (contract section 4.3). A step's `target` is found by its `id` in the procedure file.
- On the laptop, how a vision module learns the current step from the procedure engine is undecided. No procedure engine exists yet. When the headset has taken over the procedure, the draft contract has the laptop use the headset's state for computer vision (contract section 6).
- A control in the wrong position is reported as `deviation.control` in `procedure.state`, for example `uia.water_supply`.

Targets in [procedures/egress.json](../procedures/egress.json), 26 steps (counted by script):

| Control | Steps | Step ids and positions |
|---|---|---|
| `uia.o2_supply` (OXYGEN EMU-1) | 4 | `prep_o2.5` OPEN, `prep_o2.7` CLOSED, `prep_o2.9` OPEN, `prep_o2.11` CLOSED |
| `uia.emu_power` (EMU PWR) | 2 | `connect.2` ON, `end_depress.4` OFF |
| `uia.depress_pump` (DEPRESS PUMP PWR) | 2 | `connect.4` ON, `end_depress.2` OFF |
| `uia.o2_vent` (O2 VENT) | 2 | `prep_o2.1` OPEN, `prep_o2.3` CLOSED |
| `dcu.oxy` | 4 | `prep_o2.4` PRI, `prep_o2.8` SEC, `prep_o2.12` PRI, `end_depress.5` PRI |
| `dcu.batt` | 2 | `connect.3` UMB, `end_depress.3` LOCAL |
| `dcu.comm` | 1 | `end_depress.6` A |
| `dcu.fan` | 1 | `end_depress.7` PRI |
| `dcu.pump` | 1 | `end_depress.8` CLOSED |
| `dcu.co2` | 1 | `end_depress.9` A |

Step ids are prefixed `egress.` in the file.

| Where the EV acts | Steps | Seen by the headset camera |
|---|---|---|
| UIA (`actor` `UIA`) | 10, on 4 distinct controls | Yes, the panel is in front of the EV. This is the highlight's job. |
| DCU (`actor` `DCU`) | 10, on 6 distinct controls | Normally not. The DCU is on the chest. The client's DCU mirror shows these steps instead. |
| Display only (`actor` `HMD`) | 4 wait steps | No target. |
| Umbilical (`actor` `UIA_AND_DCU`) | 2 manual steps | No target. TSS has no field for the umbilical. |

- The egress procedure never targets `uia.water_supply` or `uia.water_waste`. They appear only in `initial`, so they can show up as a deviation.
- This is NASA's sample procedure and is "subject to change as we approach Test Week" (mission description, section 2c). Expect the control list to change ([docs/shared/tss-reference.md](../docs/shared/tss-reference.md#7-nasa-documents-inside-the-tss-repository)).

Ingress. The January 25 test covers it and the proposal promises the highlight for it, but only `egress.json` exists:

- NASA has published no 2026-27 ingress steps. The client design says the January test "uses the 2025-26 steps as a placeholder file, to be written". Nobody is assigned to write it ([decisions.md](../docs/context/decisions.md), section 2).
- NASA's 2025-26 ingress, read in `documents/procedures/ev-team-procedure-timeline.pdf` in the TSS repository, has 12 steps. Its UIA steps are "EV-1 EMU PWR – ON" and "– OFF", "OXYGEN O2 VENT – OPEN" and "– CLOSE", and "EV-1 WASTE WATER – OPEN" and "– CLOSE". Its DCU steps are "BATT – UMB" and "PUMP – OPEN". So a placeholder would add WATER WASTE to the UIA controls that are targeted.

## 5. What vision gives back, and how

What exists (proposal by the client owner, [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md)):

- One WebSocket between headset and laptop. The laptop is the server. One JSON object per text frame (section 2).
- Every message has the same envelope (section 3):

  ```json
  { "v": 1, "type": "<namespace>.<name>", "seq": 412, "ts": 1795305600.25, "payload": {} }
  ```

- The namespace `cv.*` is reserved for Computer Vision. No `cv.*` message is defined, and no sample exists. The shapes are the vision owner's to define, following section 3 (section 8, last row).
- Rules that already apply to any new message (section 3): receivers ignore unknown types and unknown fields; adding a type or a field is not a breaking change; state messages are full snapshots, never deltas; ages are sent as `age_ms` measured by the sender, because the two clocks are not synchronized.
- Binary WebSocket frames are "reserved for audio and camera data and are not defined" (section 2).
- On the headset, a feature will receive its messages through `IBackendLink.Subscribe("cv.", handler)` ([docs/client/client-api.md](../docs/client/client-api.md)). The interface is designed; the class is not written.

What does not exist:

- A route for `cv.*` messages from this module to the headset. The contract's WebSocket server is the backend, which has no code. Whether this module runs inside the backend program, connects to it, or opens a socket of its own is undecided.
- Any coordinate frame on the headset side. The client has no Unity code yet. The UI kit plans a `WorldLabel` part, "a small canvas placed at a world position" in Unity ([docs/client/ui-kit.md](../docs/client/ui-kit.md), sections 3 and 4); it is not written.

Suggestion from the client owner, for the vision owner to accept or change. A highlight on the headset would need roughly this from a detection; nothing here is agreed:

- Which control it is, in the names the procedure files use (section 4).
- Where it is, in a coordinate frame both sides agree on.
- When the frame was taken, or how old the result is.
- Whether the panel is tracked right now, since the proposal hides the highlight when tracking is lost.

TSS, not vision, is the authority for whether a switch was flipped (NASA's sentence in section 1). The proposal has the procedure engine verify every change against TSS before advancing.

When the headset loses the laptop it runs standalone, and the vision highlight is unavailable (contract section 6).

## 6. Constraints from the platform and conditions

| Constraint | Source | State |
|---|---|---|
| The HoloLens 2 cannot run the models on device in real time, so inference is on a laptop. | Proposal part B | document |
| The app is a UWP ARM64 build (Unity 2022.3.62f2, MRTK3). Camera access needs the `WebCam` capability. | [docs/client/ui-client-design.md](../docs/client/ui-client-design.md) section 2; [docs/client/ui-kit.md](../docs/client/ui-kit.md) section 1 | document; not tried on the headset |
| The team's setup guide lists the capabilities Microphone, SpatialPerception, InternetClient and PrivateNetworkClientServer. `WebCam` is not in that list. | Team setup guide, see [docs/context/team-workflow.md](../docs/context/team-workflow.md) | document |
| No camera fact is in any source read for this file: resolution, field of view, frame rate, intrinsics, capture API, or how a frame relates to the headset's pose. The 43° × 29° in the client documents is the display's view, not the camera's. | Searched: proposal, setup guide, `docs/` | not available; needs Microsoft's documentation and a measurement on the device |
| UDP and WebSocket sockets have not been verified on the HoloLens. | [client/README.md](../client/README.md), "Not yet checked"; repository owner | not verified |
| Test Week is in low light. "The testing will occur under low light conditions". | Mission description, section 2 | document |
| EVs wear head-mounted flashlights, because the HoloLens cannot detect its surroundings in low light. | Proposal part B | document |
| The team has one HoloLens 2. Everyone develops on a Mac in the Unity editor; one or two build owners build and deploy through a Windows 11 VM. | Proposal part F; team setup guide, see [docs/context/team-workflow.md](../docs/context/team-workflow.md) | document |
| TSS sends switch state about every 1.2 s, so confirmation of a flip arrives up to 1.2 s after it. | [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#2-stream-protocol-udp-14141) | measured |
| Speech-to-text (Whisper small, stated as 2 GB RAM) and the local LLM (Gemma4 26B-A4B, about 20 GB RAM at Q4) run on "a team laptop". The proposal does not say whether vision shares that machine. | Proposal part D, Appendix C | document |
| The January 25 test panel is a cardboard mock-up. Test Week (May 16 to 20 in the proposal's schedule) uses NASA's UIA. | Proposal part E, Appendix D | document |
| Visual design, including how the highlight looks, belongs to a separate UI design team. | Repository owner | decided |

## 7. Undecided things that are the vision owner's to decide or raise

| Item | What is known |
|---|---|
| Frame transport and format | The proposal says UDP. The contract reserves binary WebSocket frames for camera data without defining them. Neither socket type is verified on the headset. |
| How `cv.*` results reach the headset | undecided (section 5). |
| Who writes the headset side: frame capture and drawing the highlight | undecided, and no document names who decides. Where the team's Unity project lives is also undecided (mission leads). |
| Coordinate frame for the overlay, and how it is aligned with the headset's world space | undecided; nothing exists on either side (section 5). |
| `cv.*` message shapes | The vision owner's to define. |
| How this module gets the current step on the laptop | undecided; between the backend and vision owners |
| Whether the proposal's models and methods bind | Not written anywhere (section 2). |
| Reference model of the panel | The proposal names a Blender model with fixed switch positions. No dimensions are in any source read for this file. |
| Cardboard mock-up for January 25 | No builder, drawing, scale or date in any document (section 3). |
| Training data collection | The proposal names annotated UIA and DCU images across angles and lighting. Sources hold one photo and one drawing of NASA's UIA. |
| Where training images and model weights are stored | undecided. Facts: this repository is public, has no `.gitattributes` and no Git LFS, and has no license file. |
| Laptop hardware | Not stated anywhere: no document says whether a team laptop with a GPU exists, its operating system, or whether it is the machine that holds the LLM. The proposal plans to measure peak RAM and GPU memory to determine it. |
| Numeric targets for accuracy, latency and overlay alignment | None in any document. |
| Ingress controls | No 2026-27 steps; placeholder file unwritten and unassigned (section 4). |
| Whether the DCU is in scope | The proposal's CV part speaks of the UIA switch; its ingress text says vision highlights "the relevant UIA/DCU switches" (part C); its fine-tuning data includes DCU images; its DCU mirror covers the DCU when it is out of the camera's view. Which DCU NASA uses is open (NASA question 7). |
| Which side of the UIA | EV-1 in the sample procedure. NASA question 8 is open. |

All decisions and open items: [docs/context/decisions.md](../docs/context/decisions.md). Whom to ask: root [AGENTS.md](../AGENTS.md), section 4, "People".

## 8. Suggestions for a first week

Suggestions only. The vision owner decides.

- Suggestion: look at NASA's UIA photo and drawing (section 3) and write down what a reference model still needs, starting with dimensions.
- Suggestion: before investing in models, find out through a build owner whether a camera frame can leave the shared headset and reach a laptop. No document records that this was tried.
- Suggestion: propose the first `cv.*` messages and a coordinate frame to the client owner as a pull request to the contract.

## 9. Constraints that come from outside this module

- The contract's transport and envelope (sections 2 and 3 of [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md)) are shared by every subteam's messages. Adding `cv.*` types is expected. Suggestion: propose changes in a pull request and ask the client owner to review.
- `procedures/*.json` and the schema are shared. Both planned engines are to run these files (neither is written yet). Suggestion: propose changes in a pull request.
- A detection does not mark a step complete. NASA has TSS provide the switch state, and the proposal has the procedure engine verify against it.
- The repository is public: no photos that show people, no contact details, no team roster.
