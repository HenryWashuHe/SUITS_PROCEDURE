# SUITS_PROCEDURE

Design documents, procedure data and code for the procedure system, one folder per module, from the Procedures subteam of Lunar Lions (Columbia Space Initiative), NASA SUITS 2026-27.

## Start here

| Document | What it is |
|---|---|
| [AGENTS.md](AGENTS.md) | Read this first. Project context for coding agents and new team members: the three machines, repository map, reading lists per role, ground rules, commands, status. Each module folder has its own: [client/AGENTS.md](client/AGENTS.md), [backend/AGENTS.md](backend/AGENTS.md), [computer-vision/AGENTS.md](computer-vision/AGENTS.md). The `CLAUDE.md` files only point to them. |
| [docs/client/ui-client-design.md](docs/client/ui-client-design.md) | Technical design document for the HoloLens client, in the team template. This is the text for the UI/Client tab of the shared Design Docs file. |
| [docs/client/constants-and-alerts-design.md](docs/client/constants-and-alerts-design.md) | Technical design document for the constants strip and the caution and warning alerts, from the UI subteam. Copied from the UI/Client tab of the Design Docs file. |
| [docs/client/client-api.md](docs/client/client-api.md) | The shared C# interfaces of the client and how another subteam's feature plugs in. |
| [docs/client/ui-kit.md](docs/client/ui-kit.md) | Reusable headset parts (pinch, finger press, voice, panels, dialogs) and how to build each with MRTK3. |
| [docs/backend/headset-backend-contract.md](docs/backend/headset-backend-contract.md) | Message contract between the headset and the laptop backend. |
| [docs/shared/tss-reference.md](docs/shared/tss-reference.md) | What NASA's telemetry server does, read from its source and checked by running it. |
| [docs/shared/nasa-questions.md](docs/shared/nasa-questions.md) | Questions for the NASA SUITS tech team, for the mission leads to send. |
| [docs/context/mission.md](docs/context/mission.md) | NASA's FY27 scenario and every requirement. |
| [docs/context/proposal.md](docs/context/proposal.md) | What the team proposed to NASA, per area, and the sprint schedule. The technical section itself: [proposal-technical-section.pdf](docs/context/proposal-technical-section.pdf). |
| [docs/context/team-workflow.md](docs/context/team-workflow.md) | Development setup, git rules and the design-document process. |
| [docs/context/decisions.md](docs/context/decisions.md) | What is decided, what is open and who decides, the milestones, and corrections waiting on the documents above. |
| [Interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB) | The same architecture as a clickable diagram: four cases (nominal and three failures) and step-through data flows. Private: it opens only for people its owner has shared it with. The image in the design document shows the same structure. |

## Procedure data

| File | What it is |
|---|---|
| [procedures/egress.json](procedures/egress.json) | The 26-step egress procedure from the FY27 mission description, as data. |
| [procedures/procedure.schema.json](procedures/procedure.schema.json) | JSON Schema for procedure files. |

Check a procedure file against the schema:

```bash
python3 -c "import json, jsonschema; jsonschema.validate(json.load(open('procedures/egress.json')), json.load(open('procedures/procedure.schema.json')))"
```

## Tools

| Tool | What it does |
|---|---|
| [tools/tss/tss.sh](tools/tss/README.md) | One command, `tools/tss/tss.sh up`, to run NASA's telemetry server (TSS) on your machine: it gets and builds TSS, starts it, registers your machine as a team device, starts the EVA and checks that telemetry arrives. Also `status`, `set`, `get`, `restart-eva` and `down`. |

## Modules

One folder per module, matching the three tabs of the team's Design Docs file.

| Folder | Module | What is in it |
|---|---|---|
| [client/](client/README.md) | Client and UI (headset) | Unity package with the client core and its tests: the TSS link and the mission state store, in plain C# that also builds and tests with the `dotnet` SDK. |
| [backend/](backend/README.md) | Backend and API (laptop) | No code yet. For the server the headset connects to, the laptop's TSS link and the procedure engine. Context for its owner: [backend/AGENTS.md](backend/AGENTS.md). |
| [computer-vision/](computer-vision/README.md) | Computer vision (a laptop, per the proposal) | No code yet. For finding the UIA panel and the switch a step needs. Context for its owner: [computer-vision/AGENTS.md](computer-vision/AGENTS.md). |

Shared by all three: [docs/](docs/) and the procedure data in [procedures/](procedures/).

## Status

Draft for design review. The client core exists; the backend, computer vision, any procedure engine, the link to the laptop, view models and the UI kit are not written yet. The message contract is a proposal for the backend owner to accept or change.
