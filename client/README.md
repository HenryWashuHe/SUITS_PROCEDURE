# SUITS client core (`com.lunarlions.suits.client`)

The first part of the HoloLens client: plain C# with no `UnityEngine` reference, laid out as a Unity package. It is written to compile inside Unity 2022.3 (C# 9, .NET Standard 2.1) and has not yet been imported into a Unity project; see [Not yet checked](#not-yet-checked). The same sources build under the `dotnet` SDK, where the tests run without Unity or a headset.

This package covers the headset's own TSS link and the mission state store. It does not contain the procedure engine, view models, the WebSocket link to the laptop, or anything for the laptop backend.

Design: [ui-client-design.md](../docs/client/ui-client-design.md). TSS behaviour: [tss-reference.md](../docs/shared/tss-reference.md). Field names and values: [headset-backend-contract.md](../docs/backend/headset-backend-contract.md), section 4.2.

## What is here

| Path | Contents |
|---|---|
| `Runtime/Tss/` | Namespace `Suits.Core.Tss`. Packet codec, Subscribe and Unsubscribe requests, parsers for UIA, DCU, SSU and SPM telemetry, `SwitchMapper`, the UDP transport, and `TssLink`. |
| `Runtime/Mission/` | Namespace `Suits.Core.Mission`. Normalized switch and suit state, the `MissionState` store, field access by path, and `TssMissionFeed`. |
| `Runtime/Suits.Core.asmdef` | Assembly `Suits.Core`, engine references off. |
| `Tests/Editor/` | NUnit 3 tests, assembly `Suits.Core.Tests`. |
| `dotnet/` | Project files that build and test the same sources outside Unity. `Suits.Core.Tests.UnityCheck` is never run: it compiles the tests as .NET Standard 2.1 against NUnit 3.5, as Unity will. |

Main types:

- `PacketCodec` encodes and checks stream-protocol packets (length field and XOR checksum).
- `UdpTssTransport` is the one UDP socket to TSS. It raises `Received` on a background thread. `Reopen()` swaps the socket for a new one.
- `TssLink` keeps DCU and UIA subscribed (re-sent every 3 s), optionally one payload device, and reports link state and telemetry. `OnDatagram` may be called from any thread; everything else, and every event, happens on the thread that calls `Tick`.
  - `State` follows the contract's `tss.link`: `Streaming` needs UIA or DCU telemetry within 4 s and wins over `Unassigned`, which wins over `Subscribed`.
  - `State` keeps what TSS last said, so it does not show that TSS has gone silent. `IsAnswering` does: it turns false when no valid packet has arrived for three re-subscribe intervals (9 s). Show "no reply from TSS" from it.
  - A packet is processed by the first `Tick` after it arrived and counts as old as the gap between the two Ticks (`ReceiveWindow`). After a stall or a suspend the backlog is therefore old data, and goes stale, instead of passing for fresh.
  - `Reset()` starts the link over; see [After the app is suspended](#after-the-app-is-suspended).
- `SwitchMapper` is the only place that knows NASA's byte meanings. Two settings hold the open questions: `DcuPolarity` (default: 0 is PRI or A) and `BatteryByteTrusted` (default false: `dcu.batt` is always `UNKNOWN`. TSS builds before commit `0fa19a4` send 0 for that byte whatever the switch says. From `0fa19a4` the byte follows the switch (measured); the default has not been changed).
- `MissionState` keeps, per group (`uia`, `dcu`, `suit`, `error`, `eva`), the freshest sample from any source, with its source and age. `TryGetField("uia.o2_vent", now, out value)` reads a field for the procedure engine; `value.IsKnown` is false when the group has no data, is stale, or the switch is `UNKNOWN`. `Clear()` forgets every sample.

Wiring, as an app root would do it:

```csharp
var transport = new UdpTssTransport("192.168.1.20", UdpTssTransport.DefaultPort);
var link = new TssLink(transport, () => (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
var mission = new MissionState();
var feed = new TssMissionFeed(link, new SwitchMapper(), mission);

// Every frame on the main thread. "now" comes from one clock that only counts up and keeps
// counting while the app is suspended, for example clock.Elapsed of a Stopwatch started at
// app start. Not wall-clock time: if "now" goes backwards the link starts over.
link.Tick(now);
mission.Tick(now);

FieldValue vent;
bool open = mission.TryGetField("uia.o2_vent", now, out vent) && vent.IsKnown && vent.Text == "OPEN";
```

Dispose `feed`, `link` and `transport` when the app closes.

## After the app is suspended

When the application resumes (Unity's `OnApplicationPause(false)`, or `OnApplicationFocus(true)` where that is what the platform reports), the Unity layer calls these three, on the main thread and in this order:

```csharp
transport.Reopen();   // new socket; what the old one had buffered is thrown away
link.Reset();         // drops queued datagrams, forgets what TSS said, subscribes again on the next Tick
mission.Clear();      // forgets every stored sample, from any source
```

Why: HoloLens suspends the app when the user leaves it. Datagrams that arrive just before and during the suspension wait in the operating system's socket buffer. After the resume the receive thread reads them, and a `Tick` that runs a frame later would stamp them as fresh: switch positions from before the suspension would be shown as current. `ReceiveWindow` only covers what the first `Tick` after the gap processes, not what is read from the socket after it.

- `Reopen()` comes first. Once it has returned, nothing from the old socket reaches the link, so `Reset()` then empties the queue for good.
- Until TSS has answered the new Subscribe, the link is `Unregistered`, every group is without data and every field reads as not known. With TSS running that takes about as long as one TSS pass (1.2 s).
- Calling the three more than once is harmless (both Unity callbacks may fire): each call costs one more round of Subscribe.
- `Clear()` also forgets samples from other sources, such as the laptop. They return with that source's next message.

## Run the tests with dotnet

Needs the .NET SDK 8.0 and, the first time, access to NuGet.

```bash
dotnet test client/dotnet/Suits.Client.sln
```

The tests run here on NUnit 3.14, but Unity's Test Framework ships NUnit 3.5. Use only NUnit 3.5 API in the tests (no `Assert.Multiple`, for example). The solution build enforces it: `Suits.Core.Tests.UnityCheck` compiles the same test files against NUnit 3.5 and fails on anything newer.

Build output goes to `client/dotnet/bin~/` and `client/dotnet/obj~/`. The `~` makes Unity skip those folders; without it Unity would import the built DLLs and they would clash with the assembly it compiles itself.

### Integration tests against a real TSS

Three tests talk to a running TSS. They are marked explicit, so they run only when asked for. The first command runs the two that need nobody at TSS; during the test of the second command somebody must flip a switch:

```bash
TSS_HOST=192.168.1.20 dotnet test client/dotnet/Suits.Client.sln --filter Category=Integration
TSS_HOST=192.168.1.20 dotnet test client/dotnet/Suits.Client.sln --filter Category=IntegrationManual
```

- `TSS_HOST` is the address TSS prints at start. TSS does not answer on `localhost` unless the machine has no other IPv4 address.
- TSS knows a device by its IP address and replies to one port per address. Stop any other TSS client on the same machine first (the backend, or the Unity editor in play mode), or the two take each other's telemetry.
- Your machine must be assigned first: on the TSS web page, put its device in a group and give the group a team. The device appears there after the first packet, so run the tests once, assign, and run them again. Until then the test fails with "not assigned".
- `Category=Integration` runs two tests:
  - `SubscribeUia_IsAckedAndUiaTelemetryArrivesWithinFiveSeconds`: Subscribe UIA, an Ack, then UIA telemetry within 5 s.
  - `AfterReopenResetAndClear_UiaTelemetryArrivesAgainWithinSixSeconds`: the whole stack receives UIA telemetry, then `Reopen()`, `Reset()` and `Clear()` as after a suspension, then UIA telemetry again within 6 s.
- `Category=IntegrationManual` runs `EmuPowerFlip_ReachesMissionState`, which waits up to 30 s (`TSS_FLIP_TIMEOUT_S` changes that) for the UIA EMU PWR switch to change. Flip it on the TSS web page while the test runs; without a flip the test fails.
- The tests only send Subscribe. They never write to TSS.

## Add the package to a Unity project

Unity 2022.3. Either:

- Window > Package Manager > **+** > *Add package from disk…* and choose `client/package.json`, or
- add a line to the project's `Packages/manifest.json`, with the path to this folder relative to the `Packages` folder, for example:

  ```json
  "com.lunarlions.suits.client": "file:../../SUITS_PROCEDURE/client"
  ```

`Suits.Core` is auto-referenced, so scripts in `Assets/` can use it at once. An assembly with its own `.asmdef` adds `Suits.Core` to its references.

To see the tests in Window > General > Test Runner (EditMode), also add the package to `testables` in `Packages/manifest.json`:

```json
"testables": ["com.lunarlions.suits.client"]
```

Unity writes a `.meta` file next to every file and folder of the package the first time it imports it. Commit those files.

### HoloLens build settings

The UDP link needs a UWP capability, set in Player Settings > Publishing Settings > Capabilities: **PrivateNetworkClientServer** when TSS is on the local network, and also **InternetClientServer** if TSS is not on a private network. Without it the app cannot exchange datagrams with TSS, and that looks the same as "TSS is down": `TssLink.IsAnswering` stays false. On the first headset run, check `UdpTssTransport.SendErrors` and `ReceiveErrors` as well.

## Not yet checked

Nothing here has run inside Unity or on a headset yet. Still to do, in this order:

1. First import into a Unity 2022.3.62f2 project and an EditMode run of the tests in the Test Runner. Until then "compiles in Unity" rests on the `dotnet` builds only (C# 9, .NET Standard 2.1, NUnit 3.5 API).
2. `UdpTssTransportTests` once on a Windows machine. After a send to a closed port, Windows reports "connection reset" on the next receive, which Linux does not; the receive loop is written to survive it (`Received_StillWorksWhenTssStartsAfterSendsToAClosedPort`), but that path has only run where the error does not occur. The same run covers `Reopen()`, which closes the socket while the receive thread waits on it; that too has only run on Linux under .NET 8.
3. Whether `UdpClient` works in the UWP build on the headset, with the capability above (an open question in the design document).
4. Which callback Unity raises when the headset resumes the app, and that calling `Reopen()`, `Reset()` and `Clear()` from it gives a clean start there. A real suspension has not been tried; the tests only imitate one.
