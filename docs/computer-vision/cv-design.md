# Computer vision design

Project: Lunar Lions, NASA SUITS 2026-27    Subteam: Computer Vision    Feature / Component: UIA switch highlight (laptop CV pipeline and headset overlay)

Owner: Computer Vision lead    Reviewers: mission leads, client owner (Henry He), Backend owner    Last updated: 2026-12-06

Status: Draft    Code / task link: https://github.com/HenryWashuHe/SUITS_PROCEDURE

Companion pages: [UI/Client design](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/client/ui-client-design.md), [headset ↔ backend contract](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/backend/headset-backend-contract.md), [egress procedure](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/procedures/egress.json), [proposal's CV commitments](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/context/proposal.md#4-computer-vision-every-commitment).

## 1. Overview & Problem

**One-sentence summary:** We are building a laptop CV pipeline that finds the UIA panel in the HoloLens camera image, works out where each switch is, and tells the headset where to draw a highlight on the switch the current procedure step needs.

**Problem / motivation:**

- During egress the crew member works through 10 UIA steps on 4 distinct controls (O2 vent, depress pump, O2 supply, EMU power), in low light and with gloves. Ingress adds more once its steps are written. A highlight on the right switch cuts search time and wrong-switch errors.
- The proposal commits the team to this highlight, and Test 3 (Jan 25) measures CV switch identification accuracy.

**Context:**

- The laptop backend runs the procedure engine and names the target switch for each step (`target` in the procedure file).
- TSS stays the authority for switch state. CV points at the switch; it never marks a step complete.
- The headset client (Henry's design) owns panels, MVVM layers and the link to the laptop. CV plugs into it through `cv.*` messages.
- This design follows the proposal's CV commitments (part B, "UIA Recognition with Computer Vision"; parts C and E). Where the proposal names a method, this design uses it. The one change in scope, DCU highlighting as a stretch goal, is listed in section 9.

## 2. Goals, Requirements & Scope

**Primary goal:** On every UIA step, the crew member sees the target switch highlighted on the panel: baseline switch identification measured at Test 3 (Jan 25), the highlight on the cardboard UIA by Mar 14, and on NASA's UIA at Test Week.

**Must-have behavior:**

1. Identify the UIA panel in the headset camera image with YOLO26x-seg, in room light and low light with a head lamp.
2. Detect and track the target switch with YOLO26 Nano.
3. Estimate the panel's pose with OpenCV PnP against a Blender model of the panel with fixed switch positions.
4. Highlight the step's target switch, anchored on the physical switch through the model overlay, following the crew member's movement. Hide it within 1 s when tracking is lost. The checklist stays.
5. Highlight the switch in the wrong position when the engine reports a `deviation.control`; the engine raises the warning.
6. Cover egress and ingress.
7. Switch from the cardboard UIA to NASA's UIA by swapping one Blender model and its layout file and fine-tuning, not by changing code.

**Stretch goal:** During ingress, highlight DCU switches when the DCU is in the camera's view (proposal part C). The DCU mirror covers the DCU otherwise (part B).

**Constraints:**

| Constraint | Value |
| --- | --- |
| Platform | HoloLens 2, Unity 2022.3.62f2, MRTK3, UWP ARM64; inference on a team laptop (the HoloLens 2 cannot run real-time inference) |
| Timing | TSS confirms a flip about every 1.2 s; highlight follows head motion at display rate |
| Conditions | Low light at Test Week, head-mounted flashlights, reflective clear cover on NASA's panel |
| Development | One shared HoloLens; Mac editor; builds through the Windows VM; code written with Claude Code |
| Schedule | Start Dec 24 (winter break, reduced pace); models ready Jan 17; Test 3 Jan 25; done Mar 14 with the client's M3 |

**Out of scope**, or living elsewhere:

| Item | Where it lives |
| --- | --- |
| Look of the highlight | UI design team |
| Step order and step verification | Procedure engine, against TSS |
| DCU switches outside the camera's view | Client's DCU mirror |

**Definition of success:** Test 3 reports a baseline CV switch identification accuracy on the cardboard UIA. By Mar 14 the highlight lands on the right switch for every egress and ingress step, in normal and low light, and the validation passes alongside the client.

## 3. Proposed Architecture & Data Flow

The pipeline runs camera capture on the headset, detection and pose on the laptop, and drawing back on the headset.

**How it works:**

1. The headset captures a camera frame with its camera pose, JPEG-compresses it, splits it into chunks and streams it to the laptop over UDP, with a `frame_id`. If a chunk is lost, the laptop drops that frame; the 1 s hide rule covers a run of dropped frames.
2. Stage 1: YOLO26x-seg segments the UIA panel. The panel's 4 corners are taken from the mask outline (OpenCV `approxPolyDP` to a quadrilateral), refined by fitting lines to the mask edges, and smoothed across frames.
3. Stage 2: YOLO26 Nano detects and tracks the switches inside the panel region, with their lever positions.
4. OpenCV `solvePnP` (IPPE, for a flat panel) matches the 4 corners to the panel's Blender model and returns the panel's pose relative to the camera. The Blender model is built from measurements of the panel; its corner and switch coordinates are exported to a layout file (`uia_cardboard.json`, later `uia_nasa.json`) that the pipeline loads. Each switch's 3D position comes from that file through the pose, and the switch detections confirm it. Identity never depends on reading labels.
5. The laptop sends `cv.detection` as JSON over the WebSocket, with every switch's position, the `frame_id` and `age_ms`. The engine's current step names which switch is the target.
6. On the headset, `SwitchHighlightViewModel` converts the result from OpenCV axes to Unity axes, combines it with the stored camera-to-world pose for that frame, and places the highlight on the target switch.

As a stretch goal, the DCU follows the same path with its own Blender model and layout file when it is in view.

**Main modules / responsibilities:**

| Layer | Modules | Owns |
| --- | --- | --- |
| Headset capture | `CameraFrameSource` | Frames, camera pose per frame, UDP sending to the laptop |
| Laptop CV | Panel segmentation model, switch model, pose solver, layout loader | Panel pose and switch positions per frame |
| Reference models | Blender model of each panel (cardboard UIA, NASA UIA, DCU), exported to its layout file | Corner and switch coordinates |
| Laptop service | `cv` service on the backend link | `cv.status`, `cv.detection`; reads the current step from the engine |
| Headset view model | `SwitchHighlightViewModel` | Which switch to highlight, where, and whether to hide it |
| Headset view | Highlight prefab (UI kit `WorldLabel` style) | Drawing only |

The laptop code is plain Python and runs on recorded video with no headset. The view model sits in Henry's engine-free assembly and is unit-tested on a Mac like the rest of the client.

**Key assumptions:**

- The headset can send camera frames and their camera pose over UDP from a Unity capture component (`PhotoCapture`, `VideoCapture` or the UWP `MediaCapture` API). Which one works on device is settled in phase 4.
- The cardboard UIA keeps NASA's switch layout closely enough for one model to transfer with fine-tuning.

## 4. Interfaces & Integration Contract

**Inputs:**

| Source | Data | Frequency | Units |
| --- | --- | --- | --- |
| Headset camera, over UDP | Frame, camera pose, `frame_id` | 5–10 frames/s (proposed; frame rate is a tuning variable) | Pixels; meters in Unity world space |
| Procedure engine | Current step and its `target` (`device`, `control`, `position`); `deviation.control` | On change | Procedure names, e.g. `uia.o2_vent` |
| Layout file (exported from the Blender model) | Panel corners and each switch's position on the panel | Loaded once | Meters, panel frame |

**Outputs**, JSON over the WebSocket:

| Destination | Data | Example |
| --- | --- | --- |
| Headset | `cv.detection`: tracked flag, panel pose, switch positions, target control, `frame_id`, `age_ms` | `{"tracked": true, "target": "uia.o2_vent", "frame_id": 812, "age_ms": 140}` |
| Headset | `cv.status`: model loaded, frame rate, last error | `{"ready": true, "fps": 8}` |
| Laptop | `cv.control` from the headset: start, stop, choose layout | `{"cmd": "start", "layout": "uia_cardboard"}` |

All messages use the contract's envelope (`v`, `type`, `seq`, `ts`, `payload`). They are added to the reserved `cv.*` namespace through a pull request to the contract, reviewed by Henry.

**Failure behavior:**

| Condition | Behavior |
| --- | --- |
| Panel not found, or result older than 1 s | Highlight hidden; checklist and DCU mirror unchanged |
| Laptop lost (headset takes over) | Highlight unavailable, as the contract states; procedure continues |
| Corners found but pose error high | Result dropped, not shown |
| Switch detection disagrees with TSS | TSS wins; CV result logged for tuning |
| EV flips the wrong switch | The engine raises the warning; CV highlights the switch named in `deviation.control` |

**Performance budget (proposed):** capture to highlight under 500 ms; highlight within 2 cm of the switch at arm's length.

## 5. Implementation Approach & Trade-offs

**Approach:**

- **Models ready before Test 3:** the first models are trained over winter break on Blender renders and photos of the cardboard UIA, so Test 3 can measure switch identification on Jan 25.
- **Geometry over recognition:** a switch's identity comes from its place on the panel's Blender model, so the system never needs to read small labels in low light.
- **Layout as data:** one Blender model and one exported layout file per panel; moving to NASA's UIA is a new model, a new file and a fine-tune.
- **Benchmark, then pick the smallest:** benchmark the Nano, Small and Extra-Large YOLO26 variants and choose the smallest that meets the accuracy and latency targets. Tune input resolution, model size, frame processing rate and quantization. Measure peak RAM and GPU memory on the inference laptop to set its hardware requirements.
- **Training data:** fine-tune on annotated UIA and DCU images across angles and lighting conditions: Blender renders, photos of the cardboard panels, then Test 3 frames.
- **Built with Claude Code:** code is generated and reviewed by the team; hours in section 8 count hands-on work such as modelling, labelling and device tests.

**Reuse vs. build:**

| Reuse | Build |
| --- | --- |
| Ultralytics YOLO26, OpenCV `solvePnP` and `approxPolyDP`, Blender, Unity camera capture, MRTK3, Henry's backend link and UI kit | Blender models and layout files, labelled dataset, fine-tuned models, UDP frame sender and receiver, `cv` service, `cv.*` messages, `SwitchHighlightViewModel`, highlight prefab |

**Alternatives considered:**

1. *Corner keypoint model in place of segmentation.* Not used: the proposal names YOLO26x-seg for the panel. The benchmark compares segmentation sizes only.
2. *Inference on the headset.* Rejected: the HoloLens 2 cannot run these models in real time.
3. *Spatial anchors placed by hand, no CV.* Rejected as the main path: it needs manual setup each run and cannot follow the panel if it moves; kept as a fallback for demos.

**Decision & rationale:** The proposal's pipeline: YOLO26x-seg for the panel, YOLO26 Nano for the switch, PnP against a Blender model, inference on the laptop, frames over UDP, results as JSON over WebSocket, drawing on the headset.

## 6. Dependencies & Integration Plan

**Upstream dependencies:**

- Procedures team: cardboard UIA (and a DCU mock-up for images) built and measured early in winter break.
- Client owner (Henry): headset build path (his M2, Jan 24), `IBackendLink`, UI kit `WorldLabel`.
- Backend owner: the `cv` service on the laptop link; current step from the engine. If the laptop engine is not ready by Jan 24, the `cv` service follows the step from the headset's `procedure.state`.
- Build owners: `WebCam` capability added to the headset build.

**Downstream consumers:** The crew member; the procedure panel (target switch); Test 3 and later test scoring.

**Coordination needed:**

- Henry: `cv.*` messages, reviewed as a contract pull request before Jan 19; the highlight view model.
- UI design team: how the highlight looks.
- Mission leads: laptop that runs CV alongside the assistant; CV work during winter break.

**Integration plan**, matched to the client's milestones:

| When | Client (Henry) | CV |
| --- | --- | --- |
| Jan 17 | – | First panel and switch models scored offline |
| Jan 24 | M2: headset build with real TSS | Frames over UDP from that build; `cv.detection` out on the laptop |
| Jan 25 | Team egress and ingress test | Baseline switch identification accuracy measured; every frame recorded for retraining |
| Mar 6 | – | Highlight shown in the headset |
| Mar 7 | – | CV re-test on the cardboard UIA |
| Mar 14 | M3: validation and handoff | CV validated and handed off with the client |

## 7. Testing & Acceptance Criteria

**Unit / component tests:**

- Corner extraction: a known mask returns its 4 corners.
- Pose solver: synthetic corners from a known pose return that pose.
- Layout loader: every egress and ingress `target` on the UIA has a position in the layout file.
- `SwitchHighlightViewModel` (on a Mac): right switch for a given step; hidden when `tracked` is false or the result is older than 1 s; deviation switch shown when reported.
- Axis conversion: OpenCV to Unity axes checked against a known pose.

**Edge / failure cases:**

- Low light with a head lamp; glare on the cover.
- Panel partly blocked by a glove or out of frame.
- Steep viewing angles and close range.
- Laptop loss mid-step.
- Lost UDP chunks.

**Integration test:** Run egress and ingress on the cardboard UIA with the headset, laptop engine and TSS. At each step, check the highlight is on the target switch, then flip it and see TSS advance the step.

**Metrics / validation:** Panel detection recall, switch identification accuracy, overlay alignment error, end-to-end latency, plus peak RAM and GPU memory on the inference laptop for each model variant benchmarked.

**Acceptance criteria** (the proposal names the metrics but no numbers; these targets are proposed):

1. At the Mar 7 re-test, on the cardboard UIA: panel found in at least 95% of frames where it is in view; correct switch identified for at least 95% of UIA steps. Test 3 (Jan 25) records the same measures as a baseline.
2. Live, on the cardboard UIA: the highlight lands on the target switch for all 10 egress UIA steps and every ingress step, in normal and low light, and, as a stretch goal, DCU switches when the DCU is in view.
3. Capture to highlight under 500 ms; overlay within 2 cm at arm's length.
4. With tracking lost or the laptop disconnected, the highlight is hidden within 1 s and the procedure continues.

## 8. Milestones & Deliverables

CV runs Dec 24 to Mar 14, in 138 person-hours, and finishes with the client's M3. Winter break (Dec 24 to Jan 17) is reduced pace; finals (Dec 15 to 23) have no CV work. Hours assume Claude Code writes the code; modelling, labelling, device work and tests are hands-on. Training run time is not counted.

| Phase | Dates | Work | Hours |
| --- | --- | --- | --- |
| 1. Reference models | Dec 24–Jan 3 | Blender models of the cardboard UIA and the DCU from measurements; export layout files; render synthetic training images at many angles and lighting | 14 |
| 2. Images and labelling | Jan 4–10 | Photograph the cardboard UIA and DCU at many angles and distances, in normal and low light; label panel masks and switches, with model pre-labels | 20 |
| 3. First models, benchmark and pose | Jan 11–17 | Fine-tune YOLO26x-seg (panel) and YOLO26 Nano (switch); benchmark Nano, Small and Extra-Large; corner extraction, corner refinement (line fit to mask edges), smoothing across frames and `solvePnP`; score offline | 18 |
| 4. Streaming and live pipeline | Jan 19–24 | Laptop environment; `WebCam` capability; frames and camera pose over UDP from Henry's M2 build, JPEG-compressed and split into chunks; `cv.*` messages in the contract; `cv.detection` out; current step from the engine | 17 |
| 5. Test 3 | Jan 25 | Measure baseline switch identification accuracy; record every frame for retraining | 6 |
| 6. Retrain and tune | Jan 26–Feb 13 | Label Test 3 frames; retrain; tune resolution, frame rate and quantization; measure RAM and GPU memory | 18 |
| 7. Highlight in headset | Feb 14–Mar 6 | Headset handling of `cv.*` messages; `SwitchHighlightViewModel`; axis conversion; highlight prefab on device; DCU highlight (stretch goal) | 22 |
| 8. CV re-test | Mar 7 | Full egress and ingress on the cardboard UIA, scored against section 7 | 7 |
| 9. Fixes and validation | Mar 8–14 | Fix what the re-test finds; low-light tuning; deviation highlight; handoff notes | 16 |
| **Total** |  |  | **138** |

| Milestone | Date | Deliverable | Done when |
| --- | --- | --- | --- |
| CV-M1, offline models (checkpoint, no pass bar) | Jan 17 | Panel and switch models; pose solver; benchmark results | Switch identification scored on held-out photos and the scores reported |
| CV-M2, live on laptop | Jan 24 | UDP frames from Henry's M2 build; `cv.detection` out | Frames from the headset produce detections on the laptop |
| CV-M3, Test 3 | Jan 25 | Baseline accuracy measured at the test | Baseline on the criterion 1 measures scored and reported |
| CV-M4, highlight on device | Mar 6 | Live pipeline and headset highlight | Highlight lands on the target switch in the lab |
| CV-M5, validation and handoff | Mar 14, with client M3 | Re-test results, fixes, documentation | Criteria 1 to 4 pass |

## 9. Risks, Open Questions & Decisions

**Top risks** (risk → impact → mitigation):

1. The cardboard UIA is not ready early in winter break. → Too few real images before Test 3. → Start from Blender renders and NASA's UIA photos in the TSS repository; add cardboard photos as soon as it exists.
2. Henry's M2 build or UDP streaming is late. → No live frames at Test 3. → Record Test 3 with the headset's own capture and run the same models on the recording the same day, so accuracy is still measured at Test 3.
3. Winter break is reduced pace. → Models not ready by Jan 17. → Phases 1 and 2 are modelling and photos, which need no headset; keep the first models small.
4. Low light and glare lower accuracy. → Wrong or missing highlight. → Low-light photos from phase 2 and Test 3; the highlight hides rather than guesses.
5. NASA's UIA differs from the cardboard one. → Rework at Test Week. → Layout as data; fine-tune on NASA images when available.

**Open questions:**

| Question | Who can unblock | By |
| --- | --- | --- |
| Cardboard UIA and DCU mock-up: builder and measurements | Procedures team | Dec 23 |
| Laptop for CV, shared with the assistant or separate | Mission leads | Jan 19 |
| `cv.*` message shapes | Henry and Backend owner | Jan 19 |

**Change from the proposal:** Proposal part C says CV highlights "UIA/DCU" switches during ingress. This design makes DCU highlighting a stretch goal. The DCU sits on the chest and is in the camera's view only when the crew member looks down, and the DCU mirror (part B) already covers it. DCU images stay in the training data, so the stretch goal can be added without retraining.

**Decisions needed from leads:**

1. Approve the proposed accuracy and latency targets in section 7.
2. Approve CV work during winter break so models are ready for Test 3.
3. Approve DCU highlighting as a stretch goal.
4. Name owners for each CV milestone.

## Design Review Checklist

☑ Problem and scope are clear    ☑ Requirements are measurable

☐ Architecture diagram is included    ☑ Inputs and outputs are explicitly defined

☑ Integration dependencies are identified    ☑ Tests and pass/fail criteria are defined

☐ Milestones have owners and dates (owners to assign)    ☑ Open questions are surfaced

Reviewer feedback / decision: pending

## References & Links

- [UI/Client design (Henry)](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/client/ui-client-design.md)
- [Headset ↔ backend contract](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/backend/headset-backend-contract.md)
- [Egress procedure as data](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/procedures/egress.json)
- [Computer vision module notes](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/computer-vision/AGENTS.md)
- [Proposal's CV commitments, collected](https://github.com/HenryWashuHe/SUITS_PROCEDURE/blob/main/docs/context/proposal.md#4-computer-vision-every-commitment)
- [TSS source and UIA photos](https://github.com/SUITS-Techteam/TSS2027)
- [Blender](https://www.blender.org/), [Ultralytics YOLO](https://docs.ultralytics.com/), [OpenCV solvePnP](https://docs.opencv.org/4.x/d5/d1f/calib3d_solvePnP.html)
- NASA SUITS FY27 Mission Description; Lunar Lions proposal, parts B, C and E
