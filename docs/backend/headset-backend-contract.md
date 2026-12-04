# Headset ↔ backend contract (v1 draft)

Status: draft for design review. Owner: Procedures (Henry He). Last updated: 2026-11-22.

This is the message contract between the HoloLens client and the laptop backend. It covers the shared transport, the normalized mission state, and the procedure messages. Other subteams add their own message types under their own namespace without changing the transport.

## 1. Roles

| Machine | Talks to TSS | Runs |
|---|---|---|
| Laptop (backend) | Yes, primary | Procedure engine, voice assistant, computer vision |
| HoloLens (client) | Yes, second link, optional | Display, input, and a fallback copy of the procedure engine |

Both machines read TSS (see [tss-reference.md](../shared/tss-reference.md)). The laptop is the authority for procedure state while the headset can reach it. The headset takes over when it cannot, or when the laptop has lost TSS (section 6).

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
| `v` | int | Contract major version. The two sides compare versions once per connection (4.1), not per message. |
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
| `sys.welcome` | L→H | `server_version`, `contract`, `session_id` (for logs), `heartbeat_ms`, `timeout_ms`, `stale_after_ms` | Reply to hello |
| `sys.ping` | both | `{}` | When the sender has sent nothing for `heartbeat_ms` |
| `sys.pong` | both | `{}` with `reply_to` | Reply to ping |
| `sys.error` | both | `code`, `message`, with `reply_to` when it answers a request | A message that cannot be parsed or is not allowed at all. Never sent in answer to a `sys.error` or to a `procedure.command` (4.4). |

Defaults: `heartbeat_ms` 1000, `timeout_ms` 4000. Any received message counts as proof the peer is alive. A side that has received nothing for `timeout_ms` treats the link as lost, closes the socket, and the headset reconnects with a backoff of 0.5 s, 1 s, 2 s, then every 2 s.

`contract` is the sender's contract major version, the same number as `v`. Versions are compared once per connection: the laptop checks the number in `sys.hello`, the headset checks the one in `sys.welcome`. The side that sees a different number sends one `sys.error` with `bad_version` and closes the socket. Nobody replies to a `sys.error`. After `bad_version` the headset stops reconnecting until the app restarts, tells the EV (the crew member doing the EVA, the spacewalk) that the laptop and headset versions differ, and runs standalone (section 6).

`stale_after_ms` is the staleness limit of each mission-state group. A group is stale when its `age_ms` is above its limit. Both engines use these limits, and a headset that has never connected uses the defaults:

```json
{ "uia": 4000, "dcu": 4000, "suit": 8000, "error": 8000, "eva": 8000 }
```

`suit`, `error` and `eva` get a longer limit because their transport is slower and not yet decided.

`capabilities` values in v1: `tss_direct` (the headset has its own TSS link), `voice`, `tts`.

Error codes:

| Code | Sent in | Meaning |
|---|---|---|
| `bad_version` | `sys.error` | The contract versions differ. The sender closes the socket. |
| `bad_message` | `sys.error`, `procedure.ack` | Not valid JSON, or an envelope field is missing (`sys.error`). A command with an unknown `cmd` or a missing field (`procedure.ack`). |
| `not_allowed` | `sys.error`, `procedure.ack` | A message this peer may not send (`sys.error`). A command the current state does not allow (`procedure.ack`). |
| `unknown_procedure` | `procedure.ack` | `start` names a procedure the engine does not have. |
| `already_running` | `procedure.ack` | `start` while `status` is `running` or `paused`. |
| `stale_step` | `procedure.ack` | The `step_id` of a `confirm` or `override` is not the current step. |
| `unknown_step` | `procedure.ack` | The `step_id` of a `goto` is not a step of the running procedure. |
| `internal` | either | A fault in the receiver. |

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
- `tss.link` is the state of the sender's own TSS link. It has four values (table below).
- Switch values are strings. Every switch can also be `"UNKNOWN"`, and a receiver must treat `UNKNOWN` as "cannot verify", never as a match.

| `tss.link` | Meaning |
|---|---|
| `unregistered` | No valid packet has been received from TSS yet. |
| `unassigned` | The last Ack (TSS's reply to a Subscribe) said the device is not assigned to a team. |
| `subscribed` | An Ack with ok was received, and no UIA or DCU telemetry within `stale_after_ms.uia`. |
| `streaming` | UIA or DCU telemetry was received within `stale_after_ms.uia`. |

Where two rows apply, `streaming` wins over `unassigned`, and `unassigned` over `subscribed`.

| Group | Field | Values | Unit |
|---|---|---|---|
| `uia` | `emu_power`, `depress_pump` | `ON`, `OFF` | |
| `uia` | `water_supply`, `water_waste`, `o2_supply`, `o2_vent` | `OPEN`, `CLOSED` | |
| `dcu` | `batt` | `UMB`, `LOCAL` | |
| `dcu` | `oxy`, `fan` | `PRI`, `SEC` | |
| `dcu` | `comm`, `co2` | `A`, `B` | |
| `dcu` | `pump` | `OPEN`, `CLOSED` | |
| `suit` | same keys as the `telemetry` section of TSS `EVA.json`, except `eva_elapsed_time` | number | table below |
| `error` | `fan_error`, `oxy_error`, `power_error`, `scrubber_error` | boolean | |
| `eva` | `started` (TSS `status.started`), `elapsed_s` (our own clock, counted from the moment `started` turns true) | boolean, number | `s` for `elapsed_s` |

`uia.o2_supply` is the UIA "OXYGEN EMU-1" valve.

Units of the `suit` fields. The `unit` of a `live` entry (4.3) comes from this table and the one above; switches and booleans have the empty string.

| Unit | `suit` fields |
|---|---|
| `psi` | `oxy_pri_pressure`, `oxy_sec_pressure`, `suit_pressure_oxy`, `suit_pressure_co2`, `suit_pressure_other`, `suit_pressure_total`, `helmet_pressure_co2`, `coolant_liquid_pressure`, `coolant_gas_pressure` |
| `%` | `primary_battery_level`, `secondary_battery_level`, `oxy_pri_storage`, `oxy_sec_storage`, `scrubber_a_co2_storage`, `scrubber_b_co2_storage`, `coolant_storage` |
| `rpm` | `fan_pri_rpm`, `fan_sec_rpm` |
| `°C` | `temperature` |
| `bpm` | `heart_rate` |
| `psi/min` | `oxy_consumption`, `co2_production` |

The headset builds the same structure from its own TSS link. For display it uses, per group, whichever copy is fresher.

### 4.3 `procedure.state` (L→H)

The whole state of the procedure engine. Sent whenever `rev` changes and repeated every 2 s; the repeat carries fresh `live` values.

```json
{
  "engine_id": "b-7f3a91",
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
    { "field": "suit.oxy_pri_pressure", "actual": 1432.0, "op": "<", "value": 10, "unit": "psi", "met": false },
    { "field": "suit.oxy_sec_pressure", "actual": 1440.5, "op": "<", "value": 10, "unit": "psi", "met": false },
    { "field": "eva.started", "actual": true, "op": "==", "value": true, "unit": "", "met": true }
  ],
  "deviation": null
}
```

| Field | Meaning |
|---|---|
| `engine_id` | String. A new value each time an engine starts (laptop engine start or restart, headset fallback start) and each time the laptop adopts a headset state (section 6). |
| `rev` | Counts up within one `engine_id`, by one for each pass (section 5) that changes `status`, `step_id`, `step_status`, `done`, or the presence or content (`control`, `expected`, `actual`) of `deviation`. Changes in `live` values or `since_ms` do not raise it. `rev` orders states only; commands do not carry it. |
| `authority` | `backend` or `headset`: which engine produced this state. |
| `procedure` | Which definition is running. `hash` is `sha256:` plus the lowercase hex SHA-256 of the definition's canonical JSON (below). |
| `status` | `idle`, `running`, `paused`, `complete`, `aborted`. |
| `step_id`, `step_index`, `step_count` | The current step. `step_index` starts at 0. |
| `step_status` | Status of the current step, from the table below. |
| `done` | Final status of each finished step. A step that is neither listed here nor the current step is pending. |
| `live` | One entry per condition of the current step, in the order of the definition. Empty for a manual step. |
| `deviation` | `null`, or the control that is in the wrong position (below). |

A follower discards a state only if it has the same `engine_id` as the state it holds and a lower `rev`. It accepts a state with a different `engine_id`. A headset that has authority applies the rule in section 6 instead.

Which fields are present:

| `status` | Fields |
|---|---|
| `idle` | `engine_id`, `rev`, `authority`, `status`, and nothing else |
| `running`, `paused` | All of them |
| `complete`, `aborted` | `engine_id`, `rev`, `authority`, `status`, `procedure`, `step_count`, `done`. No `step_id`, `step_index`, `step_status`, `live` or `deviation`. |

Step status values:

| Value | Meaning | Ends the step |
|---|---|---|
| `pending` | Not reached yet. Never sent; the headset derives it. | |
| `active` | Waiting for the EV to act | |
| `waiting` | A wait step whose conditions are not met yet | |
| `blocked` | The data needed to verify is missing, stale or `UNKNOWN`; the EV must confirm by hand | |
| `verified` | Conditions met from telemetry | yes |
| `confirmed` | Confirmed by the EV | yes |
| `overridden` | Ended by the EV with `override` although the data did not match | yes |
| `skipped` | Skipped by a `goto` command | yes |

A `live` entry:

| Field | Meaning |
|---|---|
| `field` | The condition's `field`. |
| `actual` | The current reading: a number, string or boolean. `null` when the value is missing or stale. |
| `op`, `value`, `tolerance` | Copied from the condition. `tolerance` is present only with `within`. |
| `unit` | From the tables in 4.2. |
| `met` | Whether the condition holds for the current reading. `false` when `actual` is `null` or `UNKNOWN`. |

The step card shows the entries whose `field` is in the step's `watch` list. An `eva.started` condition (section 5) appears in `live` like any other. When that entry is unmet, the headset shows that the EVA has not been started.

`deviation` reports one control that is not where the procedure expects it, such as a wrong switch. The engine computes it (section 5).

```json
{ "control": "uia.water_supply", "expected": "CLOSED", "actual": "OPEN", "since_ms": 2400 }
```

`since_ms` counts from the first update (section 5) that showed the mismatch. The headset words the correction from `control` and `expected`.

The headset does not receive step text in `procedure.state`. It loads the definition file it ships with (section 5) and compares hashes. The hash is taken over the definition's canonical JSON (RFC 8785): UTF-8, object keys sorted, no insignificant whitespace, numbers in their shortest form (`4.0` is written `4`). Both sides compute it from the parsed object, never from the file's bytes. On a mismatch the headset sends `procedure.get` (4.5).

### 4.4 `procedure.command` (H→L) and `procedure.ack` (L→H)

```json
{ "v": 1, "type": "procedure.command", "seq": 88, "ts": 1795305612.0,
  "payload": { "cmd": "confirm", "step_id": "egress.connect.1" } }
```

| `cmd` | Other fields | Allowed while `status` is | Effect |
|---|---|---|---|
| `start` | `procedure_id` | `idle`, `complete`, `aborted` | Start a procedure from its first step. |
| `confirm` | `step_id` | `running` | The EV confirms the current step. Allowed on a `manual` step, and on a `blocked` step unless its definition sets `manual_override` to false (the default is true). |
| `override` | `step_id` | `running` | The EV ends an auto step whose data never matches. Allowed on an auto step in any status that has not ended the step, unless its definition sets `manual_override` to false (the default is true). The step becomes `overridden`. It is deliberate: the headset offers it only behind hold-to-confirm or a confirm dialog. |
| `pause` | | `running` | Stop automatic advancing. Used when a warning interrupts a task. |
| `resume` | | `paused` | Restart automatic advancing. |
| `abort` | | `running`, `paused` | End the procedure. |
| `goto` | `step_id` | `running` | Jump forward to a later step. The current step and the unfinished steps before the target become `skipped`. Steps already listed in `done` keep their status. For testing and for recovery by an operator; the EV interface does not offer it. |

The engine checks a command in this order and answers with the first failure:

1. Form. An unknown `cmd` or a missing field is answered `bad_message`.
2. `status`. A command sent in a `status` outside its column is answered `not_allowed`, except `start`, which is answered `already_running`.
3. Its id. A `start` for a procedure the engine does not have is answered `unknown_procedure`. A `confirm` or `override` whose `step_id` is not the current step is answered `stale_step`. A `goto` whose `step_id` is not in the procedure is answered `unknown_step`.
4. The rule in the Effect column. A `confirm` or `override` the step does not allow, and a `goto` to the current step or an earlier one, are answered `not_allowed`.

The backend answers every command with exactly one `procedure.ack` carrying `reply_to`: payload `{ "ok": true }` or `{ "ok": false, "error": "<code>" }`, with a code from 4.1. It never answers a command with `sys.error`. After `ok: true` it sends a new `procedure.state`.

`step_id` guards against a race: if the step advanced by telemetry while the EV was saying "confirm", the command names a step that is no longer current, and the backend answers `stale_step` without changing anything. `override` is guarded the same way. Commands carry no `rev`, so a command is still accepted after a change that leaves the step current, such as a deviation appearing.

A step with `manual_override` false can be left in three ways only: its conditions become true, an operator sends `goto`, or the procedure is aborted.

The headset waits 2 s for the ack and does not retry. A command with no ack by then, or still pending when the link drops, is discarded, and the EV repeats the action. The next `procedure.state` shows whether a late command took effect.

While `paused`, the engine ends no step. `confirm`, `override` and `goto` are answered `not_allowed`. `live` and `deviation` keep updating. `step_status` is evaluated and reported as in section 5, with one exception: a step whose conditions hold keeps its last status that does not end a step (`active`, `waiting` or `blocked`) until `resume`, and no hold runs. At `resume` the engine evaluates the current step at once, and a hold (section 5) starts from that moment.

"Repeat", "show steps", "hide steps" and "mute" are handled on the headset and send nothing.

### 4.5 `procedure.get` (H→L) and `procedure.definition` (L→H)

`procedure.get` has payload `{ "procedure_id": "egress" }`. The reply `procedure.definition` has payload `{ "definition": { … } }`, the full file as in section 5, or `{ "definition": null }` when the backend has no such procedure.

The headset hashes the object it receives. If the hash matches the one in `procedure.state`, it uses that definition, including in its fallback engine, until the app restarts.

The headset follows or takes over only a procedure whose definition it holds with a matching hash. If the reply is `null` or the hash still differs:

- The headset does not ask again for that hash.
- It shows the procedure's status without step text, together with an error.
- Its fallback engine cannot take that procedure over (section 6).

### 4.6 `procedure.takeover` (H→L)

Payload: `{ "state": { … } }`, a `procedure.state` payload with `"authority": "headset"`. Sent only while the headset has authority and the socket is open (section 6).

## 5. Procedure definitions

A procedure is a JSON file validated by [`procedures/procedure.schema.json`](../../procedures/procedure.schema.json). [`procedures/egress.json`](../../procedures/egress.json) is the FY27 sample egress procedure, 26 steps in three sections.

```json
{
  "id": "egress.prep_o2.6",
  "actor": "HMD",
  "instruction": "Wait until EV1 Primary O2 tank > 3000 psi",
  "watch": ["suit.oxy_pri_pressure"],
  "verify": {
    "mode": "auto",
    "all": [
      { "field": "suit.oxy_pri_pressure", "op": ">=", "value": 2950 },
      { "field": "eva.started", "op": "==", "value": true }
    ],
    "hold_ms": 2000
  }
}
```

- `field` is a path into the normalized mission state of section 4.2. Definitions never mention TSS bytes.
- Thresholds are data. Changing "> 3000 psi" to another number is an edit to this file.
- `verify.mode` is `auto` (conditions in `all`) or `manual` (the EV confirms).
- A step whose conditions read `suit.*` must also require `eva.started == true`. TSS reports 0 for tank and suit pressures until the EVA is started, and a step must not pass on those zeros.
- `initial`, at the top of the file, gives the expected position of each tracked control when the procedure starts. The deviation check below uses it.
- The backend and the headset load the same files from this repository. Both engines must produce the same result for the same inputs; a shared set of test cases in this repository checks that (section 7).

Mission state changes group by group (`uia`, `dcu`, `suit`, `error`, `eva`). An update of a group is one reading of that group reaching the engine, whether or not a value changed. The time of an update is its arrival on the evaluating engine's own monotonic clock.

A step is evaluated, by either engine, when it becomes current and whenever a group that one of its conditions reads is updated. The evaluation uses the latest value of every field:

1. If `mode` is `manual`, the step is `active` until a `confirm` arrives.
2. Otherwise read each `field`. If any value is missing, `UNKNOWN`, or in a stale group (4.1), the step is `blocked`. A step also becomes `blocked` at the moment a group it reads goes stale, without waiting for an update.
3. If every condition holds and the hold is met, the step is `verified`.
4. Otherwise the step is `waiting` when its `actor` is `HMD`, and `active` for any other actor.

The hold is met when the conditions were true on every evaluation from a first one at t0 through one at or after t0 + `hold_ms`. Consecutive evaluations are therefore consecutive updates of the groups the conditions read. An evaluation that finds a condition false, or the step `blocked`, starts the hold again. A `hold_ms` of 0 means one evaluation.

Verification looks at the current state, not at events. A pass is the engine's handling of one update, one command, or one group going stale. When a step ends in a pass, by its conditions or by `confirm`, `override` or `goto`, the engine evaluates the next step at once against the current mission state, in the same pass, and repeats this until a step does not end. A run of steps whose conditions already hold therefore completes in one pass. A step with a hold starts its hold at that moment. One `procedure.state` is sent after the pass.

How a deviation is found, by either engine:

- A tracked control is one listed in `initial` or targeted by a finished step. Its expected position is its `initial` value, replaced by the `target.position` of each finished step that targets it.
- A deviation is a tracked control, other than the current step's target, whose actual value differs from its expected position on two consecutive updates of its group (`uia` or `dcu`). `UNKNOWN`, missing and stale values never count.
- If several controls qualify, the one that went wrong first is reported. On a tie it is the first in alphabetical order of `control`.
- A deviation does not stop the current step from being evaluated. It clears on the first update where the control matches again.

## 6. Who runs the engine

| Headset mode | When | Procedure state comes from |
|---|---|---|
| Follower | Backend reachable and reading TSS | `procedure.state` from the backend |
| Standalone | Nothing received from the backend for `timeout_ms`, the backend has lost TSS (below), or the contract versions differ (4.1) | The headset's own engine, started from the last state it received |

Entering standalone:

1. The headset copies the last `procedure.state`, sets `authority` to `headset`, gives it a new `engine_id`, and keeps evaluating from its own TSS link. If it has never received a state, it starts `idle`.
2. Commands go to the headset's own engine, which applies the rules of 4.4. No `procedure.command` is sent.
3. It shows why: the laptop link is down, or the laptop has lost TSS. Features that live on the laptop (voice assistant, switch highlight from computer vision) are unavailable.
4. If the headset has no direct TSS link either, every auto step becomes `blocked` and the EV confirms each one by hand. A step with `manual_override` false cannot be passed this way (4.4).
5. A procedure whose definition the headset does not hold with a matching hash (4.5) is not taken over. The headset keeps showing the last state it received, shows that nobody is running the procedure, and sends neither `resume` nor `procedure.takeover` for it.

When the laptop has heard nothing from the headset for `timeout_ms`, it stops advancing its engine and keeps the state as it is, because nobody is watching.

Returning to follower:

1. The headset reconnects and sends `sys.hello`. It includes `resume` only when it holds a procedure state it took over in this app session: `authority` `headset` and `status` `running` or `paused`. `resume` is that state, a `procedure.state` payload. A headset that has just been launched sends no `resume`.
2. Without `resume`, a headset that had authority gives it up when it sends `sys.hello`. The laptop resumes its own engine and sends `procedure.state` after `sys.welcome`. The headset accepts that state under the rule in 4.3 and is a follower again.
3. With `resume`, the headset keeps authority until the laptop has adopted its state (below).

When the laptop loses TSS but the socket stays open: if `state.mission` reports a `tss.link` other than `streaming` for `timeout_ms` while the headset's own TSS link is `streaming`, the headset takes over exactly as if the laptop were lost.

While the headset has authority and the socket is open, after a `resume` or after a takeover with the socket open:

- The headset sends its state in `procedure.takeover` (4.6) at the takeover, on every change, and every 2 s.
- On `resume` or on the first `procedure.takeover`, the laptop stops its engine and sends no `procedure.state`. It uses the headset's state for the assistant and computer vision.
- The laptop adopts a headset state only while its own `tss.link` is `streaming`. If the link is `streaming` when `resume` or the first `procedure.takeover` arrives, it adopts that state at once. Otherwise its engine stays stopped, the headset keeps authority, and the laptop adopts the latest state it has received once its link has been `streaming` for `timeout_ms`.
- To adopt, the laptop continues from the headset's state with `authority` `backend` and a new `engine_id`, and sends `procedure.state`. The headset's copy wins because it holds the EV's manual confirmations and is what the EV saw.
- The headset ignores every `procedure.state` until one arrives with `authority` `backend` and a new `engine_id`, one the headset has not received in this app session. That state makes it a follower again.
- A `procedure.takeover` can cross the adoption on the wire. When one reaches the laptop after it has adopted and carries a higher `rev` than the state it adopted, the laptop adopts that state too, with another new `engine_id`.
- If the socket closes in the meantime, the headset stays standalone and sends `resume` on the next reconnect.

## 7. Conformance tests

`procedures/tests/` (to be added with the first engine code) holds cases of the form: a procedure id, a timed sequence of group updates and commands, and the expected `procedure.state` after each. The backend engine and the headset engine both run every case in CI. The cases cover the hold, the deviation check and the definition hash (one expected hash per procedure file). A case is added for each bug found in either engine.

A lint in CI checks what the schema cannot:

- Step ids are unique and of the form `<procedure>.<section>.<n>`.
- Every `field`, `watch` entry and `initial` key names a field of the table in 4.2, and switch values come from that table.
- A step with a `target` verifies that control and position.
- A step whose conditions read `suit.*` also requires `eva.started == true`.
- Every `watch` entry is the `field` of one of the step's conditions.

## 8. Open points

| Point | Who decides |
|---|---|
| Port, and whether the laptop address is typed in or discovered | Backend and UI |
| Whether NASA allows the headset's direct TSS link (question 3 in [nasa-questions.md](../shared/nasa-questions.md)) | Mission leads |
| Whether `goto` should be reachable by the EV at all | Procedures lead |
| Whether a step ended by `override` or `goto` should set the expected position of its control. Today it does, so an overridden switch is then reported as a deviation. | Procedures lead |
| What the laptop does when it cannot adopt the headset's state because it lacks that definition or its hash differs | Procedures and Backend |
| What happens to a procedure that ended (`complete` or `aborted`) while the headset had authority and the socket was closed. Today the headset sends no `resume` for it, and the laptop continues from its own older state. | Procedures and Backend |
| Whether `sys.hello` should carry the headset's state on every reconnect. Today a laptop process that restarts and is reconnected within `timeout_ms` starts `idle`, and the procedure has to be started again. | Procedures and Backend |
| Message shapes for `alert.*`, `cv.*`, `aia.*`, `nav.*`, `geo.*` | The owning subteams, following section 3 |
