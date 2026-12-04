# AGENTS.md

Context for coding agents and new team members. It is loaded at the start of every session, so it is short and the links carry the detail. Each module folder has its own `AGENTS.md` with the specifics.

## 1. The project

- **Mission.** Lunar Lions (Columbia Space Initiative, Columbia University) is a NASA SUITS 2026-27 team. It builds an augmented-reality interface for one crew member on a simulated lunar EVA (extravehicular activity, the spacewalk). NASA tests it at Johnson Space Center in May 2027.
- **Hardware.** One HoloLens 2 headset (Unity 2022.3.62f2, MRTK3), a team laptop on the same local Wi-Fi, and NASA's TSS (Telemetry Stream Server).
- **TSS** pushes the UIA and DCU switch states (terms: section 7) and one payload device to every team device that subscribes. On that protocol teams only read.
- **Laptop (backend)** is the primary TSS client. The proposal places the procedure engine, the voice assistant and computer vision on it.
- **Headset (client)** shows state and takes input. It connects to the laptop over one WebSocket and keeps its own direct TSS link as a fallback, which needs NASA to allow two devices per team (not answered).

| Link | Address | Status |
|---|---|---|
| TSS stream protocol | UDP 14141 | Fixed by NASA. Measured on a local TSS. |
| TSS legacy request/reply, TSS HTTP | UDP 14142 + team number, TCP 14141 | In NASA's source. The only routes to suit telemetry. NASA has not said which teams may use. |
| Headset to laptop | WebSocket `ws://<laptop-ip>:8765/v1` | Proposal. Port and discovery are open. |

## 2. Repository map

| Path | Holds | Owner | State |
|---|---|---|---|
| [client/](client/AGENTS.md) | Headset client core: TSS link and mission state store, plain C# in a Unity package | Henry He | Code and tests |
| [backend/](backend/AGENTS.md) | Laptop backend | To assign | No code |
| [computer-vision/](computer-vision/AGENTS.md) | Computer vision | To assign | No code |
| [procedures/](procedures/) | `egress.json` (26 steps) and `procedure.schema.json` | Shared. Written by the Procedures subteam (lead: Henry He). | Data, validates |
| [docs/backend/headset-backend-contract.md](docs/backend/headset-backend-contract.md) | Messages between headset and laptop | Henry He | Proposal for the backend owner to accept or change |
| [docs/shared/tss-reference.md](docs/shared/tss-reference.md) | What TSS does, from NASA's C source and from running it | Procedures subteam | Checked against TSS commit `7dfc42b` |
| [docs/client/ui-client-design.md](docs/client/ui-client-design.md), [client-api.md](docs/client/client-api.md), [ui-kit.md](docs/client/ui-kit.md) | Client design document, shared C# interfaces, reusable headset parts | Henry He | Draft for design review |
| [docs/shared/nasa-questions.md](docs/shared/nasa-questions.md) | 17 questions for NASA, with what was found | Mission leads send them | Not answered |
| [docs/context/](docs/context/) | Background: [mission.md](docs/context/mission.md), [proposal.md](docs/context/proposal.md), [team-workflow.md](docs/context/team-workflow.md), [decisions.md](docs/context/decisions.md) | Shared | Summaries of the source documents |

## 3. Read this first

Backend:

1. [backend/AGENTS.md](backend/AGENTS.md): module context, and how to run TSS locally.
2. [docs/backend/headset-backend-contract.md](docs/backend/headset-backend-contract.md): the proposed messages, which the backend owner may accept or change.
3. [docs/shared/tss-reference.md](docs/shared/tss-reference.md): the TSS protocol and its defects, checked against NASA's source.
4. [procedures/egress.json](procedures/egress.json) and its [schema](procedures/procedure.schema.json): the data a procedure engine runs.
5. [docs/context/proposal.md](docs/context/proposal.md#3-backend-every-commitment), section 3: what the team told NASA the backend does.
6. [docs/context/decisions.md](docs/context/decisions.md): what is decided and what is the backend owner's to decide.

Computer vision:

1. [computer-vision/AGENTS.md](computer-vision/AGENTS.md): module context.
2. [docs/context/proposal.md](docs/context/proposal.md#4-computer-vision-every-commitment), section 4: what the team told NASA computer vision does.
3. [docs/context/mission.md](docs/context/mission.md): NASA's scenario, requirements and test conditions.
4. [docs/backend/headset-backend-contract.md](docs/backend/headset-backend-contract.md#3-envelope), section 3: the message envelope and the reserved `cv.*` namespace, whose messages are the computer vision owner's to define.
5. [procedures/egress.json](procedures/egress.json): each switch step has a `target` (device, control, position), the switch to find.
6. [docs/shared/tss-reference.md](docs/shared/tss-reference.md#7-nasa-documents-inside-the-tss-repository), section 7: what NASA's photos show of the UIA and DCU, and where they disagree with TSS.

Client:

1. [client/AGENTS.md](client/AGENTS.md): layering rules, conventions and what comes next.
2. [client/README.md](client/README.md): what the core does, how to test it, what has never been run.
3. [docs/client/ui-client-design.md](docs/client/ui-client-design.md): architecture, acceptance criteria and milestones.
4. [docs/client/client-api.md](docs/client/client-api.md): the six shared interfaces and how a feature plugs in.
5. [docs/client/ui-kit.md](docs/client/ui-kit.md): the reusable headset parts and the MRTK3 facts behind them.
6. [docs/backend/headset-backend-contract.md](docs/backend/headset-backend-contract.md): the messages the client sends and receives.

## 4. Ground rules

- **Ownership.** Work in your module's folder. How `backend/` and `computer-vision/` are built inside (language, framework, layout) is their owners' decision; nothing in this repository prescribes it.
- **Shared files.** `docs/backend/headset-backend-contract.md` and `procedures/*` change only by pull request with the client owner's review. Git and design-review process: [docs/context/team-workflow.md](docs/context/team-workflow.md).
- **Procedures are data.** Steps and thresholds live in `procedures/*.json`, checked by the JSON Schema. No engine hard-codes a step.
- **TSS facts come from [docs/shared/tss-reference.md](docs/shared/tss-reference.md)**, not from NASA's README where the two differ. Two of the README's example packets are invalid and it contradicts itself on switch polarity.
- **TSS writes and HTTP posts are for test scripts only, never the app.** Some requests crash TSS: read [tss-reference.md, section 5](docs/shared/tss-reference.md#5-other-interfaces) before sending anything but Subscribe.
- **`UNKNOWN`, missing or stale data is never a match.** It means "cannot verify". Example: the DCU battery byte is always 0 in the current TSS, so it is reported `UNKNOWN`, never `LOCAL`.
- **Safety-critical checks do not go through an LLM (large language model).** The proposal states that safety-critical functions "run independently of the LLM" (part A) and that procedure completion conditions, telemetry thresholds and route feasibility "will not be evaluated by the LLM" (part D, AI Safety). NASA's mission description, section 2b: "Keep in mind hallucinations can impact your goals, so you need to establish guardrails for mission-critical aspects of your design." See [proposal.md, section 3](docs/context/proposal.md#3-backend-every-commitment).
- **The repository is public.** No personal data (names other than the owner's, emails, phone numbers), no credentials, no NASA Test Week network details. Do not add the proposal PDF or the team's setup guide; summarize instead.
- **Mark what you know.** Say whether a fact was measured, read in a source, or only stated in a document. Never invent an API name, number or date.

## 5. Commands that work today

Validate a procedure file (needs Python 3 with the `jsonschema` package):

```bash
python3 -c "import json, jsonschema; jsonschema.validate(json.load(open('procedures/egress.json')), json.load(open('procedures/procedure.schema.json')))"
```

Run the client unit tests (needs the .NET SDK 8.0 and, the first time, access to NuGet):

```bash
dotnet test client/dotnet/Suits.Client.sln
```

Run NASA's TSS locally, ready for a client (clones, builds, starts, registers this machine, starts the EVA, verifies telemetry; run on Linux only so far):

```bash
tools/tss/tss.sh up
```

Its other commands and troubleshooting: [tools/tss/README.md](tools/tss/README.md). The same steps by hand: [backend/AGENTS.md](backend/AGENTS.md), section 5. Integration tests against a real TSS: [client/README.md](client/README.md#integration-tests-against-a-real-tss).

## 6. What is verified and what is not

- **Measured on a locally built TSS** (commit `7dfc42b`): every fact marked "measured" in [docs/shared/tss-reference.md](docs/shared/tss-reference.md). The rest of that page was read in NASA's C source.
- **Tested:** the client core. 379 unit tests pass under `dotnet` (re-run 2026-12-04), and its three integration tests passed against a real TSS (owner's run). `procedures/egress.json` validates against its schema.
- **Never run:** importing `client/` into Unity; UDP and WebSocket sockets on the HoloLens; hand tracking with gloves.
- **Not written:** the backend, computer vision, any procedure engine, the WebSocket link, view models, the UI kit, the conformance cases the contract plans in `procedures/tests/`, and any CI.
- **Proposal, not agreed:** the message contract, and the two-engine design (laptop engine as authority, headset engine as fallback). A simpler alternative is flagged and undecided; see [decisions.md](docs/context/decisions.md).

## 7. Glossary

| Term | Meaning |
|---|---|
| EVA | Extravehicular activity: the spacewalk. `eva.started` is TSS `status.started`. |
| EV | The crew member doing the EVA. The team equips one. |
| UIA | Umbilical Interface Assembly: the airlock switch panel used in egress. TSS models its six EV-1 switches. |
| DCU | Display and Control Unit: the switch unit on the suit's chest, six switches in TSS. |
| TSS | Telemetry Stream Server: NASA's server of simulated telemetry. Source: https://github.com/SUITS-Techteam/TSS2027 |
| POI | Point of interest: a stop on the route where the EV does geology and payload tasks. |
| HMD | Head-mounted display. In procedure files, `"actor": "HMD"` marks the four wait steps, where the display watches a value. |
| MRTK3 | Mixed Reality Toolkit 3: the Unity toolkit for hand, voice and UI input on the headset. |
| SPM | Solar Power Module: payload device, TSS device 3, 31-byte telemetry. A group is subscribed to one of the four payload devices at a time. |
| SSU | Seismometer Sensing Unit: payload device, TSS device 4, 34-byte telemetry. |
| CTS | Comm Tower Station: payload device, TSS device 5. Sends nothing yet. |
| XRF | NASA's simulated spectrometer for rock composition, TSS device 6. Sends nothing in the stream yet. |

## 8. Decisions and open questions

- Decided, open, and the milestones: [docs/context/decisions.md](docs/context/decisions.md).
- Questions waiting on NASA: [docs/shared/nasa-questions.md](docs/shared/nasa-questions.md). An unanswered question is not a fact. The client keeps each one behind a single setting, for example `SwitchMapper` for DCU polarity.
- NASA marks TSS commit `7dfc42b` "not the final version". When NASA's repository changes, recheck [docs/shared/tss-reference.md](docs/shared/tss-reference.md) and correct it in the same pull request.
