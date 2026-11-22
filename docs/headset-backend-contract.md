# Headset ↔ backend contract (v1 draft)

Status: draft for design review. Owner: Procedures (Henry He). Last updated: 2026-11-22.

This is the message contract between the HoloLens client and the laptop backend. It covers the shared transport, the normalized mission state, and the procedure messages. Other subteams add their own message types under their own namespace without changing the transport.

## 1. Roles

| Machine | Talks to TSS | Runs |
|---|---|---|
| Laptop (backend) | Yes, primary | Procedure engine, voice assistant, computer vision |
| HoloLens (client) | Yes, second link, optional | Display, input, and a fallback copy of the procedure engine |

Both machines read TSS (see [tss-reference.md](tss-reference.md)). The laptop is the authority for procedure state while the headset can reach it. The headset takes over when it cannot (section 6).

## 2. Transport

- WebSocket. The laptop is the server and the headset is the client.
- URL: `ws://<laptop-ip>:8765/v1`. The address and port are runtime settings on the headset, not compiled in.
- One JSON object per text frame, UTF-8. Binary frames are reserved for audio and camera data and are not defined here.
- The network is the local Wi-Fi only. There is no authentication in v1.

## 3. Envelope

Every message has the same outer shape:

```json
{ "v": 1, "type": "procedure.state", "seq": 412, "ts": 1795305600.25, "payload": {} }
```

| Field | Type | Meaning |
|---|---|---|
| `v` | int | Contract major version. A receiver drops messages with a different `v` and sends `sys.error`. |
| `type` | string | `<namespace>.<name>`. |
| `seq` | int | Counts up from 1 per sender per connection. |
| `ts` | number | Sender's UNIX time in seconds. The two clocks are not synchronized, so use it for logs only. |
| `reply_to` | int, optional | The `seq` of the request this message answers. |
| `payload` | object | Depends on `type`. |

Rules that keep the contract extendable:

1. A receiver ignores a `type` it does not know, and logs it once.
2. A receiver ignores fields it does not know.
3. Adding a type or a field is not a breaking change. Renaming or removing one, or changing its meaning, raises `v`.
4. State messages are full snapshots, never deltas. A lost or repeated message cannot corrupt the receiver.
5. Ages are sent as `age_ms`, measured by the sender, because the clocks differ.

Namespaces:

| Namespace | Owner | Defined here |
|---|---|---|
| `sys.*` | shared transport | yes |
| `state.*` | shared | yes |
| `procedure.*` | Procedures | yes |
| `alert.*`, `ui.*` | UI | reserved |
| `cv.*` | Computer Vision | reserved |
| `aia.*` | AI assistant | reserved |
| `nav.*` | Navigation | reserved |
| `geo.*` | Geology | reserved |

## 4. Messages

Direction: H→L is headset to laptop, L→H is laptop to headset.

### 4.1 `sys.*`

| Type | Dir | Payload | When |
|---|---|---|---|
| `sys.hello` | H→L | `client`, `app_version`, `contract`, `device_id`, `capabilities[]`, `resume` (optional, see 6) | First message after connecting |
| `sys.welcome` | L→H | `server_version`, `contract`, `session_id`, `heartbeat_ms`, `timeout_ms` | Reply to hello |
| `sys.ping` | both | `{}` | When the sender has sent nothing for `heartbeat_ms` |
| `sys.pong` | both | `{}` with `reply_to` | Reply to ping |
| `sys.error` | both | `code`, `message`, with `reply_to` when it answers a request | Any rejected message |

Defaults: `heartbeat_ms` 1000, `timeout_ms` 4000. Any received message counts as proof the peer is alive. A side that has received nothing for `timeout_ms` treats the link as lost, closes the socket, and the headset reconnects with a backoff of 0.5 s, 1 s, 2 s, then every 2 s.

`capabilities` values in v1: `tss_direct` (the headset has its own TSS link), `voice`, `tts`.

Error codes: `bad_version`, `bad_message`, `unknown_procedure`, `stale_rev`, `not_allowed`, `internal`.

### 4.2 `state.mission` (L→H)

The normalized mission state: what TSS says, with NASA's byte layout and polarity already resolved. Sent about once a second and whenever a switch changes.

```json
{
  "tss": { "link": "streaming", "team": 3 },
  "uia": { "age_ms": 350, "emu_power": "ON", "water_supply": "CLOSED", "water_waste": "CLOSED",
           "o2_supply": "CLOSED", "o2_vent": "OPEN", "depress_pump": "ON" },
  "dcu": { "age_ms": 350, "batt": "UNKNOWN", "oxy": "PRI", "comm": "A", "fan": "PRI",
           "pump": "CLOSED", "co2": "A" },
  "suit": { "age_ms": 900, "oxy_pri_pressure": 1432.0, "oxy_sec_pressure": 1440.5,
            "suit_pressure_total": 0.0, "suit_pressure_oxy": 0.0, "heart_rate": 92.0 },
  "error": { "age_ms": 900, "fan_error": false, "oxy_error": false, "power_error": false, "scrubber_error": false },
  "eva": { "age_ms": 900, "started": true, "elapsed_s": 412 }
}
```

- A group is `null` when the sender has no source for it. This is the expected state of `suit`, `error` and `eva` until NASA says how teams read suit telemetry.
- `tss.link` is one of `unregistered`, `unassigned`, `subscribed`, `streaming`, `stale`.
- Switch values are strings. Every switch can also be `"UNKNOWN"`, and a receiver must treat `UNKNOWN` as "cannot verify", never as a match.

| Group | Field | Values | Unit |
|---|---|---|---|
| `uia` | `emu_power`, `depress_pump` | `ON`, `OFF` | |
| `uia` | `water_supply`, `water_waste`, `o2_supply`, `o2_vent` | `OPEN`, `CLOSED` | |
| `dcu` | `batt` | `UMB`, `LOCAL` | |
| `dcu` | `oxy`, `fan` | `PRI`, `SEC` | |
| `dcu` | `comm`, `co2` | `A`, `B` | |
| `dcu` | `pump` | `OPEN`, `CLOSED` | |
| `suit` | same keys as the `telemetry` section of TSS `EVA.json` | number | as in NASA's ranges document |
| `error` | `fan_error`, `oxy_error`, `power_error`, `scrubber_error` | boolean | |
| `eva` | `started`, `elapsed_s` | boolean, number | seconds |

`uia.o2_supply` is the UIA "OXYGEN EMU-1" valve.

The headset builds the same structure from its own TSS link. For display it uses, per group, whichever copy is fresher.

### 4.3 `procedure.state` (L→H)

The whole state of the procedure engine. Sent on every change and repeated every 2 s.

```json
{
  "rev": 57,
  "authority": "backend",
  "procedure": { "id": "egress", "version": 1, "hash": "sha256:9f2c…" },
  "status": "running",
  "step_id": "egress.prep_o2.2",
  "step_index": 5,
  "step_count": 26,
  "step_status": "waiting",
  "done": { "egress.connect.1": "confirmed", "egress.connect.2": "verified",
            "egress.connect.3": "confirmed", "egress.connect.4": "verified",
            "egress.prep_o2.1": "verified" },
  "live": [
    { "field": "suit.oxy_pri_pressure", "value": 1432.0, "op": "<", "target": 10, "unit": "psi", "met": false },
    { "field": "suit.oxy_sec_pressure", "value": 1440.5, "op": "<", "target": 10, "unit": "psi", "met": false }
  ],
  "deviation": null
}
```

| Field | Meaning |
|---|---|
| `rev` | Counts up on every change. The headset discards a state with a lower `rev` than the one it holds. |
| `authority` | `backend` or `headset`: which engine produced this state. |
| `procedure` | Which definition is running. `hash` is the SHA-256 of the definition file. |
| `status` | `idle`, `running`, `paused`, `complete`, `aborted`. With `idle`, the step fields are absent. |
| `step_id`, `step_index`, `step_count` | The current step. `step_index` starts at 0. |
| `step_status` | Status of the current step, from the table below. |
| `done` | Final status of each finished step. Steps not listed are pending. |
| `live` | One entry per condition of the current step, for the live readout on wait steps. |
| `deviation` | `null`, or the control that is in the wrong position (below). |

Step status values:

| Value | Meaning | Ends the step |
|---|---|---|
| `pending` | Not reached yet | |
| `active` | Waiting for the EV to act | |
| `waiting` | A wait step whose conditions are not met yet | |
| `blocked` | The data needed to verify is missing, stale or `UNKNOWN`; the EV must confirm by hand | |
| `verified` | Conditions met from telemetry | yes |
| `confirmed` | Confirmed by the EV | yes |
| `skipped` | Skipped by a `goto` command | yes |

`deviation` reports a control that is not where the procedure expects it, such as a wrong switch:

```json
{ "control": "uia.water_supply", "expected": "CLOSED", "actual": "OPEN", "since_ms": 2400, "fix": "UIA WATER SUPPLY – CLOSE" }
```

The headset does not receive step text in `procedure.state`. It loads the definition file it ships with (section 5) and checks the `hash`. On a mismatch it sends `procedure.get`.

### 4.4 `procedure.command` (H→L) and `procedure.ack` (L→H)

```json
{ "v": 1, "type": "procedure.command", "seq": 88, "ts": 1795305612.0,
  "payload": { "cmd": "confirm", "step_id": "egress.connect.1", "rev": 12 } }
```

| `cmd` | Other fields | Effect |
|---|---|---|
| `start` | `procedure_id` | Start a procedure from its first step. |
| `confirm` | `step_id`, `rev` | The EV confirms the current step. Allowed when the step is `manual`, or is `blocked` and its definition has `manual_override`. |
| `pause`, `resume` | | Stop and restart automatic advancing. Used when a warning interrupts a task. |
| `abort` | | End the procedure. |
| `goto` | `step_id` | Jump to a step and mark the ones in between `skipped`. For testing and for recovery by an operator; the EV interface does not offer it. |

The backend answers every command with `procedure.ack`, payload `{ "ok": true }` or `{ "ok": false, "error": "<code>" }`, carrying `reply_to`. It then sends a new `procedure.state`.

`rev` guards against a race: if the step advanced by telemetry while the EV was saying "confirm", the backend's `rev` no longer matches and it answers `stale_rev` without changing anything.

"Repeat" and "show all steps" are handled on the headset and send nothing.

### 4.5 `procedure.get` (H→L) and `procedure.definition` (L→H)

`procedure.get` has payload `{ "procedure_id": "egress" }`. The reply `procedure.definition` has payload `{ "definition": { … } }`, the full file as in section 5.

### 4.6 `procedure.resume` (H→L)

Payload: `{ "state": { … } }`, a `procedure.state` payload with `"authority": "headset"`. See section 6.

## 5. Procedure definitions

A procedure is a JSON file validated by [`procedures/procedure.schema.json`](../procedures/procedure.schema.json). [`procedures/egress.json`](../procedures/egress.json) is the FY27 sample egress procedure, 26 steps in three sections.

```json
{
  "id": "egress.prep_o2.6",
  "actor": "HMD",
  "instruction": "Wait until EV1 Primary O2 tank > 3000 psi",
  "watch": ["suit.oxy_pri_pressure"],
  "verify": {
    "mode": "auto",
    "all": [{ "field": "suit.oxy_pri_pressure", "op": ">=", "value": 2950 }],
    "hold_ms": 2000
  }
}
```

- `field` is a path into the normalized mission state of section 4.2. Definitions never mention TSS bytes.
- Thresholds are data. Changing "> 3000 psi" to another number is an edit to this file.
- `verify.mode` is `auto` (conditions in `all`) or `manual` (the EV confirms).
- The backend and the headset load the same files from this repository. Both engines must produce the same result for the same inputs; a shared set of test cases in this repository checks that (section 7).

How a step is evaluated, by either engine:

1. If `mode` is `manual`, the step is `active` until a `confirm` arrives.
2. Otherwise read each `field`. If any value is missing, `UNKNOWN`, or older than 4 s, the step is `blocked`.
3. If every condition holds, and has held for `hold_ms`, the step is `verified`.
4. Otherwise the step is `waiting` when its `actor` is `HMD`, and `active` for any other actor.

Verification looks at the current state, not at events. A step whose conditions already hold when it becomes current completes at once.

## 6. Who runs the engine

| Headset mode | When | Procedure state comes from |
|---|---|---|
| Follower | Backend reachable | `procedure.state` from the backend |
| Standalone | Nothing received from the backend for `timeout_ms` | The headset's own engine, started from the last state it received |

Entering standalone:

1. The headset copies the last `procedure.state`, sets `authority` to `headset`, and keeps evaluating from its own TSS link.
2. It shows that the laptop link is down. Features that live on the laptop (voice assistant, switch highlight from computer vision) are unavailable.
3. If the headset has no direct TSS link either, every step becomes `blocked` and the EV confirms each one by hand.

Returning to follower:

1. The headset reconnects and sends its state in `sys.hello.resume`, or as `procedure.resume` if the socket never closed.
2. The backend adopts that state. The headset's copy wins because it holds the EV's manual confirmations and is what the EV saw.
3. The backend sends `procedure.state` with `authority` `backend` and a `rev` higher than both copies. The headset is a follower again.

## 7. Conformance tests

`procedures/tests/` (to be added with the first engine code) holds cases of the form: a procedure id, a timed sequence of mission states and commands, and the expected `procedure.state` after each. The backend engine and the headset engine both run every case in CI. A case is added for each bug found in either engine.

## 8. Open points

| Point | Who decides |
|---|---|
| Port, and whether the laptop address is typed in or discovered | Backend and UI |
| Whether NASA allows the headset's direct TSS link (question 2 in [nasa-questions.md](nasa-questions.md)) | Mission leads |
| Whether `goto` should be reachable by the EV at all | Procedures lead |
| Message shapes for `alert.*`, `cv.*`, `aia.*`, `nav.*`, `geo.*` | The owning subteams, following section 3 |
