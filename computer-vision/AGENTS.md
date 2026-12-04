# Computer vision module: context for coding agents

Read the root [AGENTS.md](../AGENTS.md) first. This file holds only what is specific to computer vision.

How statements are marked here:

| Mark | Meaning |
|---|---|
| seen | Read by the author of this file from an image, on 2026-12-04. Section 3 says which image. |
| measured | Observed on a locally built TSS, as recorded in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md). |
| document | Stated in a document only: the proposal, NASA's mission description, or a repository document. |
| proposal | A draft that its counterpart may accept or change. |
| undecided | Nobody has decided. |

Abbreviations: CV (computer vision), TSS (NASA's Telemetry Stream Server), UIA (Umbilical Interface Assembly, the airlock switch panel), DCU (Display and Control Unit, the switch unit on the suit's chest), EMU (the suit, in NASA's panel labels), EVA (extravehicular activity, the spacewalk), EV (the crew member doing it), HMD (head-mounted display), HITL (human-in-the-loop test), UWP (Universal Windows Platform, the HoloLens app type), PnP (Perspective-n-Point pose estimation), CAPCOM (the ground operator role in NASA's procedures).

## 1. Purpose and status

- This folder is for the code that finds the UIA panel in the headset camera image and locates the switch the current procedure step needs, so the headset can highlight it.
- Per the proposal it runs on a laptop, not on the headset.
- Status: empty, no code. Owner: to assign. Language, framework and file layout are the vision owner's choice. The design belongs in the Computer Vision tab of the team's Design Docs file, which is still an empty template.

The repository owner (Henry He) works on the headset client only and does not prescribe this module's internals.

NASA does not require computer vision. The mission description lists it as one option for egress ("a text checklist, computer vision, voice commands, none of, or a combination of those listed"), and no SHALL requirement names it. The highlight is a commitment of the team's proposal. NASA requirements: [docs/context/mission.md](../docs/context/mission.md).

## 2. What the proposal committed to

From the proposal's part B, "UIA Recognition with Computer Vision", unless another part is named. The same statements with every other part of the proposal that mentions vision: [docs/context/proposal.md, section 4](../docs/context/proposal.md#4-computer-vision-every-commitment).

| Topic | Commitment |
|---|---|
| Purpose | CV highlights the correct UIA switch during egress and ingress. |
| Where inference runs, and why | On a laptop, because the HoloLens 2 cannot run real-time inference. |
| Frames to the laptop | Headset camera frames stream over UDP to the laptop. |
| Detections back | Detections return to Unity as JSON over WebSockets. |
| Stage 1 | Identify the panel with YOLO26x-seg. |
| Stage 2 | Detect and track the target switch with YOLO26 Nano. |
| Model selection | Benchmark the Nano, Small and Extra-Large variants and choose the smallest that meets the accuracy and latency targets. The proposal states no numeric targets. |
| Tuning | Input image resolution, model size, frame processing rate and quantization, to balance compute cost, accuracy and latency. |
| Pose estimation | OpenCV PnP against a Blender model of the panel with fixed switch positions. |
| Which switch | The procedure engine identifies the switch needed for the current step. |
| Highlight | Anchored on the physical switch using the model overlay. It follows the EV's movement and frame. |
| Tracking lost | The highlight is hidden. The checklist stays available. |
| After the EV acts | The procedure engine verifies the switch change against the UIA or DCU field in TSS before advancing. A wrong switch triggers a warning. Vision does not decide this. |
| Fine-tuning data | Annotated UIA and DCU images across different angles and lighting conditions. |
| Measurements | Panel detection recall, switch identification accuracy, overlay alignment error, end-to-end latency, and peak RAM and GPU memory on the inference laptop (to determine hardware requirements). |
| References cited | Ultralytics YOLO26 documentation; OpenCV 4.13.0 PnP documentation. |

The test that measures it (part E and Appendix D): HITL test 3, "Egress and Ingress", on January 25. Participants complete the UIA procedures on a cardboard UIA mock-up. Measured: completion time, skipped or incorrect steps, and computer vision switch identification accuracy.

Three more points from other parts:

- The DCU mirror stands in for the vision highlight when the DCU is outside the camera's view (part B, DCU UI Mirror). The ingress text says vision highlights "the relevant UIA/DCU switches" (part C), while the CV part speaks of the UIA switch only.
- The proposal's schedule table has no computer vision column. Its Geology column lists "EV camera capture" for Sprint 2, Nov 8 to 21 (Appendix D).
- Other uses of the headset camera in the proposal: geology photos with sharpness and brightness checks, a picture sent to the voice assistant on request, and terrain roughness from HMD imagery for path planning (parts B and D).

## 3. The physical panel

Images used, all NASA's:

| Image | What it is |
|---|---|
| `documents/peripherals/uia.jpeg` in the [TSS repository](https://github.com/SUITS-Techteam/TSS2027/tree/main/documents/peripherals) | Frontal photo of a physical UIA, taken in room light |
| UIA drawing on page 5 of the [FY27 mission description](https://www.nasa.gov/wp-content/uploads/2026/08/fy27-nasa-suits-mission-description.pdf) | Line drawing of the same layout, 468 × 535 pixels in the PDF |
| `documents/peripherals/dcu.jpeg`, `dcu_front_new.jpg`, `dcu_top_new.jpg` | Three photos of a physical DCU |

### UIA toggles

Ten toggles (seen in both images). TSS models six of them (measured, [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#3-uia-and-dcu-data)). Every toggle has one label printed above the lever and one below. Order is left to right within each row.

| Row | Label on the panel | Above / below | Side | TSS key | Normalized name |
|---|---|---|---|---|---|
| Top, WATER band | EMU PWR (far left; "EMU" indicator above, "PWR" below) | ON / OFF | Left column, above the EV-1 connector | `uia.eva_power` | `uia.emu_power` |
| Top, WATER band | WATER SUPPLY | OPEN / CLOSE | EV-1 | `uia.eva_water_supply` | `uia.water_supply` |
| Top, WATER band | WATER WASTE | OPEN / CLOSE | EV-1 | `uia.eva_water_waste` | `uia.water_waste` |
| Top, WATER band | WATER SUPPLY | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Top, WATER band | WATER WASTE | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Top, WATER band | EMU PWR (far right) | ON / OFF | Right column, above the EV-2 cover | not modelled by TSS | |
| Middle, OXYGEN band | OXYGEN EMU-1 | OPEN / CLOSE | EV-1 | `uia.eva_oxy` | `uia.o2_supply` |
| Middle, OXYGEN band | OXYGEN EMU-2 | OPEN / CLOSE | EV-2 | not modelled by TSS | |
| Bottom, centre | O2 VENT | OPEN / CLOSE | Centre, under neither EV label | `uia.oxy_vent` | `uia.o2_vent` |
| Bottom, centre | DEPRESS PUMP PWR | ON / OFF | Centre, under neither EV label | `uia.depress` | `uia.depress_pump` |

- TSS reports 1 for OPEN or ON and 0 for CLOSED or OFF. All UIA toggles are up for OPEN or ON (reference section 7).
- Reset position: NASA's 2025-26 EV procedure has CAPCOM "Reset all UIA switches to Down Position" and "Reset all DCU switches to Back Position" before the run. [procedures/egress.json](../procedures/egress.json) takes its `initial` values from that: every UIA control `CLOSED` or `OFF`.
- Our procedure names are `CLOSED` and `OFF`; the panel prints "CLOSE".

Other features on the panel face (seen in both images unless noted):

- A wide title plate across the top with "UIA" in large letters and a yellow and black CAUTION label to its left.
- A round "WASTE WATER PORT" between the EV-1 and EV-2 water toggles.
- Between the two OXYGEN toggles: a red ring with a hatched red tag, and below it a gauge labelled "EMU O2 SUPPLY PRESS".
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
- The text on the red tag next to the red ring.
- The gauge scale, beyond "PSI X 100" in the photo.
- Any dimension. No source opened for this file gives the panel's size or the spacing of the switches, so a reference model needs a measurement or NASA's answer.

Open question that changes the target: the scenario has two crews and the UIA has an EV-1 and an EV-2 side. Whether a team may be on the EV-2 side is question 8 in [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md).

The January test uses a cardboard mock-up of the UIA (proposal part E), not NASA's unit.

### DCU

What the photos show (seen):

- A white trapezoid housing with three toggles on each slanted side, six in all.
- Front face: a round NASA SUITS badge, slanted vent slots under it, and a round clear push button at the lower right. `dcu_front_new.jpg` also shows a round socket at the lower left and the unit strapped to a black chest harness.
- `dcu_top_new.jpg` is a view from above with labels printed beside the levers. One side: "PRI CO2 SEC", "OPEN PUMP CLOSE", "PRI FAN SEC". Other side: "SEC BATT PRI", "SEC OXY PRI", "LOCAL BATT UMB".
- In `dcu.jpeg` the levers carry paper flags. Readable: "FAN" and "PUM" on one side, "BAT" and "OXY" on the other. The third flag on each side is not readable.
- The mission description (page 8) has a small DCU photo with printed labels that are not legible at the document's resolution.

NASA's DCU photos and TSS disagree about the switches:

| Switch | Photographed DCU | TSS, its web page and the FY27 mission description |
|---|---|---|
| BATT | Two switches: LOCAL / UMB and PRI / SEC | One switch: LOCAL / UMB |
| OXY | PRI / SEC | PRI / SEC |
| COMM | None | A / B |
| FAN | PRI / SEC | PRI / SEC |
| PUMP | OPEN / CLOSE | OPEN / CLOSE |
| CO2 | PRI / SEC | Mission description: A / B. TSS web page: PRI / SEC. |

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
- The current step is `step_id` in `procedure.state` (contract section 4.3). Look the step up in the procedure file to get its `target`.
- A control in the wrong position is reported as `deviation.control` in `procedure.state`, for example `uia.water_supply`.

Targets in [procedures/egress.json](../procedures/egress.json), 26 steps (counted by script on 2026-12-04):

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
- This is NASA's sample procedure and is "subject to change as we approach Test Week" (mission description, section 2c). No ingress procedure is published yet. Expect the control list to change ([docs/shared/tss-reference.md](../docs/shared/tss-reference.md#7-nasa-documents-inside-the-tss-repository)).
- On the laptop, how this module learns the current step from the procedure engine is undecided. When the headset has taken over the procedure, the laptop uses the headset's state for computer vision (contract section 6).

## 5. What vision gives back, and how

What exists (proposal by the client owner, [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md)):

- One WebSocket between headset and laptop. The laptop is the server. One JSON object per text frame (section 2).
- Every message has the same envelope (section 3):

  ```json
  { "v": 1, "type": "<namespace>.<name>", "seq": 412, "ts": 1795305600.25, "payload": {} }
  ```

- The namespace `cv.*` is reserved for Computer Vision. No `cv.*` message is defined. The shapes are the vision owner's to define, following section 3 (section 8, last row).
- Rules that already apply to any new message (section 3): receivers ignore unknown types and unknown fields; adding a type or a field is not a breaking change; state messages are full snapshots, never deltas; ages are sent as `age_ms` measured by the sender, because the two clocks are not synchronized.
- Binary WebSocket frames are "reserved for audio and camera data and are not defined" (section 2).
- On the headset, a feature will receive its messages through `IBackendLink.Subscribe("cv.", handler)` ([docs/client/client-api.md](../docs/client/client-api.md)). The interface is designed; the class is not written.

What the client will need from a detection, in plain terms. The format is not defined here.

- Which control it is, in the same names the procedure files use (section 4).
- Where it is, in a coordinate frame both sides agree on.
- How confident the detection is.
- When the frame was taken, or how old the result is.
- Whether the panel is tracked right now, since the proposal hides the highlight when tracking is lost.

TSS, not vision, is the authority for whether a switch was flipped. NASA: "The UIA’s switch state will be provided by the Telemetry Stream Server (TSS)." The proposal has the procedure engine verify every change against TSS before advancing.

When the headset loses the laptop it runs standalone, and the vision highlight is unavailable (contract section 6).

## 6. Constraints from the platform and conditions

| Constraint | Source | State |
|---|---|---|
| The HoloLens 2 cannot run the models on device in real time, so inference is on a laptop. | Proposal part B | document |
| The app is a UWP ARM64 build (Unity 2022.3.62f2, MRTK3). Camera access needs the `WebCam` capability. | [docs/client/ui-client-design.md](../docs/client/ui-client-design.md) section 2; [docs/client/ui-kit.md](../docs/client/ui-kit.md) section 1 | document; not tried on the headset |
| The team's setup guide lists the capabilities Microphone, SpatialPerception, InternetClient and PrivateNetworkClientServer. `WebCam` is not in that list. | Team setup guide, see [docs/context/team-workflow.md](../docs/context/team-workflow.md) | document |
| UDP and WebSocket sockets have not been verified on the HoloLens. | [client/README.md](../client/README.md), "Not yet checked"; repository owner | not verified |
| Test Week is in low light. "The testing will occur under low light conditions". | Mission description, section 2 | document |
| EVs wear head-mounted flashlights, because the HoloLens cannot detect its surroundings in low light. | Proposal part B | document |
| The team has one HoloLens 2. Everyone develops on a Mac in the Unity editor; one or two build owners build and deploy through a Windows 11 VM. | Proposal part F; team setup guide, see [docs/context/team-workflow.md](../docs/context/team-workflow.md) | document |
| TSS sends switch state about every 1.2 s, so confirmation of a flip arrives up to 1.2 s after it. The client's budget from flip to step change is 2.0 s. | [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#2-stream-protocol-udp-14141); [docs/client/ui-client-design.md](../docs/client/ui-client-design.md) section 4 | measured; budget is a design value |
| The client's frame-rate budget is 60 fps, and its display view is 43° × 29°. | [docs/client/ui-client-design.md](../docs/client/ui-client-design.md) sections 2 and 4 | document |
| The EV wears gloves. | [docs/client/ui-client-design.md](../docs/client/ui-client-design.md) section 2 | document; hand tracking with gloves is not verified |
| Speech-to-text (Whisper small, about 2 GB RAM) and the local LLM (Gemma4 26B-A4B, about 20 GB RAM at Q4) run on "a team laptop". The proposal does not say whether vision shares that machine. | Proposal part D, Appendix C | document |
| The January 25 test panel is a cardboard mock-up. Test Week (May 16 to 20) uses NASA's UIA. | Proposal part E, Appendix D | document |
| Visual design, including how the highlight looks, belongs to a separate UI design team. | Repository owner | decided |

## 7. Undecided things that are the vision owner's to decide or raise

| Item | What is known |
|---|---|
| Frame transport and format | The proposal says UDP. The contract reserves binary WebSocket frames for camera data without defining them. Neither socket type is verified on the headset. |
| Who writes the headset side: frame capture and drawing the highlight | undecided. Where the team's Unity project lives is also undecided. |
| Coordinate frame for the overlay, and how it is aligned with the headset's world space | undecided |
| `cv.*` message shapes | The vision owner's to define. Add them to the contract by pull request. |
| How this module gets the current step on the laptop | undecided; between the backend and vision owners |
| Reference model of the panel | The proposal names a Blender model with fixed switch positions. No dimensions are in any source read for this file. |
| Training data collection | The proposal names annotated UIA and DCU images across angles and lighting. Sources hold one photo and one drawing of NASA's UIA. The January test uses a cardboard mock-up. |
| Laptop hardware | Not stated anywhere. The proposal plans to measure peak RAM and GPU memory to determine it. |
| Numeric targets for accuracy and latency | The proposal gives none. |
| Whether the DCU is in scope | The CV part speaks of the UIA switch; the ingress text and the fine-tuning data mention the DCU; the DCU mirror covers the DCU when it is out of view. Which DCU NASA uses is open (NASA question 7). |
| Which side of the UIA | EV-1 in the sample procedure. NASA question 8 is open. |

All decisions and open items: [docs/context/decisions.md](../docs/context/decisions.md).

## 8. Suggestions for a first week

Suggestions only. The vision owner decides.

- Suggestion: look at NASA's UIA photo and drawing (section 3) and write down what a reference model still needs, starting with dimensions.
- Suggestion: before investing in models, confirm with a build owner that a camera frame can be captured on the shared headset and reaches a laptop. Nothing about the camera or sockets has been tried on the device.
- Suggestion: agree with the client owner on the coordinate frame and on the list in section 5, then propose the first `cv.*` messages as a pull request to the contract.
- Suggestion: photograph the cardboard mock-up in low light with a head-mounted lamp early, since the January 25 test uses it.
- Suggestion: record the proposal's measurements (section 2) from the first prototype on, so model choices rest on numbers.
- Suggestion: fill the Computer Vision tab of the team's Design Docs file, so reviewers see the design before the code.

## 9. What not to do without the client owner

- Do not change the contract's transport or envelope (sections 2 and 3 of [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md)). Adding `cv.*` types is expected; propose them in a pull request.
- Do not change `procedures/*.json` or the schema. The headset code and both engines depend on them. Propose changes in a pull request.
- Do not let a detection mark a step complete. TSS decides that.
- Do not commit photos that show people, contact details or the team roster. The repository is public.
