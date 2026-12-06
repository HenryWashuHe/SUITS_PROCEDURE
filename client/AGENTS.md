# Client module: context for coding agents

Read the root [AGENTS.md](../AGENTS.md) first. This file holds only what is specific to the headset client. Owner: Henry He.

Terms such as TSS, UIA, DCU, EV and MRTK3 are in the root glossary. Others used here: MVVM (Model-View-ViewModel), UWP (Universal Windows Platform, the HoloLens app type).

How statements are marked: "verified" was run for this file on 2026-12-04 under the .NET SDK 8.0 on Linux; "document" is stated in a design document and not built; "never run" has not been tried anywhere.

## 1. What exists

Unity package `com.lunarlions.suits.client` (version 0.1.0, Unity 2022.3), one assembly `Suits.Core` with no `UnityEngine` reference. Details and wiring example: [README.md](README.md).

| Path | Namespace | Contents |
|---|---|---|
| `Runtime/Tss/` | `Suits.Core.Tss` | `PacketCodec`, `TssPacket`, `TssRequests` (Subscribe, Unsubscribe); raw parsers `UiaRaw`, `DcuRaw`, `SsuTelemetry`, `SpmTelemetry`; `SwitchMapper`; `ITssTransport` and `UdpTssTransport`; `TssLink` |
| `Runtime/Mission/` | `Suits.Core.Mission` | Normalized state classes (`UiaState`, `DcuState`, `SuitState`, `ErrorState`, `EvaState`), the `MissionState` store, `FieldValue`, `TssMissionFeed` |
| `Tests/Editor/` | `Suits.Core.Tests` | NUnit tests, 14 fixtures, plus `FakeTransport` and `Hex` helpers |
| `dotnet/` | | Project files that build and test the same sources without Unity |

- Verified: `dotnet test client/dotnet/Suits.Client.sln` passes 379 tests. Three more are explicit integration tests against a real TSS and are skipped in a normal run.
- Owner's run: the three integration tests passed against a locally built TSS. They passed again against a build of TSS commit `0fa19a4` on 2026-12-04.
- The package has no `.meta` files yet and declares no package dependencies.

Not in the package: the procedure engine, `ProcedureSession`, `BackendLink`, alert rules, view models, the six interfaces of [client-api.md](../docs/client/client-api.md), and anything that references Unity or MRTK3.

## 2. Layering rules

From [ui-client-design.md](../docs/client/ui-client-design.md), section 3, and [client-api.md](../docs/client/client-api.md):

| Layer | Lives in | May reference |
|---|---|---|
| Services (links), Model, ViewModel | `Suits.Core` | .NET Standard 2.1 only. No `UnityEngine`, no MRTK3. |
| View, UI kit, `AppRoot` | A Unity assembly, not created yet | `Suits.Core`, Unity, MRTK3 (the kit only; features use the kit) |

- `Runtime/Suits.Core.asmdef` sets `noEngineReferences: true`. Do not change it. A type that needs Unity does not belong in `Suits.Core`.
- **No clocks in the model.** Time enters only through `Tick(TimeSpan now)`, called once per frame by the app root. `TssLink` takes UNIX time for packet headers as a `Func<uint>`.
- **One thread.** A transport may raise `Received` on a background thread; `TssLink.OnDatagram` only queues. Every other member, and every event, runs on the thread that calls `Tick`.
- **NASA's byte meanings live in `SwitchMapper` only.** Raw types (`UiaRaw`, `DcuRaw`) carry bytes; state classes carry normalized positions with an `Unknown` value.
- **Not known is never a match.** `FieldValue.IsKnown` is false for missing, stale or `UNKNOWN` data. Any new consumer checks it first.
- **No singletons, no scene searches.** `AppRoot` builds everything and passes a `ClientContext` to feature installers (document: client-api.md, section 3).
- Visual design is not decided here. Colours, type and layout come from the UI design team as theme tokens and prefab variants ([ui-kit.md](../docs/client/ui-kit.md), section 7).

## 3. Unity compatibility rules the build enforces

Read off `dotnet/*.csproj`, `Runtime/Suits.Core.asmdef` and `Tests/Editor/Suits.Core.Tests.asmdef`.

| Rule | Where it is enforced |
|---|---|
| Runtime targets .NET Standard 2.1 | `Suits.Core.csproj`: `TargetFramework` `netstandard2.1` |
| C# 9 at most | `LangVersion` `9.0` in all three projects |
| No nullable reference types, no implicit usings | `Nullable` and `ImplicitUsings` are `disable` |
| Warnings are errors | `TreatWarningsAsErrors` `true` |
| Every public type and member has an XML doc comment | `GenerateDocumentationFile` plus warnings as errors: a missing comment fails the build with CS1591 (verified) |
| Tests use NUnit 3.5 API only, and no API newer than .NET Standard 2.1 | `Suits.Core.Tests.UnityCheck.csproj` compiles the tests as `netstandard2.1` against NUnit 3.5. It is built by `dotnet test` and never run. No `Assert.Multiple`. |
| Build output stays out of Unity's import | `Directory.Build.props` sends it to `dotnet/bin~/` and `dotnet/obj~/`, which Unity skips and `.gitignore` excludes |
| Tests are editor-only in Unity | Test asmdef: `includePlatforms: ["Editor"]`, define constraint `UNITY_INCLUDE_TESTS` |

New source files under `Runtime/` and `Tests/Editor/` are picked up by glob; the project files need no edit. Unity will write a `.meta` file next to every file at the first import; those get committed (README, "Add the package to a Unity project").

## 4. Build and test

Needs the .NET SDK 8.0 and, the first time, access to NuGet. From the repository root:

```bash
dotnet test client/dotnet/Suits.Client.sln
```

Against a real TSS (explicit tests; setup in [README.md](README.md#integration-tests-against-a-real-tss), TSS setup in [backend/AGENTS.md](../backend/AGENTS.md), section 5):

```bash
TSS_HOST=<address TSS prints at start> dotnet test client/dotnet/Suits.Client.sln --filter Category=Integration
TSS_HOST=<address TSS prints at start> dotnet test client/dotnet/Suits.Client.sln --filter Category=IntegrationManual
```

- TSS identifies a device by its IP address and replies to one port per address. Stop any other TSS client on the same machine first.
- The integration tests only send Subscribe. Keep it that way: the app never writes to TSS.
- The Unity Test Runner path (EditMode) is described in the README and has never been run. The client owner's Mac has the Unity CLI, whose help lists `unity test [project]` for EditMode tests (stated, not run): [team-workflow.md](../docs/context/team-workflow.md#unity-from-the-command-line-client-owners-mac), section 9.

## 5. What comes next

Milestone M1 (Dec 13, 2026) is: egress in the Mac editor on the headset engine from a mock mission feed, live UIA and DCU positions from a real TSS, and an alert banner from mock suit values ([ui-client-design.md](../docs/client/ui-client-design.md), section 8). None of the rows below is written.

| Piece | Assembly | Specified in |
|---|---|---|
| `IMissionState` and `MissionSnapshot` (`MissionState.Current` is to be added) | `Suits.Core` | [client-api.md](../docs/client/client-api.md), sections 1 and 4 |
| Procedure definition classes, loader and canonical-JSON hash | `Suits.Core` | [contract](../docs/backend/headset-backend-contract.md), sections 4.3 and 5; [procedure.schema.json](../procedures/procedure.schema.json). A computed hash of `egress.json` to compare against: [backend/AGENTS.md](../backend/AGENTS.md), section 6. |
| Headset engine: step evaluation, hold, deviation, commands. Built first so the client does not wait on the backend. | `Suits.Core` | [contract](../docs/backend/headset-backend-contract.md), sections 4.4 and 5 |
| Mock mission feed (`MissionSource.Mock` already exists) | `Suits.Core` | [ui-client-design.md](../docs/client/ui-client-design.md), sections 5 and 7; rates for a mock in [tss-reference.md](../docs/shared/tss-reference.md), section 4 |
| `ProcedureSession`: follows `procedure.state`, sends commands, owns takeover and return | `Suits.Core` | [client-api.md](../docs/client/client-api.md), section 1; [contract](../docs/backend/headset-backend-contract.md), sections 4.3 to 6 |
| `AlertService` and `AlertRules` | `Suits.Core` | [ui-client-design.md](../docs/client/ui-client-design.md), section 2, item 4; ranges in [tss-reference.md](../docs/shared/tss-reference.md), section 4 |
| View models: `ProcedureViewModel`, `DcuMirrorViewModel`, `AlertsViewModel` | `Suits.Core` | [ui-client-design.md](../docs/client/ui-client-design.md), sections 3 and 7 |
| `BackendLink` (WebSocket, hello and welcome, heartbeat, reconnect) | `Suits.Core` | [contract](../docs/backend/headset-backend-contract.md), sections 2 to 4.1; [client-api.md](../docs/client/client-api.md), sections 2 and 4 |
| `ISuitTelemetrySource` | `Suits.Core` | [tss-reference.md](../docs/shared/tss-reference.md), section 1. Transport undecided until NASA answers question 1. |
| UI kit, `ViewBase<T>`, `AppRoot`, `ClientContext`, voice and speech implementations | Unity assembly | [ui-kit.md](../docs/client/ui-kit.md); [client-api.md](../docs/client/client-api.md), sections 3 and 4 |
| Conformance cases in `procedures/tests/` and the procedure lint | Shared | [contract](../docs/backend/headset-backend-contract.md), section 7 |

Things that are open and shape this work ([decisions.md](../docs/context/decisions.md)):

- The contract is a proposal, and it has gaps a first reader found ([backend/AGENTS.md](../backend/AGENTS.md), section 3). Sections 4.4 and 5 (engine rules) are needed by a headset engine in any outcome. Section 6 (takeover and return between two engines) is the part the undecided, simpler alternative is aimed at. Suggestion: build the engine and the follower path before the handover.
- Where the Unity project lives is undecided, so no folder exists for Unity-dependent code.
- The design plans Newtonsoft JSON for parsing. Whether it works in the headset build is an open check.
- Milestones M1 to M3 have no owner assigned.
- NASA's TSS moved to commit `0fa19a4` on 2026-12-03, and the TSS reference now describes that commit. On a build of it DCU byte 0 follows `dcu.batt` (0 on the LOCAL side, 1 on the UMB side of the web page switch) and SPM telemetry is 32 bytes (measured 2026-12-04). `SpmTelemetry` already accepts 31 and 32 bytes. `SwitchMapper.BatteryByteTrusted` still defaults to false. That is safe on any build: a server older than `0fa19a4` sends 0 in both positions, and NASA has not confirmed what the physical DCU sends (question 5). Whether to change the default is open. The three integration tests passed against that build. Comments in `DcuRaw.cs`, `SwitchMapper.cs` and `SpmTelemetry.cs` still call the `7dfc42b` behaviour "the current TSS". Details: [decisions.md, section 5](../docs/context/decisions.md#5-corrections-waiting-on-the-existing-documents).

## 6. Never run

| Item | State |
|---|---|
| Import of `client/` into a Unity 2022.3.62f2 project, and an EditMode test run | Never run. "Compiles in Unity" rests on the `dotnet` builds only. |
| `UdpClient` in the UWP build on the HoloLens | Never run. Needs the `PrivateNetworkClientServer` capability (README, "HoloLens build settings"). |
| `ClientWebSocket` and Newtonsoft JSON on the HoloLens | Never run. `BackendLink` is not written. |
| `UdpTssTransportTests` on Windows ("connection reset" after a send to a closed port; `Reopen()` while the receive thread waits) | Run on Linux under .NET 8 only |
| A real app suspension and resume on the headset, with `Reopen()`, `Reset()`, `Clear()` | Never run. The tests imitate one. |
| Hand tracking and pinch with gloves | Never run |
| The code samples in [ui-kit.md](../docs/client/ui-kit.md) | Not compiled. Class and member names were confirmed in the MRTK3 source. |

Do not report any of these as working. The ordered list is in the README, "Not yet checked".

## 7. Conventions of the existing code

Read off `PacketCodec.cs`, `SwitchMapper.cs`, `TssLink.cs`, `MissionState.cs`, `UiaState.cs`, `TssLinkTests.cs`, `UdpTssTransportTests.cs` and `FakeTransport.cs`, and checked across `Runtime/` and `Tests/` with a search. New code keeps them.

Source files:

- One top-level type per file, and the file is named after the type. Small enums get their own file (`OnOff.cs`, `PriSec.cs`). A private nested helper class is allowed (`MissionState.Slot`).
- The namespace follows the folder: `Runtime/Tss` is `Suits.Core.Tss`, `Runtime/Mission` is `Suits.Core.Mission`. The shared interfaces of client-api.md are declared in `Suits.Core`.
- Runtime classes are `sealed`; codecs and helpers are `static`. State classes are immutable and implement `IEquatable<T>`.
- Private fields are `_camelCase`. Constants and static readonly fields are `PascalCase`.
- Explicit types and block bodies throughout: the code uses no `var`, no expression-bodied members, no `?.`, and no interpolated strings. Events are raised through a local copy and a null check.
- XML doc comments (`///`) on every public type and member, with `<param>`, `<returns>` and `<exception>`. A type's summary states its threading and time rules where it has any. Comments say why and name the TSS behaviour they guard against.
- Public methods check arguments and throw `ArgumentNullException(nameof(x))` or `ArgumentOutOfRangeException`. Code that reads network input does not throw: `PacketCodec.TryDecode` returns false with a `PacketError`, and bad packets are dropped and counted.
- A member that another thread may call says so in its doc comment. Shared state is guarded with `lock`, `volatile` or `Interlocked`.

Tests:

- One fixture per type or topic under test, named `<Subject>Tests` (`TssLinkTests`, `MissionFieldTests`), in `Suits.Core.Tests`. Fixture classes are `public class`. Shared helpers are `internal` classes in their own files.
- One test per behaviour, named `Subject_ExpectedBehaviour` (`FirstTick_SubscribesToDcuAndUia`, `Apply_OlderMeasurementFromAnotherSourceIsIgnored`). Variants of one behaviour use `[TestCase]`.
- Assertions use the constraint form, `Assert.That(actual, Is.EqualTo(expected))`.
- Packet tests use the verified hex vectors of [tss-reference.md](../docs/shared/tss-reference.md), section 2, not the examples in NASA's README.
- No sleeps and no real time in tests of `Tick`-driven classes. The test passes time by hand (`_link.Tick(Seconds(100))`) and uses `FakeTransport` in place of a socket.
- In a normal run only `UdpTssTransportTests` opens real sockets, on loopback. It waits on events with a timeout (`TimeoutMs`, 5000 ms); one helper polls every 10 ms until a port is free.
- A test that needs a running TSS is `[Explicit]` with `[Category("Integration")]` or `[Category("IntegrationManual")]`, reads `TSS_HOST`, and only sends Subscribe.
- For engine code the contract adds a rule (section 7): "A case is added for each bug found in either engine."
