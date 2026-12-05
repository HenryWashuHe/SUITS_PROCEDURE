# What the team told NASA it would build: the proposal

Source: the team's "Software Proposal for NASA SUITS 2027 Design Challenge" (27 pages, references accessed 2026-10-22). This page covers its Technical Section (parts A to G, pages 3 to 14) and Appendices C and D (page 27). That part of the PDF is in this repository as [proposal-technical-section.pdf](proposal-technical-section.pdf) (14 pages: the contents page, pages 3 to 14 and page 27), with Figure 8 of Appendix B (page 26, the mock-up of a procedure step on the display) as [proposal-appendix-b-fig8.png](proposal-appendix-b-fig8.png). The rest of the proposal (cover, outreach, administrative section, the other appendices) holds contact details and signatures and is left out because the repository is public; ask the mission leads for it.

How to read this page:

- It is a summary in this page's own words. Model names, protocols, metrics and numbers are the proposal's.
- A proposal is a plan written before development. It is what NASA was told, not what exists. Nothing on this page is built unless section 12 or another repository document says so.
- "Stated" means the proposal says it. The proposal reports no measurement of the team's own.
- Where later work in this repository changed or contradicted the proposal, section 12 lists it.
- For the module owners: sections 3 and 4 collect every backend and computer vision statement from all parts of the proposal. They describe commitments, not a design. How each module is built is its owner's decision.

Abbreviations: EVA (extravehicular activity), EV (the EVA crew member), POI (point of interest), TSS (NASA's Telemetry Stream Server), UIA (Umbilical Interface Assembly, the airlock switch panel), DCU (Display and Control Unit, the suit's chest switch unit), LLM (large language model), CV (computer vision), XRF (X-ray fluorescence spectrometer), HITL (human in the loop), C&W (caution and warning), SDR (NASA's software design review).

Contents: [1 System](#1-the-system-in-brief) · [2 Architecture figure](#2-architecture-figure-in-words) · [3 Backend](#3-backend-every-commitment) · [4 Computer vision](#4-computer-vision-every-commitment) · [5 AI assistant](#5-ai-assistant) · [6 Navigation](#6-navigation) · [7 Geology and payloads](#7-geology-and-scientific-payloads) · [8 User interface](#8-spacesuit-user-interface) · [9 Concept of operations](#9-concept-of-operations) · [10 HITL tests](#10-human-in-the-loop-tests) · [11 Schedule](#11-project-management-and-schedule) · [12 Differences](#12-where-the-repo-now-differs) · [13 Not stated](#13-what-the-proposal-does-not-say)

## 1. The system in brief

Proposal part A, Abstract.

- One interface for the EV: a HoloLens 2 passthrough AR display plus a voice assistant named Luna.
- The interface changes with the mission phase and shows only what that phase needs.
- Safety-critical functions run independently of the LLM: procedure progression, vital-sign warnings, pathfinding. Luna is a hands-free way to reach them.
- Egress and ingress: a rule-based procedure system checks each UIA and DCU switch state against TSS telemetry. CV highlights the target UIA switch. A virtual DCU mirror shows the chest controls.
- Navigation: an A* planner weighs distance, slope, illumination and predicted resource use. If the prediction says the EV cannot reach the next location, the system starts the return to the lander.
- At each POI: a task panel for camera deployment, geology sampling with XRF, the payload and teardown. It builds a sample record automatically.
- HITL testing runs from November through May.

## 2. Architecture figure in words

Proposal Appendix C (page 27). The figure has four boxes and three links.

| Box | Contents |
|---|---|
| Team laptop (central server) | Two parts: "Whisper small (speech to text)", then an arrow labelled "Text" to "Gemma4 26B-A4B (local LLM)". |
| HoloLens 2 (EV 1) | The team's headset. |
| TSS | NASA's server. |
| Second EV headset | Another crew member's headset. |

| Link | Protocol | Direction | Label |
|---|---|---|---|
| HoloLens 2 and laptop | WebSockets | Both ways | audio, responses, pins |
| TSS and laptop | UDP | Arrow points from TSS to the laptop | telemetry |
| Laptop and second EV headset | WebSockets | Both ways | pins, positions |

What the figure leaves out:

- No link between any headset and TSS. All telemetry reaches the headset through the laptop.
- The procedure engine, CV, the A* planner, the consumable model and the C&W monitor are not drawn.
- The camera frame path (section 4) is not drawn.

## 3. Backend: every commitment

The proposal uses "backend", "local backend", "central server" and "team laptop" without saying whether they are one program or one machine. This table lists each statement that places work on the laptop side, with the proposal part it comes from. B is "Software and Hardware Design Description", D is "Artificial Intelligence".

### TSS access

| Commitment | Part |
|---|---|
| The backend periodically retrieves data from TSS "through UDP requests": spacesuit telemetry, DCU, spectrometer, portable lunar camera, UIA and scientific payload hardware. | B, Suit Procedure |
| All of that data is available to the EV in the AR interface at any time. | B, Suit Procedure |
| The UI receives telemetry from TSS and procedure states from the procedure system. | B, Spacesuit User Interface |
| Real-time measurements (oxygen levels, heart rate, position, remaining resources) pass from TSS to the LLM as timestamped structured data. | D, AI Safety |
| Team members test against local copies of TSS forked from NASA's GitHub. | F |

### Procedure engine

| Commitment | Part |
|---|---|
| A rule-based engine guides and verifies the UIA and DCU procedures. | B, Suit Procedure |
| Every step is structured data: its instruction, the required action, the expected telemetry conditions. | B, Suit Procedure |
| For each step the backend compares actual UIA and DCU switch states, and other relevant TSS values, with the expected states, using conditional statements. | B, Suit Procedure |
| It tracks state changes and step order, so actions are completed in the correct sequence. | B, Suit Procedure |
| Wrong action or skipped earlier step: an alert on the headset names the incomplete or incorrect step and tells the EV how to correct it. The assistant can also say it. | B, Suit Procedure |
| When all required conditions are satisfied, the step is marked complete and the engine advances automatically. The AR checklist updates. | B, Suit Procedure |
| Validation is deterministic against TSS telemetry, not an LLM judgment. | B, Suit Procedure; D, AI Safety |
| The procedure engine tells CV which switch the current step needs, and verifies the switch change in the matching UIA or DCU field of TSS before advancing. | B, UIA Recognition |
| POI procedures use the same engine. A step with telemetry advances when the expected TSS state is met. A physical action without telemetry needs explicit EV confirmation. A photo step is confirmed when the image is saved. | B, Geology and Scientific Payloads |
| Asking for the next instruction does not bypass an unmet verification condition. | B, Geology and Scientific Payloads |
| If a required reading is unavailable or stale, the step stays unverified and the panel names the missing information. | B, Geology and Scientific Payloads |
| Payload procedures are structured data holding instructions, the relevant TSS fields and completion conditions, configured from NASA's procedures. One panel and one validation logic serve different instruments. | B, Geology and Scientific Payloads |
| Procedures are retrieved from stored mission instructions. Mission procedures, equipment specifications and task instructions are kept in a local, version-controlled database. | B, Geology; D, AI Safety |
| Before a POI is marked complete, the system checks that required steps, photographs, sample observations and XRF measurements are recorded. A return warning may interrupt: collected data is kept and unfinished tasks stay marked incomplete. | B, Geology and Scientific Payloads |

### Caution and warning

The proposal does not name the machine that does this comparison (section 13). The client design computes alerts on the headset; whether the backend computes any is open ([decisions.md](decisions.md), section 2).

| Commitment | Part |
|---|---|
| The system continuously compares suit telemetry (oxygen pressure, CO2 levels and heart rate are named) with predefined operating ranges. | B, Suit Procedure |
| A value outside its range raises a caution or warning on the AR interface, independently of the procedure engine, whatever the EV's current task. | B, Suit Procedure |
| Dedicated systems monitor oxygen levels, heart rate and resource consumption and raise prioritized visual and spoken warnings. | D, AI Safety |
| Alerts are read out ahead of routine instructions. | D, AI Safety |
| Alerts work independently of the LLM, so they still reach the EV when model inference is delayed or the connection to the laptop is unavailable. | D, AI Safety |
| Suit cautions and warnings stay active during POI work and ingress. | B, Geology; C |

### What runs independently of the LLM

Every item below is stated as computed or decided outside the LLM. The LLM may only read the result out.

| Item | Part |
|---|---|
| Procedure progression and completion conditions | A; D, AI Safety |
| Telemetry thresholds and alerts | A; D, AI Safety |
| Pathfinding and route feasibility | A; D, AI Safety |
| Consumable projections (the XGBoost model) | D, Predictive Resource Analysis |
| XRF comparison with earlier samples and threshold flags | B, Geology; D |
| Tool operations such as fetching a route, showing the next task or placing a pin: executed by backend functions, not generated by the LLM | D, Integration with EVA |

Also stated: actions that change the route or the mission plan need EV confirmation, and the LLM cannot override safety rules (D, AI Safety).

### Voice pipeline on the laptop

| Commitment | Part |
|---|---|
| The LLM is hosted on a team laptop on the local network, for offline operation. The HoloLens 2 cannot load a model of this size. | D, Overview |
| The headset records audio after the wake phrase "Hey Luna" or a button press, and streams it to the local backend over the local network. | D, Voice Assistant |
| On request it also takes a picture of the AR environment and streams it to the backend. | D, Voice Assistant |
| Speech to text: the small version of OpenAI's Whisper, on the laptop. Stated to use 2 GB of RAM. Quantized models are the fallback if responses are too slow. | D, Voice Assistant |
| LLM: Gemma4 26B-A4B, a tool-using model. Stated to use about 20 GB of RAM with Q4 quantization and to produce about 70 tokens per second (from a cited benchmark site). | D, Voice Assistant |
| The response streams back to the headset as text. The headset displays it and speaks it with the HoloLens 2's built-in Windows text to speech. | D, Voice Assistant |
| Each conversation turn is saved to a JSON context file to keep the history consistent. | D, Overview |
| The model's context: TSS telemetry, system data, location, prior chat history, and the outputs of the A* planner and the XGBoost model. | D, Voice Assistant |
| An external database and an orchestration system check model outputs. | D, Voice Assistant |
| The assistant reaches the navigation algorithm, the procedure engine and the AR display through a set of predefined callable tools. | D, Integration with EVA |

### Shared state through the central server

| Commitment | Part |
|---|---|
| A dropped pin is drawn on the local UI first, then synchronized with the central server so the other EV sees it. | B, EV Navigation |
| Pins are also stored on the device and stay available if the server connection drops. | B, EV Navigation |
| The backend compares each XRF reading with earlier samples and flags values that cross predefined concentration thresholds. | B, Geology |
| A second device streams a simulated second EV through the mock TSS in HITL test 6. | E |

## 4. Computer vision: every commitment

Main source: proposal part B, "UIA Recognition with Computer Vision". Other parts are named per row.

| Topic | Commitment | Part |
|---|---|---|
| Purpose | CV highlights the correct UIA switch during egress and ingress. | A; B |
| Where it runs | On a laptop. Stated reason: the HoloLens 2 cannot run real-time inference. | B |
| Frames in | Headset camera frames stream to the laptop over UDP. | B |
| Results out | Detections return to Unity as JSON over WebSockets. | B |
| Stage 1 | YOLO26x-seg identifies the panel. | B |
| Stage 2 | YOLO26 Nano detects and tracks the target switch. | B |
| Model source | Ultralytics YOLO26 (the proposal's reference 1). | G |
| Tuning variables | Input image resolution, model size, frame processing rate, quantization. Goal: balance compute cost, detection accuracy and real-time latency. | B |
| Model selection | Benchmark the Nano, Small and Extra-Large variants. Choose the smallest that meets the accuracy and latency targets. | B |
| Hardware sizing | Measure peak RAM and GPU memory on the inference laptop to set hardware requirements. | B |
| Pose | OpenCV estimates the panel's pose with Perspective-n-Point (PnP) against a Blender model of the panel with fixed switch positions (reference 2: OpenCV PnP documentation, v4.13.0). | B; G |
| Which switch | The procedure engine names the switch the current step needs. | B |
| Highlight | Anchored on the physical switch through the model overlay. It follows the EV's movement and the camera frame. | B |
| After the EV acts | The procedure engine verifies the change in TSS before advancing (reference 3: `data/EVA.json` in the TSS repository). CV does not decide that a step is done. | B; G |
| Wrong switch | An incorrect switch action triggers a warning. | B; C |
| Tracking lost | The highlight is hidden. The checklist stays available. | B |
| Training | Fine-tune the YOLO models on annotated UIA and DCU images across angles and lighting conditions. | B |
| Metrics to measure | Panel detection recall, switch identification accuracy, overlay alignment error, end-to-end latency. | B |
| DCU | The DCU mirror covers the DCU when it is outside the camera's view. Part C also says CV highlights "UIA/DCU" switches during ingress. | B, DCU UI Mirror; C |
| Test | HITL test 3 (Jan 25): participants run the UIA procedures on a cardboard UIA mock-up. One measure is CV switch identification accuracy. | E |
| Schedule | Table 1 has no CV column and no cell names CV. Two cells concern it: "EV camera capture" in the Geology column for sprint 2, and "cardboard UIA" in the Procedures column in the winter break row (section 11). | Appendix D |

Other camera uses in the proposal that are not assigned to CV by name:

- Geology photos: predefined sharpness and brightness thresholds, tuned in low-light testing, flag blurred or underexposed photos for retaking (B, Geology Sampling). Which machine computes this is not stated.
- The assistant can receive a picture of the AR environment on request (D, Voice Assistant).
- The A* planner replans "when new hazards are detected" and uses terrain roughness "from HMD and Rock Yard imagery" (B, EV Navigation). How hazards are detected is not stated.

## 5. AI assistant

Proposal part D. The laptop-side pipeline is in section 3.

| Area | Proposal |
|---|---|
| Role | "Luna": voice-activated, agentic, aware of mission phase and remaining tasks. Uses TSS telemetry, EV location, mission progress and system status. |
| Activation | Wake phrase "Hey Luna" detected on the microphone, or a button in the HoloLens 2 interface. |
| Speech to text | Whisper small on the laptop. Chosen for robustness to background noise. Also transcribes the geology observations the EV dictates. |
| LLM | Gemma4 26B-A4B on the laptop, chosen because it runs at conversational speed on one laptop. |
| Speech out | HoloLens 2 built-in Windows text to speech, plus a transcript on the UI. |
| Answer style | Short, direct phrases. For a direct data question the answer has the form "Oxygen Level: X". Reached by fine-tuning and prompt engineering. |
| Tool calling | Predefined callable tools into navigation, the procedure engine and the AR display. Named examples: get telemetry, place a drop pin, highlight an area of the screen, fetch a route and show it on the minimap, show the next task, mark a sample location. |
| UI control by voice | Resize, move or hide interface elements, change brightness and transparency, switch task layouts. Critical safety information and warnings stay visible. |
| Guidance | Step-by-step help for egress, ingress and geology: fixed procedures for precision, the LLM for troubleshooting and questions. |
| Reminders | A spoken reminder when the POIs are complete or EVA time has expired, then guidance back to the lander. |

Safety architecture (D, AI Safety):

- Hybrid: probabilistic LLM responses are separated from deterministic operations. The list of what runs outside the LLM is in section 3.
- Grounding: structured tool calling instead of the LLM's internal knowledge; procedures and specifications in a local, version-controlled database; live values passed as timestamped structured data.
- Evaluation set: mission interactions, off-nominal telemetry scenarios, ambiguous voice commands, intentionally conflicting information.
- Evaluation measures: factual accuracy, adherence to procedures, tool-call correctness, ability to recognize uncertainty.
- Training: supervised fine-tuning on short standard phrasing and mission description context. Reinforcement learning on tool usage and practice-run outcomes, using Reinforcement Learning with Verifiable Rewards with Group Relative Policy Optimization.
- Rewards: correct tool usage, concise responses, asking for clarification only when a command is ambiguous. Penalty: stating a telemetry value or data that did not come from a tool call.

Predictive resource analysis (D):

- Projects primary oxygen, secondary oxygen and suit battery forward in time.
- Model: gradient-boosted regression (XGBoost), trained on TSS telemetry logs recorded during the team's HITL tests and practice runs.
- Inputs: heart rate, current activity (traversing, a POI task, idle), slope and roughness of the planned route. Output: the consumption rate of each resource.
- Stated reasons for a small tabular model: it runs in milliseconds, can be validated against recorded data and cannot produce unsupported numbers.
- Use: its rates refine the live consumption rates in the A* consumable cost, so the predictive maximum range and the automatic return trigger reflect expected usage.
- The LLM only reads the projections out.

## 6. Navigation

Proposal part B, "EV Navigation".

| Feature | Proposal |
|---|---|
| Path planning | A* with a Euclidean heuristic on a weighted 2D grid, from the EV to each POI and back to the lander. |
| Edge cost | Normalized distance, slope (from the TSS Rock Yard 3D scan), terrain roughness (from HMD and Rock Yard imagery), illumination (visible fraction of the solar disk), and consumable expenditure (predicted oxygen and battery to cross the edge: TSS consumption rates refined by the XGBoost model, times expected traversal time). |
| Weights | Distance carries the main weight; slope and illumination are weighted more heavily for safety. If oxygen consumption stays above its nominal maximum, the consumable weight rises and the planner prefers flatter, smoother ground. |
| Maximum range | A node is invalid if the remaining resources could not cover the return to the lander plus a safety reserve. The farthest valid nodes form the predictive maximum range on the minimap. Reaching it triggers the return. |
| Replanning | On a new hazard, a violated consumable constraint, or a large deviation from the path. Manual rerouting exists for emergencies. |
| Drop pins | By pinch or voice, at the current location or a target. Position comes from TSS and is mapped to minimap coordinates. A POI pin per provided coordinate, numbered in visiting order. A hazard pin raises the cost of nearby cells. Rename, move and delete by voice. |
| Ground arrow | Translucent arrow on the terrain ahead, pointing along the route, with bearing and cardinal direction at its tip. Turns toward yellow off course, pulses near a hazard. Near a POI a full trail appears. |
| Minimap | 2D, with the route, the walked path, position, field of view, hazards, POIs and other live assets (distinct in shape and color). Resizable, movable, zoomable. Optional rotatable 3D view. |
| Breadcrumbs | Blocks about 3 m apart behind the EV, on the minimap and in AR. In AR only the nearest 10 to 15 show, fading with distance, self-lit and outlined for low light. |

## 7. Geology and scientific payloads

Proposal part B, "Geology and Scientific Payloads". Step verification rules are in section 3.

- Entering a POI's radius opens a task panel with the station's sequence: camera deployment, geology sampling, payload, camera teardown. It shows progress and a timer.
- The panel shows one instruction at a time with the next one dimmed. The EV can expand the whole procedure. Luna reads each instruction; the EV can ask for a repeat, a clarification, or mute.
- Geology: a sample record opens after camera deployment. The EV photographs terrain with the headset camera, with a preview. The EV dictates observations, which are transcribed into the record. Luna retrieves the sample marker procedure. The site photo is saved with a linked pin on the minimap.
- XRF: composition from TSS appears in the sample record with id, POI, location, time, photos and observations. The EV can ask how a sample compares with the last one or open two records side by side.
- Payloads: one per POI (seismometer, electrostatic regolith charge sensor, retroreflector alignment or environmental sensor canister). The panel shows the instruction next to the relevant hardware readings.
- Completion: records are saved and the navigation display returns.

## 8. Spacesuit user interface

Proposal part B, "Spacesuit User Interface". Visual design belongs to the UI design team; this list is for context only.

- HoloLens 2, Unity, Mixed Reality Toolkit 3.
- Input: hand pointing, gaze, shortcut gestures, voice.
- The layout follows the mission phase. Example: the procedure panel is in front of the EV during egress and hidden during traverse.
- Low light: the EV wears head-mounted flashlights because the HoloLens cannot detect its surroundings in low light. The interface has adaptive brightness and contrast.
- DCU mirror: a virtual DCU with the layout of the real one, based on the AxEMU suit. It shows the switch states read from TSS and, on DCU steps, the target switch with its current and target positions.
- Color: the display is additive, so black is transparent. Mint green (about 511 nm) is the base color. Green is nominal, yellow is caution, red is warning. Only cautions and warnings use saturated color ("dark cockpit").
- Alerts: an alert appears in the center, then shrinks to the edge. One button lists all active alerts.
- Always-on values: oxygen levels, suit pressure and heart rate along the upper edge of the view, hideable by voice or gesture.
- Completed actions are confirmed by a check mark and an audio cue after the procedure system verifies them.

## 9. Concept of operations

Proposal part C.

| Phase | Proposal |
|---|---|
| Egress | The system starts in Egress Mode. After the EV confirms readiness, each step's switch is highlighted on the UIA or the DCU mirror. Each switch change is verified against TSS, an audio cue confirms it, and the system advances. A wrong switch raises an alert with a correction. When all steps are verified, navigation begins. |
| Navigation | Numbered pins mark the POIs. The system routes to the first POI. The minimap shows route, position, heading, maximum range and hazards. The ground arrow and breadcrumbs guide. A dropped hazard pin changes the route. |
| POI operations | Inside a POI's radius the minimap shrinks and the task panel opens. Camera deployment, geology, payload, camera teardown. The system sends the EV to the next POI only if remaining time and resources allow that and a safe return; otherwise it guides the EV back. |
| Ingress | Inside the lander's radius Ingress Mode starts the final UIA procedures, with the same highlighting, verification, warnings and voice commands as egress. Suit monitoring continues. |

## 10. Human-in-the-loop tests

Proposal part E, with the "verifies" notes from Table 1 (Appendix D). Dates run from October 2026 to May 2027. Sessions are planned for 3 to 5 p.m. with about five participants; a spotter accompanies anyone walking in the headset. Requirement ids are written as the proposal writes them: "6a" is item 6.a of NASA's section 4a, listed as 4a.6.a in [mission.md](mission.md), section 4.

| # | Test | Date | What is done | Measured | Verifies (Table 1) |
|---|---|---|---|---|---|
| 1 | Display Hello World | Oct 25 to Nov 15 | Every member deploys a simple app to the HoloLens 2. | Whether each member can deploy and see the message; deployment time. | none listed |
| 2 | Telemetry and C&W | Nov 29 to Dec 13 | Two testers use the UI with a mock TSS, later the NASA TSS: suit and biomedical telemetry, DCU states, updatable procedures, automatic cautions and warnings. | Whether each displayed value matches TSS; how fast testers notice and identify each alert. | 1a, 6a, 6b |
| 3 | Egress and Ingress | Jan 25 | UIA procedures on a cardboard UIA mock-up. | Completion time; skipped or incorrect steps; CV switch identification accuracy. | UIA egress and ingress procedures (mission description pages 5 and 7) |
| 4 | Navigation | Feb 21 indoors, Mar 6 in low light | Two testers walk randomly generated POI loops and return along the breadcrumbs; hazards are added to trigger replanning. | Path deviation; final distance from the lander. | 2a, 4a to 4d, 5a |
| 5 | POI Tasks and Voice Assistant | Mar 14 | A full POI station by voice commands. | Task time; voice recognition accuracy; any answer that disagrees with TSS. | 3a, 3b |
| 6 | Network and Crew Integration | Mar 28 | A second device streams a simulated second EV through the mock TSS. Wi-Fi is cut mid-traverse. | That stale-data cautions appear and local pins and breadcrumbs stay usable; telemetry delay; reconnection time. | 2b |
| 7 | Usability and Unbiased Testing | Apr 18 | Five people from outside the SUITS team do scripted EVA tasks in low light. | Completion time, errors, requests for help; System Usability Scale survey. | none listed |
| 8 | Full EVA Simulation | May 2 | Egress, four POIs, ingress, in a fixed time window on the NASA TSS, with unannounced off-nominal events. | POIs completed in the window; errors; off-nominal events handled correctly. | every SHALL requirement, end to end |

## 11. Project management and schedule

Proposal part F:

- Agile Scrum with two-week sprints until Test Week.
- Five subteams work in parallel: UI, Navigation, Procedures, Geology, AI. They merge into one build at each sprint review.
- One full-team meeting every Sunday, plus a meeting per subteam.
- Progress is tracked in a shared spreadsheet updated at each sprint review.
- The team shares one HoloLens 2 and tests against local copies of TSS.
- Milestones: telemetry and C&W on the TSS by December 13; all SHALL requirements by March 28; the SDR build by March 29; a full EVA run by May 2.

Table 1 (Appendix D, page 27), read from the page image. All cells below were legible. The table also has UI, Navigation and Geology columns, omitted here. One line of small print under the table is cut off in the PDF and could not be read. Years: 2026 through December, 2027 from the winter break row on.

| Sprint | Dates | Procedures | AI | HITL tests, requirements verified, milestones |
|---|---|---|---|---|
| 1 | Oct 25 to Nov 7 | Mock TSS | Select speech and language models, on-device versus network | Test 1 Hello World begins Oct 25 |
| 2 | Nov 8 to 21 | Procedure engine (procedures loaded as data) | Voice pipeline prototype | Test 1 ends Nov 15 |
| 3 | Nov 22 to Dec 5 (Thanksgiving Nov 26 to 27) | UIA checklist data | Log consumable rates from mock TSS | Test 2 Telemetry and C&W begins Nov 29 |
| 4 | Dec 6 to 14 (shortened to end before finals) | Switch to NASA TSS plugin once received after team selection | Voice reads live NASA TSS values | NASA Orientation Dec 10. Test 2 ends Dec 13, verifies 1a, 6a, 6b. Milestone 1: telemetry and C&W working on the TSS |
| Fall finals | Dec 15 to 23 | No sprint work | No sprint work | Columbia study days and finals |
| Winter break | Dec 24 to Jan 17 (reduced pace, no sprint) | UIA egress and ingress with "wait until" steps, cardboard UIA | Predictive consumable model, guardrails that answer only from TSS values | empty |
| 5 | Jan 18 to 31 (classes begin Jan 19) | UIA fixes | Voice commands for UIA steps | Test 3 Egress and Ingress Jan 25, verifies UIA egress and ingress procedures (Mission Description pp. 5 and 7) |
| 6 | Feb 1 to 14 | PLCD, unique payload, PLCT procedures | Consumable predictions feed A* and maximum range | empty |
| 7 | Feb 15 to 28 | Payload procedure variants | Voice commands for POI tasks | Test 4 Navigation indoors Feb 21, verifies 2a, 4a to 4d, 5a |
| 8 | Mar 1 to 14 | Off-nominal recovery procedures | Concise voice answers, hallucination checks against TSS | Test 4 Navigation in low light Mar 6. Test 5 POI Tasks and Voice Mar 14, verifies 3a, 3b |
| 9 | Mar 15 to 28 (spring recess Mar 15 to 19, lighter) | Procedure fixes | Offline voice fallback | Test 6 Network and Crew Mar 28, verifies 2b. Milestone 2: every SHALL requirement implemented |
| 10 | Mar 29 to Apr 11 | Whole team: build freeze Mar 29, POV video, code and peripherals to NASA, SDR feedback fixes | Same whole-team row | NASA Virtual SDR Apr 1. Milestone 3: SDR build complete Mar 29 |
| 11 | Apr 12 to 25 | Off-nominal recovery | Recognition accuracy and latency fixes | Test 7 Usability in low light Apr 18 |
| 12 | Apr 26 to May 6 (shortened to end before finals; classes end May 3) | Whole team: integration and full EVA runs, feature freeze after May 2 | Same whole-team row | Test 8 Full EVA Simulation May 2, all SHALL requirements end to end. Milestone 4: full EVA run within the time window |
| Spring finals | May 7 to 14 | Bug fixes only | Bug fixes only | Columbia spring finals |
| Test Week | May 16 to 20 | NASA SUITS Test Week at Johnson Space Center | Same row | Same row |
| June 2027 | | White paper draft due to NASA | Same row | Same row |

PLCD and PLCT are the portable lunar camera deployment and teardown procedures.

Cells in the omitted columns that touch the backend, the network or the headset camera:

| Sprint | Column | Cell |
|---|---|---|
| 1 | Geology | TSS camera and spectrometer data |
| 2 | UI | Telemetry and DCU panels |
| 2 | Geology | EV camera capture |
| 3 | UI | Caution and warning alerts |
| 3 | Geology | XRF reading display |
| 4 | UI | Switch to NASA TSS plugin once received after team selection |
| 4 | Geology | XRF through NASA TSS |
| 9 | UI | Stale-data cautions |
| 9 | Navigation | Second EV on map, offline pins and breadcrumbs |

## 12. Where the repo now differs

Later work in this repository read NASA's TSS source and ran it. Some proposal statements no longer hold as written. The repository documents named here are drafts for design review; the message contract is a proposal for the backend owner to accept or change.

| Topic | Proposal | Repository now | Source |
|---|---|---|---|
| Who talks to TSS | Only the laptop (Appendix C). | Decided: the laptop is the primary TSS client and the headset keeps its own direct TSS link as a fallback. This needs NASA to allow two devices per team, which is not answered. | [ui-client-design.md](../client/ui-client-design.md), section 3; [nasa-questions.md](../shared/nasa-questions.md), question 3 |
| How TSS data is read | "UDP requests" for all six kinds of data. | Read from NASA's source and checked by running TSS: the stream protocol (UDP 14141) is subscribe and push, and carries only UIA switches, DCU switches and one payload device. Suit telemetry, error flags, position and EVA status need the older request/reply ports or HTTP, and NASA has not said which is allowed. Decided: follow the protocol as NASA's C source implements it, and keep the suit telemetry transport behind one abstraction until NASA answers. | [tss-reference.md](../shared/tss-reference.md), sections 1, 2 and 5; question 1 |
| Camera and XRF data from TSS | Retrieved by the backend. | Read from the source: the XRF device sends nothing in the stream yet, and TSS holds no camera data. | [tss-reference.md](../shared/tss-reference.md), section 6; [mission.md](mission.md), section 3 |
| NASA's TSS plugin | Sprint 4: switch to the plugin once received. | The plugin is not published. The client core in `client/` implements the TSS stream protocol itself and is tested against a real TSS. | [client/README.md](../../client/README.md); question 2 |
| Where the procedure engine runs | One rule-based engine on the backend. | Current design: the laptop engine is the authority and the headset holds a fallback engine that takes over when the laptop is lost. The owner has flagged, and not decided, a simpler alternative to raise with the mission leads: the headset engine always in charge, with the laptop receiving procedure state. | [ui-client-design.md](../client/ui-client-design.md), section 5; [headset-backend-contract.md](../backend/headset-backend-contract.md), section 6 |
| Steps that TSS cannot verify | Every switch step is verified against TSS; asking for the next instruction never bypasses an unmet condition. | Measured: on TSS build `7dfc42b` the DCU battery byte is always 0 (fixed in NASA's `0fa19a4`), and on both builds the TSS simulation ignores every switch, so two of the four "wait until" steps cannot complete in a rehearsal and the other two pass for about the first 2.5 minutes whatever the switches say. The draft contract therefore lets the EV confirm a step whose data is missing, stale or unknown, and override a step whose data never matches, behind a deliberate confirmation. | [tss-reference.md](../shared/tss-reference.md), sections 3 and 4; [headset-backend-contract.md](../backend/headset-backend-contract.md), section 4.4 |
| Alerts without the laptop | Alerts still reach the EV when the laptop connection is unavailable. | The client design raises alerts on the headset wherever suit telemetry reaches it. Without the laptop that depends on NASA naming a suit telemetry route the headset may use. Not built yet. | [ui-client-design.md](../client/ui-client-design.md), sections 2 and 3 |
| Procedure storage | Structured data in a local, version-controlled database. | Decided: procedures are JSON files in `procedures/`, checked by a JSON Schema. No engine hard-codes steps. | [procedures/egress.json](../../procedures/egress.json); [headset-backend-contract.md](../backend/headset-backend-contract.md), section 5 |
| Camera frames to the laptop | Over UDP. | Undecided. The draft contract uses one WebSocket between headset and laptop and reserves its binary frames "for audio and camera data" without defining them. The `cv.*` message types are left to the CV owner. | [headset-backend-contract.md](../backend/headset-backend-contract.md), sections 2 and 3 |
| DCU mirror layout | Same layout as the DCU, based on AxEMU. | Drawn from a layout file, because NASA's photos of the DCU and the TSS switch list disagree. | [tss-reference.md](../shared/tss-reference.md), section 7 |
| Team structure | Five subteams: UI, Navigation, Procedures, Geology, AI. | The Design Docs file and this repository are organized as three modules: computer vision, backend, UI/client. How the five subteams map onto the three modules is not written in any document read for this page. | [team-workflow.md](team-workflow.md) |
| Schedule | Sprint 1: mock TSS. Sprint 2: procedure engine. | In this repository, as of its README: the client core exists (the headset's TSS link and mission state store). No procedure engine and no backend code exists yet. The mock mission feed planned in the client design is not written. | [README.md](../../README.md), Status |

## 13. What the proposal does not say

Open for the module owners, as far as the proposal goes:

- No number for any CV accuracy or latency target, and none for frame resolution, frame rate or image encoding.
- No backend language, framework or process layout.
- No statement of how many laptops there are. Appendix C draws one "Team laptop (central server)"; the CV text speaks of "a laptop" and "the inference laptop". Stated memory use on the laptop side: about 20 GB for the LLM and 2 GB for speech to text, with CV memory still to be measured.
- No statement of which machine runs the A* planner, the consumable model, the photo quality check or the C&W monitor.
- No TSS polling period, WebSocket port or message format. The repository's proposal for messages is [headset-backend-contract.md](../backend/headset-backend-contract.md).
- No description of how the second EV's headset is found or what it runs.

Related pages: NASA's requirements are in [mission.md](mission.md). How the team works is in [team-workflow.md](team-workflow.md).
