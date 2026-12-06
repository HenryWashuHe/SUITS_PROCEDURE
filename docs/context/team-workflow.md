# How the team works

For a newcomer, human or coding agent. Sources: the team's "HoloLens 2 Dev Setup on Mac" guide (a Google Doc, not in this repository, summarized here), decisions from the repository owner, and this repository's own files. Each section names its source.

Who needs which section: sections 2, 4, 5 and 6 are Unity and headset-build rules, for client developers and build owners. Backend and computer vision readers need sections 1, 3, 7, 8, 9 and 11.

Abbreviations: TSS (NASA's Telemetry Stream Server), MRTK3 (Mixed Reality Toolkit 3), UWP (Universal Windows Platform, the app format of the HoloLens 2), VM (virtual machine), LFS (Git Large File Storage), PR (pull request), CV (computer vision).

## 1. Who develops where

Source: setup guide, Overview.

| Role | Who | Machine | Does |
|---|---|---|---|
| Developer | Everyone | Mac (Apple silicon), Unity 2022.3.62f2 | Writes features. Tests hands and UI in Play mode with the MRTK3 input simulator. |
| Build owner | One or two people | Mac with a Windows 11 ARM VM (VMware Fusion), or a real Windows PC | Pulls `main`, builds the UWP ARM64 app, deploys it to the headset, shares app packages. |

- Reason for the split: HoloLens 2 apps are UWP builds, and Unity's UWP build and the Visual Studio deploy step run only on Windows.
- The team has one HoloLens 2. The client design calls it unreliable ([ui-client-design.md](../client/ui-client-design.md), section 9, risk 2). Plan on testing without it most of the time.
- The Mac editor has no voice input ([ui-client-design.md](../client/ui-client-design.md), section 2). Simulator keys: [ui-kit.md](../client/ui-kit.md), section 6.
- The laptop backend and CV do not need Unity. What machine and tools they need is their owners' decision.

Status of the Windows VM path: the guide asks one build owner to pilot it with a blank MRTK scene before the team commits, and names a lab Windows PC or a teammate's Windows PC as fallbacks. No repository document records that the pilot passed. The client design, dated 2026-11-22, still lists the path to the device as unproven.

## 2. The Unity version rule

Source: setup guide, Part 1.

- Install exactly **Unity 2022.3.62f2** from the Unity Hub archive. On a Mac: the Apple silicon editor, no extra modules.
- Do not install another 2022.3 patch version. Mixed versions cause constant reimports and file churn.
- Keep the Mac's build target on Standalone. Never switch a Mac to UWP; only build owners switch platform.
- MRTK3 packages arrive with the project through `Packages/manifest.json` and the committed package files. A Mac user never runs Microsoft's Mixed Reality Feature Tool (it is Windows-only).
- Build owners add, on Windows: Unity modules "Universal Windows Platform Build Support" and "Windows Build Support (IL2CPP)", and Visual Studio 2022 Community with the UWP workload, the C++ (v143) UWP tools, the MSVC v143 ARM64 build tools, USB Device Connectivity and a Windows 11 SDK.

## 3. Which repository these rules apply to

- The Unity rules in sections 2, 4, 5 and 6 are written for the team's Unity project.
- This repository holds no Unity project (no `Assets/`, `Packages/` or `ProjectSettings/`). Where the team's Unity project lives is undecided (section 11).
- `client/` is a Unity package that a Unity project adds by path ([client/README.md](../../client/README.md), "Add the package to a Unity project"). It has not yet been imported into a Unity project.
- This repository uses `main` plus feature branches merged by pull request, the same pattern as section 4. It has no branch naming rule, no contributing guide, no license file and no continuous integration (section 9).

## 4. Git rules for the Unity project

Source: setup guide, Parts 1, 2, 3 and 5.

| Rule | Detail |
|---|---|
| LFS | Install once per machine: `brew install git git-lfs`, then `git lfs install`. Track binaries with LFS in `.gitattributes`: `.fbx`, `.png`, `.psd`, `.wav`, `.mp4` and similar. |
| `.gitignore` | A standard Unity one. Never commit `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/` or `Builds/`. |
| Meta files | Asset Serialization set to Force Text, Visible Meta Files on. Always commit each `.meta` file with its asset. |
| Branches | Work in a feature branch. Merge to `main` through a pull request. |
| Scenes and prefabs | Avoid two people editing the same scene or prefab at once. Split work into separate prefabs. |
| `ProjectSettings/` | Only build owners commit changes to `ProjectSettings/` and the active build target. One build owner sets the HoloLens settings once; nobody else changes them. |
| Clone path on Windows | A short path on the VM's own disk, such as `C:\suits\`. Not a shared Mac folder, not a deep path. |

In this repository:

- `.gitignore` covers only the `dotnet` build output of the client package. There is no `.gitattributes` and no LFS-tracked file.
- When Unity first imports `client/`, it writes a `.meta` file next to every file and folder. Commit them ([client/README.md](../../client/README.md)).

## 5. The everyday loop

Source: setup guide, Part 5.

1. A developer builds a feature on a Mac and tests it with input simulation.
2. The developer opens a PR. It is reviewed and merged to `main`.
3. A build owner pulls `main` in the VM, builds, deploys to the headset and shares an app package.
4. The team tests on the headset and files issues against what it sees.

Headset builds happen on a fixed schedule, not per change. The guide's example is twice a week, before testing sessions.

## 6. What a headset build involves

Source: setup guide, Parts 3 and 4. For build owners; others need only the facts marked "network".

- Build settings: UWP, ARM 64-bit, D3D Project, Release, minimum platform version 10.0.18362.0 or newer.
- XR: OpenXR with the Microsoft HoloLens feature group on the UWP tab, and OpenXR on the Standalone tab so Mac Play mode keeps working. Interaction profiles: Eye Gaze and Microsoft Hand Interaction. Without the hand profiles, hands work in the editor and not on the device.
- Capabilities named by the guide: Microphone, SpatialPerception, InternetClient, and PrivateNetworkClientServer if the app talks to a local server such as TSS. The UI kit's list adds InternetClientServer, GazeInput and WebCam, the camera capability ([ui-kit.md](../client/ui-kit.md), section 1).
- Deploy: Unity writes a Visual Studio solution. Visual Studio compiles it for ARM64 and pushes it to the headset over USB. The first deploy pairs with a PIN shown on the headset.
- Sharing: a build owner creates a sideloading app package (`.msixbundle`). Anyone installs it from a Mac through the headset's Device Portal in a browser.
- Network: the Mac and the headset must be on a network that allows device-to-device traffic. A phone hotspot works. Campus Wi-Fi often blocks it. A laptop program that the headset connects to is reached the same way, so the same limit applies.
- Network: TSS identifies a device by its IP address. The laptop and the headset need different addresses, and two TSS clients on one machine take each other's telemetry ([tss-reference.md](../shared/tss-reference.md), section 2, "Identity is the IP address").

Not verified on the device yet: importing `client/` into Unity, UDP and WebSocket sockets on the HoloLens, and hand tracking with gloves. The to-do list is in [client/README.md](../../client/README.md), "Not yet checked".

## 7. Design documents

Source: the repository owner, and [ui-client-design.md](../client/ui-client-design.md), which follows the template.

- The team keeps one shared Google Doc, "Design Docs", with three tabs: Computer Vision, Backend, UI/Client. Its link is not recorded in this repository; ask the mission leads.
- Each tab is the same technical design template with nine sections.
- [ui-client-design.md](../client/ui-client-design.md) is the text of the UI/Client tab. The Backend and Computer Vision tabs are still empty templates. Their owners fill them.
- A component goes through design review before major implementation. In the UI/Client document the review is milestone M0, ahead of the implementation milestones M1 to M3.

The template, as used in the UI/Client document:

| Part | Contents |
|---|---|
| Header | Project, subteam, feature or component, owner, reviewers, last updated, status, code or task link |
| 1. Overview & Problem | One-sentence summary, problem and motivation, context |
| 2. Goals, Requirements & Scope | Primary goal, must-have behavior, constraints, out of scope, definition of success |
| 3. Proposed Architecture & Data Flow | Diagram, how it works, main modules and responsibilities, key assumptions |
| 4. Interfaces & Integration Contract | Inputs, outputs, interface or API, failure behavior, performance budget |
| 5. Implementation Approach & Trade-offs | Approach, reuse versus build, alternatives considered, decision and rationale |
| 6. Dependencies & Integration Plan | Upstream dependencies, downstream consumers, coordination needed, integration plan |
| 7. Testing & Acceptance Criteria | Unit and component tests, edge and failure cases, integration test, metrics, acceptance criteria |
| 8. Milestones & Deliverables | Milestone, date, deliverable, done-when, owner |
| 9. Risks, Open Questions & Decisions | Top risks, open questions, decisions needed from leads |
| Design Review Checklist | Eight boxes: problem and scope clear; requirements measurable; architecture diagram included; inputs and outputs defined; integration dependencies identified; tests and pass/fail criteria defined; milestones have owners and dates; open questions surfaced. Then reviewer feedback and review notes. |
| References & Links | Related documents and sources |

## 8. Repository layout and ownership

Source: [README.md](../../README.md), the module READMEs and the repository owner. Decided: one folder per module, matching the three Design Docs tabs, with `docs/` and `procedures/` shared.

| Path | What | Owner | State |
|---|---|---|---|
| [client/](../../client/README.md) | Client and UI (headset): Unity package with the client core, in plain C# | Procedures subteam. Henry He leads it and works on the client side only. | Core and tests exist: TSS link and mission state store. |
| [backend/](../../backend/README.md) | Backend and API (laptop) | Other team members, not named in this public repository. | No code. Context: [backend/AGENTS.md](../../backend/AGENTS.md). |
| [computer-vision/](../../computer-vision/README.md) | Computer vision (a laptop, per the proposal) | Other team members, not named in this public repository. | No code. Context: [computer-vision/AGENTS.md](../../computer-vision/AGENTS.md). |
| [procedures/](../../procedures/) | Procedure data files and their JSON Schema, read by every engine | Shared. Written by the Procedures subteam. | `egress.json`, `procedure.schema.json`. |
| [docs/](../) | Design documents and references | Shared. Each document names its owner. | See the table in [README.md](../../README.md). |
| `docs/context/` | Background: [mission.md](mission.md), [proposal.md](proposal.md), [decisions.md](decisions.md), this page | Shared. | |

Boundaries that already exist:

- The internals of `backend/` and `computer-vision/` are their owners' decisions. The client owner does not prescribe them.
- [headset-backend-contract.md](../backend/headset-backend-contract.md) is a proposal for the backend owner to accept or change. Its section 3 gives each subteam a message namespace of its own (`cv.*`, `aia.*`, `nav.*`, `geo.*`, and others).
- Visual design belongs to a separate UI design team. The client is MVVM (Model-View-ViewModel).
- Procedures are data in `procedures/*.json`. The proposal commits to steps as structured data, so no engine hard-codes steps.

## 9. Running this repository's checks

There is no continuous integration in this repository yet (no workflow files). The contract plans conformance cases and a lint for later ([headset-backend-contract.md](../backend/headset-backend-contract.md), section 7); `procedures/tests/` does not exist yet. Run the two checks below by hand. Both were run for this page on 2026-12-04 on Linux and passed.

### Procedure schema validation

From [README.md](../../README.md). Needs Python 3 with the `jsonschema` package. Run from the repository root:

```bash
python3 -c "import json, jsonschema; jsonschema.validate(json.load(open('procedures/egress.json')), json.load(open('procedures/procedure.schema.json')))"
```

No output means the file is valid. An invalid file raises `jsonschema.exceptions.ValidationError`.

### Client unit tests

From [client/README.md](../../client/README.md). Needs the .NET SDK 8.0 and, the first time, access to NuGet. No Unity and no headset.

```bash
dotnet test client/dotnet/Suits.Client.sln
```

Result on 2026-12-04: 379 passed, 0 failed. Three more tests are marked explicit and are reported as skipped; they need a running TSS.

### Client integration tests against a real TSS

```bash
TSS_HOST=192.168.1.20 dotnet test client/dotnet/Suits.Client.sln --filter Category=Integration
TSS_HOST=192.168.1.20 dotnet test client/dotnet/Suits.Client.sln --filter Category=IntegrationManual
```

- `TSS_HOST` is the address TSS prints at start. Replace the example address.
- The machine must first be assigned to a group and a team on the TSS web page.
- Stop any other TSS client on the same machine first.
- The second command needs a person to flip the UIA EMU PWR switch on the TSS web page while it runs.
- Details: [client/README.md](../../client/README.md), "Integration tests against a real TSS". These tests were not run for this page. The repository owner reports them as passed against a locally built TSS.

### Running TSS locally

TSS source: https://github.com/SUITS-Techteam/TSS2027 (this repository's notes are for commit `0fa19a4`, rechecked on 2026-12-04; what changed since `7dfc42b`: [decisions.md](decisions.md#5-corrections-waiting-on-the-existing-documents), section 5). Commands that were run, including a start without a terminal and device assignment by `curl` in place of the web page: [backend/AGENTS.md](../../backend/AGENTS.md), section 5. Notes: [tss-reference.md](../shared/tss-reference.md), section 5, "Running TSS for development". Three facts that cost time when missed:

- TSS binds one network address and prints it. It does not answer on `localhost` unless the machine has no other IPv4 address.
- Until a device is assigned to a group and a team on the TSS web page, every Subscribe is answered "not assigned".
- TSS exits when its standard input closes, so start it from a terminal that stays open, or give it a pipe as the backend page shows.

### Unity from the command line (client owner's Mac)

Stated, not run for this page: on 2026-12-06 the client owner's Mac has the Unity CLI, version `1.0.0-beta.13`, at `~/.unity/bin/unity`. What follows is copied from its help output. No command was run beyond starting it, and which Unity editors are installed on that Mac is not recorded. The repository still holds no Unity project (section 3), so there is nothing to point it at yet.

| Command | What its help says |
|---|---|
| `unity open [project]` | Open a Unity project with the correct Editor version |
| `unity test [project]` | Run a project's EditMode/PlayMode tests in the editor and write a results report |
| `unity recompile` | Recompile a running Editor's scripts and report compile errors |
| `unity build [project]` | Build a Unity project from the command line. Spawns the editor in batch mode |
| `unity run [project]` | Run a Unity project in batch mode and forward args to the editor |
| `unity status` | Show live state of every connected Unity Editor (port, project, version, PID, state) |
| `unity install [version]`, `unity install-modules`, `unity editors` | Install an editor, install or list its modules, manage editors |
| `unity command`, `unity list` | Execute commands on a connected Unity Editor, or list the ones its Pipeline package registers |
| `unity mcp`, `unity setup`, `unity skill show` | MCP configuration for the Unity Editor, set up coding agents, print a task-oriented guide to the CLI |

- For scripts and agents the help lists `--json` (or `--format json`), `--non-interactive`, `--no-banner` and `--quiet`.
- An agent working on that Mac should read `unity skill show` before using the CLI. Nothing here was tested.
- What it could close: the first row of "Never run" in [client/AGENTS.md](../../client/AGENTS.md), section 6 (import `client/` into a Unity 2022.3.62f2 project and run the EditMode tests). The version rule of section 2 still holds: 2022.3.62f2 only.

## 10. Team rhythm

Source: the proposal, part F (see [proposal.md](proposal.md), section 11).

- Two-week sprints, with a sprint review that merges all subteams' work into one build.
- A full-team meeting every Sunday, plus one meeting per subteam.
- Progress is tracked in a shared spreadsheet, not in this repository.
- NASA questions go through the mission leads ([nasa-questions.md](../shared/nasa-questions.md)).

## 11. Undecided, and who decides

Source: the repository owner and [ui-client-design.md](../client/ui-client-design.md), section 9.

| Open item | Who decides |
|---|---|
| Where the team's Unity project lives | Mission leads |
| What language the backend is written in (not known to the client owner) | Backend owner |
| The laptop's WebSocket port (8765 in the draft contract) and how the headset finds the laptop | Backend owner and UI lead |
| Owners for client milestones M1 to M3 | Mission leads |
| Whether TSS access and the API become one shared module. The repository owner intends to ask for this restructuring of subteams. | Mission leads |
| Whether the headset engine is always in charge, instead of the current laptop-authority design. Flagged by the repository owner, not decided. | Mission leads |
| Answers to the questions for NASA | NASA, through the mission leads |
| Where cautions and warnings are computed, and who builds a mock of TSS or of mission data | Not written |
