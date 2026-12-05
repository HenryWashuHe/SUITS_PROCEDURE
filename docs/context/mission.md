# What NASA asks for: the FY27 mission description

Source: NASA SUITS (Spacesuit User Interface Technologies for Students), 2026-2027 Mission Description, 10 pages. Public: https://www.nasa.gov/wp-content/uploads/2026/08/fy27-nasa-suits-mission-description.pdf

How to read this page:

- Text in quotation marks is NASA's exact wording, including NASA's own typing errors.
- "Repo finding" marks a fact from this repository's own work on NASA's Telemetry Stream Server (TSS), with a link. It is not in the mission description.
- NASA says of its requirements: "These requirements may evolve following team selection." The sample procedure "is subject to change as we approach Test Week."

Abbreviations used here: EVA (extravehicular activity, the spacewalk), EV (the EVA crew member), POI (point of interest), TSS (Telemetry Stream Server), UIA (Umbilical Interface Assembly, the airlock switch panel), DCU (Display and Control Unit, the switch unit on the suit's chest), HMD (head-mounted display), XRF (X-ray fluorescence), SDR (software design review).

## 1. The challenge in brief

| Fact | NASA's text |
|---|---|
| What teams build | "Teams are responsible for their UI, voice assistant, display device, and background software." |
| For whom | "The spacesuit team will need to deploy their solution for one EVA crew member. This can be a HMD, tablet, phone, or other device of your choosing." |
| Display rule | "any HMDs (head-mounted displays) for the spacesuit must be passthrough AR to view the real world directly." |
| Scenario | "an early lunar surface mission where EVA crew members use artificial intelligence and autonomous features to perform geology characterization and deploy scientific payloads across multiple Points of Interest (POIs)." |
| Scoring pressure | "Teams aim to complete as many POIs as possible within the EVA time window." |
| Data | "Each team will also be connected to a telemetry stream." |
| Where and when | "a mock EVA (extravehicular activity) scenario at NASA’s Johnson Space Center in Houston in May 2027." |

The opening scene: "The scenario begins with two EV crews egressing to a starting point outside a lunar lander". "POIs are arranged in a loop along a pre-planned route from the lander." How two crews relate to a team that equips one crew member is not explained (question 8 in [nasa-questions.md](../shared/nasa-questions.md)).

## 2. The EVA flow

The EVA has four phases, in this order.

### Egress

- The EV leaves the airlock. Before that, the EV completes the UIA procedures that prepare and check the suit's portable life support systems.
- "The EV will interface with tactile switches on the UIA in accordance with provided procedures."
- The method is the team's choice: "This can be a text checklist, computer vision, voice commands, none of, or a combination of those listed. This is a prime opportunity to integrate AI."
- "The UIA’s switch state will be provided by the Telemetry Stream Server (TSS)."
- NASA's stated priority: "the use of intuitive UIs, including display and voice."
- A sample procedure is in Appendix A (section 5 below).

### Navigation

- Goal: "a software system to aid crew members as they navigate to POIs on the lunar surface under low light conditions like the lunar south pole."
- "For the UI, teams shall design a 2D mini-map to aid navigation. Teams may also include a 3D map and/or computer vision solutions for navigation."
- NASA's four steps: "POI coordinates are provided to EV team", "Team drops a pin at each POI", "Team determines best route to traverse to each POI", "Traverse to POI".

### POI tasks

At each POI, four tasks in this order:

| Task | NASA's steps |
|---|---|
| Portable Lunar Camera Deployment (PLCD) | Retrieve the PLCD procedures, follow them to deploy the camera, go to the next task. |
| Geology | Photograph the terrain with the EV camera ("camera provided by team via head mounted camera or resource"). Collect and store physical samples in the carry pack. Retrieve the physical sample marker deployment (PSMD) procedures. Place the marker at the collection site. Photograph the site. "Use XRF Spectrometer to take readings of the POI and document composition". |
| Unique scientific payload | One task per POI. NASA's "Possible examples": "Simplified seismometer deployment", "Electrostatic/regolith charge sensor", "Retroreflector alignment", "Environmental sensor canister deployment". |
| Portable Lunar Camera Teardown (PLCT) | Retrieve the PLCT procedures and follow them. |

### Ingress

- "Ingress is made when number of POIs are completed, or EVA time expires."
- "The EV will follow navigation cues and instructions to follow the best path for return to the lander. Once at the lander, the EV will conduct final procedures with the UIA."
- "The UI shall provide a “breadcrumbs” feature for retracing a path. The ideal implementation would provide the shortest safe path back to the lander."
- NASA prints no ingress steps (section 8).

## 3. NASA-provided systems

| System | What NASA says | What it means for software |
|---|---|---|
| TSS (3a) | "a server that provides simulated telemetry values for the lunar assets." "Your device must be able to retrieve the following information from the TSS and display this information at any time": "Spacesuit telemetry", "Display Control Unit (DCU)", "Spectrometer", "Portable Lunar Camera", "UIA", "Scientific Payload Hardware". "NASA will provide a Unity/Unreal plugin to assist in integrating the TSS with your device." | All six kinds of data must be readable and displayable at any time, not only during the task that uses them. Repo finding: the plugin is not published, and the TSS 2027 stream protocol carries only UIA switches, DCU switches and one payload device. Suit telemetry needs another route that NASA has not named. See [tss-reference.md](../shared/tss-reference.md), section 1. |
| UIA (3b) | "multiple switches teams will manipulate to match the desired configuration for egress. These switches feed into the telemetry stream via Booleans, allowing teams to receive real-time feedback on their state." | A procedure step on the UIA can be checked against telemetry. Repo finding: TSS reports six UIA switches, one byte each, about every 1.2 s on an idle server ([tss-reference.md](../shared/tss-reference.md), sections 2 and 3). |
| Spectrometer (3c) | "the simulated XRF spectrometer, which selects simulated geological data from a database when a rock with an RFID tag is scanned. The geological data is then sent via the telemetry stream back to the user. The team will display the geological data of each rock within their UI. Spectroscopy readings are taken at each POI." | The UI must show each rock's data. Repo finding: in TSS at commit `0fa19a4` the XRF device accepts a Subscribe and sends nothing (measured); composition data sits in the `spec` section of `EVA.json` ([tss-reference.md](../shared/tss-reference.md), section 6). |
| DCU (3d) | "multiple switches, which allow the EV to interact with different systems of the space suit. These switches feed into the TSS". "The version provided does not have an integrated display, rather your spacesuit display will handle this information via the TSS." Systems: "Battery (Local/UMB)", "Oxygen (Pri/Sec)", "Comms (A/B)", "Fan (Pri/Sec)", "Pump (Open/Close)", "CO2 (A/B)". "The DCU also allows the EV to handle any errors related to these systems." "NASA will provide a method for simulating the DCU location system to assist with your development." | The team's display is the DCU's display. Six switch positions arrive through TSS. Repo finding: in TSS builds before `0fa19a4` the battery byte is always 0 (from `0fa19a4` it follows the switch, measured), and the polarity of three switches is unconfirmed ([tss-reference.md](../shared/tss-reference.md), section 3). The location simulation method is not published. |
| Portable lunar surface camera (3e) | "NASA SUITS will use the GoPro HERO8 Black 4K Waterproof Action Camera." "EV crews will deploy the portable lunar surface camera at each POI, provide video feed to ground/MCC, and pack it and carried between stations." | Deployment and teardown are procedures to display (PLCD, PLCT). NASA lists "Portable Lunar Camera" among the data to read from TSS, but does not say what data. Repo finding: a search of the TSS source at commit `0fa19a4` for "camera" and "gopro" (outside `documents/`) finds nothing. |

Scientific payload hardware has no subsection of its own in the mission description. Repo finding: TSS (commit `0fa19a4`) models a Solar Power Module and a Seismometer Sensing Unit, and has an empty slot for a Comm Tower Station ([tss-reference.md](../shared/tss-reference.md), section 6). Only the seismometer matches one of NASA's four payload examples.

## 4. Requirements

NASA's definition of the three levels:

> - Shall = required for minimally viable product
> - Should = requested features, but secondary priority
> - May = potential stretch goals for development

The "Most concerns" column is this page's reading, to help a reader find their part. It is not NASA's and it assigns no work. Module names: client/UI (headset), backend (laptop), computer vision, navigation, AI (voice assistant and prediction), peripheral.

### 4a. Spacesuit Display Requirements

| Id | Level | NASA's text | Most concerns |
|---|---|---|---|
| 4a.1.a | SHALL | "The UI shall display EV’s own suit and simulated biomedical data." | client/UI; backend for the data route |
| 4a.2.a | SHALL | "The UI shall display a 2-dimensional map." | navigation; client/UI |
| 4a.2.b | SHALL | "The map shall display the location of live assets, such other crew members." | navigation; backend for the data route |
| 4a.2.c | MAY | "The UI may display 3D map of the environment." | navigation |
| 4a.3.a | SHALL | "The UI shall display correct procedures for each POI station of the EVA." | client/UI; backend (procedure engine) |
| 4a.3.b | SHALL | "The UI shall provide voice assistance using natural language." | AI; client/UI |
| 4a.4.a | SHALL | "The UI shall implement a “breadcrumb” feature for navigational use." | navigation |
| 4a.4.a.i | none stated ("will") | "This feature will allow the user to backtrack to the PR lander." | navigation |
| 4a.4.b | SHOULD | "The UI should implement a best path navigation feature." | navigation |
| 4a.4.c | SHOULD | "The UI should offer navigation aids to POIs." | navigation |
| 4a.4.d | SHALL | "The UI shall provide predictive maximum range based upon spacesuit life support usage and limitations." | navigation; AI (consumable prediction) |
| 4a.5.a | SHALL | "The design shall allow the user the ability to drop a pin on the map at any point during the EVA." | navigation; client/UI |
| 4a.6.a | SHALL | "The UI shall feature a caution and warning system." | client/UI; backend |
| 4a.6.b | SHALL | "The caution and warning system shall alert the user if his/her spacesuit or biometric telemetry enter off nominal ranges." | client/UI; backend |

Group headings in NASA's list: 1 "EV Telemetry", 2 "Map", 3 "Procedure List", 4 "Navigation", 5 "Drop Pins", 6 "Caution and Warning".

No requirement in 4a names computer vision. NASA names it three times as an option: for the egress method (section 2), for navigation ("Teams may also include a 3D map and/or computer vision solutions for navigation"), and for the UIA ("Teams are encouraged to explore creative solutions to convey procedures and relevant telemetry such as computer vision and voice assistant to aid in completing the procedures.").

### 4b. Peripheral Requirements

Opening line: "These requirements shall apply to the development of peripheral device:". Items 1, 3 and 6 use "must", which is not one of the three defined words.

| Id | Level | NASA's text | Most concerns |
|---|---|---|---|
| 4b.1 | "must" | "Any external or additional device must be presented at the software design review (SDR) and approved by the NASA SUITS team." | peripheral |
| 4b.2 | SHOULD | "The device should communicate with the team’s device(s) outside of the TSS (i.e., Bluetooth)." | peripheral |
| 4b.3 | "must" | "Devices must not have holes or openings that would allow/cause the entrapment of fingers." | peripheral |
| 4b.4 | SHALL | "There shall be no sharp edges on the device." | peripheral |
| 4b.5 | SHOULD | "Pinch points should be minimized and labeled." | peripheral |
| 4b.6 | "must" | "Electrical design must meet the additional requirements." | peripheral |

Not stated by NASA: what counts as a "peripheral device", whether a backend laptop is an "external or additional device" under 4b.1, and what "the additional requirements" of 4b.6 are. None of the questions in [nasa-questions.md](../shared/nasa-questions.md) asks this yet.

### Obligations stated outside section 4

These sentences sit in the body text, not in the requirements list. Each states an obligation or repeats a requirement.

| Section | NASA's text | Most concerns |
|---|---|---|
| 1 | "any HMDs (head-mounted displays) for the spacesuit must be passthrough AR to view the real world directly." | client/UI |
| 2 | "The testing will occur under low light conditions; therefore, teams will need to accommodate for lighting factors in the display systems, especially if an HMD is used." | client/UI; computer vision |
| 2b | "Teams should use AI and ML to accomplish this goal." | AI |
| 2b | "Route planning should account for consumable limits and be able to adjust as needed." | navigation; AI |
| 2c | "Teams will design a navigation solution that is effective and non-obtrusive." | navigation; client/UI |
| 2c | "For the UI, teams shall design a 2D mini-map to aid navigation." | navigation |
| 2c | "The UI shall provide a “breadcrumbs” feature for retracing a path." | navigation |
| 3a | "Your device must be able to retrieve the following information from the TSS and display this information at any time" (the six items in section 3 above) | backend; client/UI |
| 3c | "The team will display the geological data of each rock within their UI." | client/UI; backend |
| 3d | "your spacesuit display will handle this information via the TSS." | client/UI |

## 5. The sample UIA egress procedure

- Appendix A, "Sample UIA Procedures", page 10: "EVA Egress", 26 steps in three blocks: "Connect UIA to DCU and start Depress" (4 steps), "Prep O2 Tanks" (12), "END Depress, Check Switches and Disconnect" (10).
- Each step names where the EV acts ("UIA", "DCU", "BOTH DCU", "HMD", "UIA and DCU") and an action such as "OXYGEN O2 VENT – OPEN" or "Wait until EV1 Primary O2 tank > 3000 psi".
- The steps are in this repository as data: [procedures/egress.json](../../procedures/egress.json), checked by [procedures/procedure.schema.json](../../procedures/procedure.schema.json). Read the steps there. The file keeps NASA's instruction text and adds the telemetry condition for each step.
- Where the data file departs from NASA's text, its `notes` fields say why. Three cases: "BOTH DCU" is recorded as DCU; "> 3000 psi" is encoded as `>= 2950`, because TSS tank pressure cannot exceed 3000; "= 4" is encoded with a tolerance. Background: [tss-reference.md](../shared/tss-reference.md), sections 4 and 7.
- NASA's caveat: "A sample of procedures is in Appendix A but is subject to change as we approach Test Week."

## 6. NASA's guidance on AI, voice and hallucination

All from section 2b, "Predictive Analysis Tool".

Purpose:

> NASA SUITS aims to act as a force multiplier for astronauts on the lunar surface. This is accomplished by increasing efficiency and lowering the cognitive load on the EVA crew member allowing them to focus their attention on tasks best accomplished by the human brain. Teams should use AI and ML to accomplish this goal.

Routes and consumables:

> AI will also be critical in finding safe, efficient routes for traverse by the EV. Route planning should account for consumable limits and be able to adjust as needed. Consider using a ML algorithm for predictive consumable tracking and projections to keep the crew safe and informed.

Hallucination guardrails:

> Keep in mind hallucinations can impact your goals, so you need to establish guardrails for mission-critical aspects of your design.

Voice assistant style:

> If using a voice assistant use normal language in an efficient way to reduce cognitive load. For example, if the EVA crew member asks for oxygen levels the response should be concise and clear. “Primary O2 47%, Secondary 99%.” Rather than, “Your primary oxygen tank level is currently at 47% and your secondary oxygen tank level is currently at 99%. Do you currently have any other questions for me?”

Voice assistance itself is a SHALL (4a.3.b). NASA does not say what "guardrails" must consist of.

## 7. Test conditions

| Condition | NASA's text | Consequence |
|---|---|---|
| Low light | "The testing will occur under low light conditions; therefore, teams will need to accommodate for lighting factors in the display systems, especially if an HMD is used." Navigation is "under low light conditions like the lunar south pole." | Affects display legibility, hand tracking and any camera-based feature. Hand tracking with gloves is not verified. The `computer-vision/` folder holds no code yet, so no camera feature has been tested in low light. |
| Passthrough AR | "any HMDs (head-mounted displays) for the spacesuit must be passthrough AR to view the real world directly." | The team uses a HoloLens 2. |
| Physical switches | "The EV will interface with tactile switches on the UIA". | The EV's hands are on hardware during egress and ingress. |
| Time limit | "Teams aim to complete as many POIs as possible within the EVA time window." Ingress starts "when number of POIs are completed, or EVA time expires." | The length of the window and the number of POIs are not stated. |
| Date and place | Johnson Space Center, Houston, May 2027. | The mission description gives no day. The team's proposal schedules Test Week for May 16 to 20 ([proposal.md](proposal.md#11-project-management-and-schedule), section 11). |

## 8. What NASA has not yet provided

State of NASA's public material: the repo findings on this page are for TSS commit `0fa19a4` (2026-12-03), rechecked on 2026-12-04. What changed since `7dfc42b`, for example the DCU battery byte: [decisions.md](decisions.md#5-corrections-waiting-on-the-existing-documents), section 5. This repository's design documents are dated 2026-11-22. No answer from NASA is recorded in this repository. The questions are in [nasa-questions.md](../shared/nasa-questions.md); numbers below refer to it.

| Missing | What the mission description says | Question |
|---|---|---|
| Procedures for the POI tasks (PLCD, PSMD, PLCT, scientific payloads) | "Procedures and documents will be provided after team selection." Whether they are published in advance or served by TSS during the run is not stated. | 4, 15 |
| Ingress steps | Only that "the EV will conduct final procedures with the UIA." No steps are printed. | 15 |
| The final egress procedure and its thresholds | The sample "is subject to change". "> 3000 psi" cannot be met by TSS (measured on `0fa19a4`). | 11, 15 |
| The Unity/Unreal plugin | "NASA will provide a Unity/Unreal plugin to assist in integrating the TSS with your device." Not in the TSS repository. | 2 |
| POI coordinates and the coordinate frame | "POI coordinates are provided to EV team". None published for 2026-27; origin and heading reference are not stated, and north is shown only by a small arrow on last year's annotated map. | 14 |
| The DCU location simulation method | "NASA will provide a method for simulating the DCU location system to assist with your development." | 14 |
| The route for suit telemetry | The device "must be able to retrieve" spacesuit telemetry from TSS. The documented TSS protocol does not carry it. | 1 |
| Spectrometer and camera data through TSS | Both are in the list of data to retrieve. The XRF stream is empty and no camera data exists in TSS at `0fa19a4`. | 13, 15 |
| Whether a team may connect two devices to TSS | Not addressed in the mission description. The TSS README says one; the TSS code does not enforce it. | 3 |
| Which DCU hardware is used, and "BOTH DCU" for a one-person team | The mission description lists six DCU systems; NASA's photos in the TSS repository show a different unit. | 7, 8 |
| The "additional requirements" for peripheral electrical design (4b.6) | Referred to, not included. | not yet asked |

Related pages: what the team told NASA it would build is in [proposal.md](proposal.md). How the team works is in [team-workflow.md](team-workflow.md).
