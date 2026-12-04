# Backend module: context for coding agents

Read the root [AGENTS.md](../AGENTS.md) first. This file holds only what is specific to the backend.

How statements are marked here:

| Mark | Meaning |
|---|---|
| measured | Observed on a locally built TSS, either in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md) or again for this file on 2026-12-04 (section 5). |
| source | Read in NASA's C code, not run. |
| document | Stated in a document only. |
| proposal | A draft from the client owner that the backend owner may accept or change. |
| undecided | Nobody has decided. |

Abbreviations: TSS (NASA's Telemetry Stream Server), UIA (Umbilical Interface Assembly, the airlock switch panel), DCU (Display and Control Unit, the switch unit on the suit's chest), EVA (extravehicular activity, the spacewalk), EV (the crew member doing it), HMD (head-mounted display; as a step's `actor` it means the EV only watches the display), LLM (large language model), HITL (human-in-the-loop test), XRF (the simulated spectrometer NASA provides), SSU (Seismometer Sensing Unit, a payload device).

## 1. Purpose and status

- This folder is for the laptop program the headset connects to: the laptop's TSS link, the procedure engine, and the WebSocket server.
- The proposal also places speech-to-text, the local LLM and computer vision on a laptop. Whether they live in this module is for their owners.
- Status: empty, no code. Owner: to assign. Language, framework and file layout are the backend owner's choice. The design belongs in the Backend tab of the team's Design Docs file, which is still an empty template.

The repository owner (Henry He) works on the headset client only and does not prescribe this module's internals.

## 2. What the proposal committed the backend to

The short list. Every backend statement in the proposal, with its part: [docs/context/proposal.md, section 3](../docs/context/proposal.md#3-backend-every-commitment). B is the proposal's "Software and Hardware Design Description", D its "Artificial Intelligence" part.

| Commitment | Proposal part |
|---|---|
| A rule-based procedure engine for the UIA and DCU procedures. Steps are structured data: instruction, required action, expected telemetry conditions. | B, Suit Procedure |
| Each step is checked by comparing switch states and values from TSS with the expected ones. The check is deterministic and independent of the LLM. | B, Suit Procedure; D, AI Safety |
| A wrong or skipped step raises an alert on the headset that names the step and says how to correct it. | B, Suit Procedure |
| A step completes and the engine advances by itself once every condition holds. | B, Suit Procedure |
| Suit telemetry is compared with predefined ranges all the time, independently of the procedure engine. Alerts still reach the EV when the model is slow or the laptop connection is unavailable. | B, Suit Procedure; D, AI Safety |
| On a team laptop: speech-to-text (Whisper small, about 2 GB RAM) and a local tool-using LLM (Gemma4 26B-A4B, about 20 GB RAM at Q4 quantization). The LLM acts through predefined tools that run as backend functions. | D |
| Headset to laptop over WebSockets. TSS to the laptop over UDP. | Appendix C; B, Suit Procedure |

Dates in the proposal that touch the backend. All tests and the sprint table: [proposal.md, sections 10 and 11](../docs/context/proposal.md#10-human-in-the-loop-tests).

| Date | What |
|---|---|
| Dec 13 | End of HITL test 2 (telemetry, DCU states, procedures, cautions and warnings, on a mock TSS and then NASA's). Milestone: telemetry and cautions and warnings working on the TSS. |
| Jan 25 | HITL test 3: egress and ingress on a cardboard UIA mock-up. |
| Mar 28 | HITL test 6: network loss and a second device. Milestone: every SHALL requirement. |
| May 2 | HITL test 8: full EVA simulation on NASA's TSS. |
| May 16 to 20 | NASA SUITS Test Week at Johnson Space Center. |

Where the proposal no longer holds (source, measured): it says the backend retrieves everything "through UDP requests". The documented UDP protocol is a subscription stream, and it carries no suit telemetry (section 4). The full list of differences: [proposal.md, section 12](../docs/context/proposal.md#12-where-the-repo-now-differs).

## 3. Interfaces that already exist

| Thing | Where defined | State |
|---|---|---|
| Headset to backend message contract, v1 draft | [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md) | proposal |
| Egress procedure, 26 steps | [procedures/egress.json](../procedures/egress.json) | data; validates against the schema (re-checked 2026-12-04) |
| Procedure file format | [procedures/procedure.schema.json](../procedures/procedure.schema.json), JSON Schema draft 2020-12 | data |
| How a step is evaluated, how a deviation is found | Contract [section 5](../docs/backend/headset-backend-contract.md#5-procedure-definitions) | proposal |
| Lint rules the schema cannot express | Contract [section 7](../docs/backend/headset-backend-contract.md#7-conformance-tests) | proposal; no lint code exists |
| Shared conformance cases, `procedures/tests/` | Contract section 7 | does not exist yet |
| Normalized state names (`uia.*`, `dcu.*`, `suit.*`, `error.*`, `eva.*`) | Contract section 4.2; TSS mapping in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#3-uia-and-dcu-data) | names: proposal; mapping to TSS bytes: measured |
| TSS behaviour | [docs/shared/tss-reference.md](../docs/shared/tss-reference.md) | measured where marked, otherwise source |
| Headset client core in C#: TSS codec, TSS link, mission state | [client/](../client/README.md) | 379 unit tests and integration tests against a real TSS pass, per the repository owner; not re-run for this file. Not yet imported into Unity. |
| The client's view of the backend link, `IBackendLink` | [docs/client/client-api.md](../docs/client/client-api.md) | interface designed, class not written |

### What a backend must do to satisfy the contract as drafted

Section numbers are those of the contract.

1. Serve a WebSocket at `ws://<laptop-ip>:8765/v1`. One JSON object per text frame, UTF-8, no authentication (2). The port is a draft value (8).
2. Use the envelope on every message: `v`, `type`, `seq` (from 1, per sender, per connection), `ts`, optional `reply_to`, `payload`. Ignore unknown types (log once) and unknown fields (3).
3. Answer `sys.hello` with `sys.welcome`: `server_version`, `contract`, `session_id`, `heartbeat_ms`, `timeout_ms`, `stale_after_ms`. Compare contract versions once per connection. On a mismatch send one `sys.error` with `bad_version` and close (4.1).
4. Send `sys.ping` after `heartbeat_ms` (default 1000) without sending, answer a ping with `sys.pong` carrying `reply_to`, and treat the link as lost after `timeout_ms` (default 4000) without receiving (4.1).
5. Send `state.mission` about once a second and whenever a switch changes: `tss.link` plus the five groups, each with `age_ms`, or `null` when there is no source for it (4.2).
6. Send `procedure.state` whenever `rev` changes and every 2 s. It is always a full snapshot (4.3).
7. Report the definition's `hash`: `sha256:` plus the SHA-256 of the canonical JSON (RFC 8785) of the parsed file (4.3).
8. Accept `procedure.command` with `cmd` one of `start`, `confirm`, `override`, `pause`, `resume`, `abort`, `goto`. Check in the fixed order form, status, id, rule. Answer each command with exactly one `procedure.ack` carrying `reply_to`, never with `sys.error`. After `ok: true` send a new `procedure.state` (4.4).
9. Answer `procedure.get` with `procedure.definition` (4.5).
10. Evaluate steps and deviations as section 5 says (below).
11. Follow the handover rules of section 6 (below).

Handover in one paragraph (6). The laptop engine is the authority while the headset can reach it and the laptop reads TSS. When the laptop has heard nothing from the headset for `timeout_ms`, it stops advancing and keeps its state. The headset runs its own engine when it hears nothing for `timeout_ms`, when `state.mission` shows a `tss.link` other than `streaming` for `timeout_ms` while its own link is streaming, or when versions differ. On reconnect `sys.hello` may carry `resume`, the headset's state. While the headset has authority and the socket is open it sends `procedure.takeover` at the takeover, on every change and every 2 s. On `resume` or the first `procedure.takeover` the laptop stops its engine and sends no `procedure.state`. It adopts the headset's state only while its own `tss.link` is `streaming`: at once if it is, otherwise after it has been `streaming` for `timeout_ms`. To adopt, it continues from that state with `authority` `backend` and a new `engine_id`, and sends `procedure.state`. A `procedure.takeover` with a higher `rev` that arrives after adoption is adopted too, with another new `engine_id`. Without `resume`, the laptop resumes its own engine and sends `procedure.state` after `sys.welcome`. Several corner cases are listed as open in contract [section 8](../docs/backend/headset-backend-contract.md#8-open-points).

### How a step is evaluated (contract section 5)

- When: as a step becomes current, and on every update of a group one of its conditions reads. An update is one reading of that group arriving, changed or not.
- `verify.mode` `manual`: the step is `active` until a `confirm` arrives.
- Any condition field missing, `UNKNOWN` or in a stale group: `blocked`. This also happens at the moment the group goes stale, without waiting for an update.
- Every condition holds and the hold is met: `verified`.
- Otherwise `waiting` when the step's `actor` is `HMD`, and `active` for any other actor.
- Hold (`hold_ms`): the conditions were true on every evaluation from a first one at t0 through one at or after t0 + `hold_ms`. A false or `blocked` evaluation starts it again. 0 means one evaluation.
- When a step ends, the next step is evaluated in the same pass, and so on until one does not end. One `procedure.state` is sent per pass.
- Deviation: a tracked control (listed in `initial` or targeted by a finished step), other than the current step's target, that differs from its expected position on two consecutive updates of its group. `UNKNOWN`, missing and stale values never count. It clears on the first matching update.
- Staleness limits (`stale_after_ms` defaults, 4.1): `uia` 4000, `dcu` 4000, `suit` 8000, `error` 8000, `eva` 8000.

### Lint rules (contract section 7)

- Step ids are unique and have the form `<procedure>.<section>.<n>`.
- Every `field`, `watch` entry and `initial` key names a field of the table in 4.2, and switch values come from that table.
- A step with a `target` verifies that control and position.
- A step that reads `suit.*` also requires `eva.started == true`.
- Every `watch` entry is the `field` of one of the step's conditions.

### Normalized state names (contract section 4.2)

| Group | Fields | Values |
|---|---|---|
| `uia` | `emu_power`, `depress_pump` | `ON`, `OFF` |
| `uia` | `water_supply`, `water_waste`, `o2_supply`, `o2_vent` | `OPEN`, `CLOSED` |
| `dcu` | `batt` | `UMB`, `LOCAL` |
| `dcu` | `oxy`, `fan` | `PRI`, `SEC` |
| `dcu` | `comm`, `co2` | `A`, `B` |
| `dcu` | `pump` | `OPEN`, `CLOSED` |
| `suit` | The keys of the `telemetry` section of TSS `EVA.json`, without `eva_elapsed_time` | number |
| `error` | `fan_error`, `oxy_error`, `power_error`, `scrubber_error` | boolean |
| `eva` | `started`, `elapsed_s` | boolean, number |

Every switch can also be `UNKNOWN`. Procedure files use only these names, never TSS bytes.

## 4. TSS in practice for the laptop

Full reference, with file and line numbers in NASA's source: [docs/shared/tss-reference.md](../docs/shared/tss-reference.md). TSS source: https://github.com/SUITS-Techteam/TSS2027, commit `7dfc42b`. NASA marks it "not the final version".

Decided by the repository owner: follow the stream protocol as NASA's C source implements it, not as its README describes it where the two differ.

### Three interfaces

| Interface | Where | Carries | In NASA's README |
|---|---|---|---|
| Stream protocol | UDP 14141 | UIA switches, DCU switches, one payload device | Yes |
| Legacy request and reply | UDP 14142 + team number | Eight sections of the team's `EVA.json` as JSON text, including suit telemetry | No |
| HTTP | TCP 14141 | The whole `EVA.json`; also the web page's switch and admin controls | The README requires UDP "instead of a HTTPS connection" |

### Stream protocol essentials

All multi-byte fields are big-endian.

| Offset | Size | Field | Notes |
|---|---|---|---|
| 0 | 4 | Timestamp, uint32 | UNIX seconds. TSS does not check it on receive. |
| 4 | 2 | Packet length, uint16 | Whole datagram: 10 + data + 1. |
| 6 | 2 | Device ID, uint16 | 15 on every packet a team sends. On received packets: 15 on an Ack, the source device (1 DCU, 2 UIA) on telemetry (measured). |
| 8 | 2 | Message code, uint16 | 1 Subscribe, 2 Unsubscribe, 3 Telemetry, 4 Ack. |
| 10 | n | Data | Subscribe: device ID as uint16. Ack: 1 byte, 0 ok, 1 device not assigned to a team, 2 bad Subscribe. UIA and DCU telemetry: 6 bytes, one per switch. |
| 10 + n | 1 | Checksum | XOR of every byte before it. |

- TSS drops, with no reply, a packet shorter than 11 bytes, with a wrong length field, a wrong checksum, or a device ID other than 15.
- Subscribe to DCU (1) and UIA (2) at any time. They cannot be unsubscribed over UDP. Payload devices (3 to 6) share one slot.
- Resubscribe every few seconds. A TSS restart, staff moving the group, or staff toggling the web page clears subscriptions silently. Repeating a Subscribe is harmless and is the only health check.
- Subscriptions belong to the group. Every team device in the group receives every subscribed stream, and one device's Subscribe or Unsubscribe changes what all receive.
- One socket. TSS sends Acks and telemetry to the address and port of your last valid packet.
- Cadence: full state of each subscribed device about every 1.1 to 1.2 s on an idle server, faster and irregular while a browser has the web page open (measured). A flipped switch shows up as much as 1.2 s later.
- Acks carry no sequence number and arrive mixed with telemetry. Skip anything that fails validation; TSS can also send a bare 4-byte status word.
- Identity is the source IPv4 address. Two programs on one address are one device to TSS, and telemetry goes to whichever sent a valid packet last (measured). The laptop and the headset need different addresses. A backend and a Unity editor on the same laptop take each other's telemetry.
- A restart resets every team's switches, position and payload progress to defaults. Group and team assignments survive.

### Verified test packets

Copied from [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#2-stream-protocol-udp-14141). Timestamp `0x691B90A7` throughout. For this file each packet's length field and XOR checksum were recomputed on 2026-12-04 and all eight are correct. Do not use the example Subscribe and Ack packets in NASA's README: their length fields are wrong.

| Packet | Hex |
|---|---|
| Subscribe UIA | `691b90a7000d000f0001000244` |
| Subscribe DCU | `691b90a7000d000f0001000147` |
| Subscribe SSU | `691b90a7000d000f0001000442` |
| Unsubscribe | `691b90a7000b000f000243` |
| Ack, ok | `691b90a7000c000f00040042` |
| Ack, not assigned | `691b90a7000c000f00040143` |
| Ack, bad Subscribe | `691b90a7000c000f00040240` |
| UIA telemetry, all switches off | `691b90a700110002000300000000000055` |

### Where suit telemetry is

- Suit telemetry, error flags, position and EVA status are not in the stream protocol. They are reachable only over the legacy interface or HTTP (measured).
- NASA has not said which route teams may use: question 1 in [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md). The mission description also promises a Unity/Unreal plugin, and the TSS repository contains none (question 2).
- Decided by the repository owner: do not commit to a transport for suit telemetry yet. Keep it behind one abstraction until NASA answers. On the client that abstraction is `ISuitTelemetrySource`.
- Until then the contract expects `suit`, `error` and `eva` in `state.mission` to be `null` when the sender has no source (contract 4.2).
- Cost of the legacy route: TSS answers one request per loop pass, about one reply every 1.1 s, so telemetry, errors and status take over 3 s per round (measured, in the reference).

### Defects in TSS build 7dfc42b that affect an engine

| Defect | Effect | State |
|---|---|---|
| DCU battery byte (byte 0) is always 0 | "BATT – UMB" and "BATT – LOCAL" cannot be verified. Reading 0 as `LOCAL` would pass a step falsely. Report `dcu.batt` as `UNKNOWN`. | measured, again on 2026-12-04 |
| Polarity of DCU OXY, FAN and CO2 | NASA's sources disagree on whether 0 is PRI or SEC. The reference follows the TSS web page: 0 is PRI (for CO2: A, an assumption). Keep the mapping in one place. | undecided, NASA question 6 |
| The simulation ignores every UIA and DCU switch | Venting, tank fill and suit pressurization never run. Telemetry does not react to the procedure. | measured |
| Tank pressure is storage × 30, capped at 3000 psi | "> 3000 psi" can never pass. `egress.json` uses `>= 2950`. | measured |
| Values read 0 until the EVA is started | Tank pressures, suit pressures and heart rate are 0 before start and after reset. `< 10 psi` would pass on those zeros without the `eva.started` condition. | measured, again on 2026-12-04 |
| Switch values can arrive as numbers | A switch written over HTTP as `1` is stored as the number 1, not `true`. | in the reference, not marked measured there |
| Several values sit outside NASA's ranges | For example `coolant_storage` 0 and `suit_pressure_oxy` 0, permanently. Range alerts would fire on this build. | measured |

Details and more defects: reference sections [3](../docs/shared/tss-reference.md#3-uia-and-dcu-data) and [4](../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation).

### Requests that can crash or corrupt TSS

- Never send legacy command 2020.
- Never use any `spec.*` route over HTTP. `eva.spec.*` is safe.
- Always send an exact `Content-Length: ` header on a POST. `curl -d` does.
- Never send an 8-byte legacy request to port 14141. Commands 1 to 6 register your address as a NASA peripheral.
- Writes (HTTP POST, legacy commands 2001 to 2019) are for test scripts only, never for the app.

## 5. Run TSS locally and drive it without hardware

Every command in this section was run for this file on 2026-12-04, on Linux, against a scratch copy of TSS at commit `7dfc42b`. The output shown is what was seen. The code blocks were then extracted from this file and run once more as printed. Not run here: the public `git clone`, since the copy came from a local clone, and anything on macOS or Windows.

`TSS` below is the address TSS prints at start. It was `192.0.2.2` here.

### Build and start

```bash
git clone https://github.com/SUITS-Techteam/TSS2027 && cd TSS2027 && git checkout 7dfc42b
./build.bat                      # a one-line gcc command; "sh build.bat" also worked
```

TSS exits when its standard input receives a line or closes. In a terminal, run `./server.exe` and leave the terminal open. Headless, as run here:

```bash
mkfifo tss.stdin
nohup stdbuf -oL ./server.exe <> tss.stdin > tss.log 2>&1 &
sleep 1
grep "Launching Server" tss.log
```

```text
Launching Server at IP: 192.0.2.2:14141
```

- `stdbuf -oL` makes TSS flush each line. Without it the log file stayed empty.
- TSS binds one address: the last IPv4 interface that is not loopback. It did not answer on `127.0.0.1` here.
- TSS writes `data/groups.json` and `data/instances/` into its own folder.
- Stop it by writing a line to its input: `echo quit > tss.stdin`. The log then ends with `Goodbye World`.

### A listener in a few lines of Python

Save anywhere as `tss_listen.py`. It subscribes to UIA and DCU and prints each valid datagram.

```python
# Usage: python3 tss_listen.py <tss-ip> [seconds]
import socket, struct, sys, time

def xor(b):
    x = 0
    for v in b:
        x ^= v
    return x

def packet(code, data=b""):
    body = struct.pack(">IHHH", int(time.time()), 10 + len(data) + 1, 15, code) + data
    return body + bytes([xor(body)])

host, seconds = sys.argv[1], float(sys.argv[2]) if len(sys.argv) > 2 else 5
sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)   # one socket for send and receive
sock.settimeout(0.5)
for device in (2, 1):                                     # 2 = UIA, 1 = DCU
    sock.sendto(packet(1, struct.pack(">H", device)), (host, 14141))
end = time.time() + seconds
while time.time() < end:
    try:
        d = sock.recv(2048)
    except socket.timeout:
        continue
    if len(d) < 11 or struct.unpack(">H", d[4:6])[0] != len(d) or xor(d[:-1]) != d[-1]:
        print("skip", d.hex())
        continue
    device, code = struct.unpack(">HH", d[6:10])
    print({3: "telemetry", 4: "ack"}.get(code, code), "device", device, "data", d[10:-1].hex())
```

### Register and assign the device

The first packet from a new address registers it. Until staff (here: you) assign it, every Subscribe gets Ack 1.

```bash
python3 tss_listen.py $TSS 3
curl -s http://$TSS:14141/data/groups.json | python3 -c "import json,sys; print(json.load(sys.stdin)['devices'])"
```

```text
ack device 15 data 01
ack device 15 data 01
[{'address': '192.0.2.2', 'type': 'TEAM', 'group': -1, 'online': True, 'last_seen': '03:39:50'}]
```

Put device 0 (its index in that `devices` list) into group A (0), and let group A feed team 0. Each call answered `201`.

```bash
curl -s -o /dev/null -w "%{http_code}\n" -d 'device=0&group=0' http://$TSS:14141/groups
curl -s -o /dev/null -w "%{http_code}\n" -d 'group=0&team=0'   http://$TSS:14141/groups
python3 tss_listen.py $TSS 4
```

```text
201
201
ack device 15 data 00
ack device 15 data 00
telemetry device 1 data 000000000000
telemetry device 2 data 000000000000
telemetry device 1 data 000000000000
telemetry device 2 data 000000000000
telemetry device 1 data 000000000000
telemetry device 2 data 000000000000
```

### Start the EVA, flip switches, read the state back

A successful `POST /` answers `304`. A misspelled field name also answers `304` and changes nothing (measured here with `eva.uia.eva_pwr`), so always read the state back.

```bash
curl -s -o /dev/null -w "%{http_code}\n" -d 'team=0&eva.status.started=true' http://$TSS:14141/   # start the EVA
curl -s -o /dev/null -w "%{http_code}\n" -d 'team=0&eva.uia.eva_power=true'  http://$TSS:14141/   # UIA EMU PWR on
curl -s -o /dev/null -w "%{http_code}\n" -d 'team=0&eva.dcu.oxy=true'        http://$TSS:14141/   # DCU OXY
curl -s -o /dev/null -w "%{http_code}\n" -d 'team=0&eva.dcu.batt=true'       http://$TSS:14141/   # DCU BATT
sleep 3
curl -s http://$TSS:14141/data/instances/0/EVA.json | python3 -c '
import json, sys
e = json.load(sys.stdin); t = e["telemetry"]
print(e["status"], "emu_power", e["uia"]["eva_power"], "dcu", e["dcu"])
print({k: round(t[k], 2) for k in ("oxy_pri_pressure", "suit_pressure_total", "heart_rate")})'
python3 tss_listen.py $TSS 3
```

Before the four POSTs the same read-back printed:

```text
{'started': False} emu_power False dcu {'oxy': False, 'fan': False, 'pump': False, 'co2': False, 'batt': False, 'comm': False}
{'oxy_pri_pressure': 0, 'suit_pressure_total': 0, 'heart_rate': 0}
```

After them (each POST answered `304`):

```text
{'started': True} emu_power True dcu {'oxy': True, 'fan': False, 'pump': False, 'co2': False, 'batt': True, 'comm': False}
{'oxy_pri_pressure': 2997.27, 'suit_pressure_total': 0.01, 'heart_rate': 153.56}
ack device 15 data 00
ack device 15 data 00
telemetry device 1 data 000100000000
telemetry device 2 data 010000000000
telemetry device 1 data 000100000000
telemetry device 2 data 010000000000
```

What this shows:

- UIA byte 0 (EMU PWR) is 1. DCU byte 1 (OXY) is 1.
- DCU byte 0 (BATT) is still 0 although `dcu.batt` is `true` in `EVA.json`: the battery defect.
- Tank pressure is about 2997 psi just after start, and suit pressure stays near 0.

The other switches follow the same pattern, with the key names of `EVA.json`; only the three above were run here. UIA: `eva.uia.eva_water_supply`, `eva.uia.eva_water_waste`, `eva.uia.eva_oxy`, `eva.uia.oxy_vent`, `eva.uia.depress`. DCU: `eva.dcu.oxy`, `eva.dcu.fan`, `eva.dcu.pump`, `eva.dcu.co2`, `eva.dcu.batt`, `eva.dcu.comm`.

### Read suit telemetry over the legacy interface

```python
# tss_legacy.py. Usage: python3 tss_legacy.py <tss-ip> <team> <command>   (1 telemetry, 2 status, 4 error)
import socket, struct, sys, time
host, team, command = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
sock.settimeout(3)
sock.sendto(struct.pack(">II", int(time.time()), command), (host, 14142 + team))
print(sock.recv(65535).decode())
```

```bash
python3 tss_legacy.py $TSS 0 2
python3 tss_legacy.py $TSS 0 1 | head -8
```

```text
{
	"started":	true
}
{
	"primary_battery_level":	99.449966430664062,
	"secondary_battery_level":	99.449966430664062,
	"oxy_pri_storage":	99.85699462890625,
	"oxy_sec_storage":	99.85699462890625,
	"oxy_pri_pressure":	2995.7099609375,
	"oxy_sec_pressure":	2995.7099609375,
	"suit_pressure_oxy":	0,
```

### Reset

```bash
curl -s -o /dev/null -w "%{http_code}\n" -d 'team=0&eva.status.started=false' http://$TSS:14141/
```

Answered `304`. Afterwards `status.started` was `false` and `oxy_pri_pressure` and `heart_rate` read 0 again. The switches kept their positions (`uia.eva_power` and `dcu.oxy` stayed `true`): this reset clears the simulation, not the switches.

## 6. What a correct engine must handle

Test ideas, not design. The numbers come from [procedures/egress.json](../procedures/egress.json) (counted by script on 2026-12-04) set against the TSS reference.

### The 26 egress steps against TSS build 7dfc42b

| Kind | Steps | Count | Can TSS verify it today |
|---|---|---|---|
| UIA switch steps | `connect.2`, `connect.4`, `prep_o2.1`, `.3`, `.5`, `.7`, `.9`, `.11`, `end_depress.2`, `.4` | 10 | Yes, from the stream, when the switch is flipped on the TSS web page or by `POST /`. |
| DCU COMM and PUMP | `end_depress.6`, `.8` | 2 | Yes, from the stream. |
| DCU OXY, FAN, CO2 | `prep_o2.4`, `.8`, `.12`, `end_depress.5`, `.7`, `.9` | 6 | Yes against the web page, with the polarity assumption (0 is PRI or A). Wrong if NASA's answer is the opposite. |
| DCU BATT | `connect.3`, `end_depress.3` | 2 | No. The byte is always 0, so `dcu.batt` is `UNKNOWN`, the step is `blocked`, and the EV confirms by hand. |
| Wait steps (actor `HMD`) | `prep_o2.2`, `.6`, `.10`, `end_depress.1` | 4 | No. They read `suit.*`, which the stream does not carry, and the simulation ignores the switches. See the note below. |
| Manual steps | `connect.1`, `end_depress.10` | 2 | Never. TSS has no field for the umbilical. The EV confirms. |

Note on the wait steps. "Tanks < 10 psi" and "suit pressure = 4" never become true on this build. The two `>= 2950` conditions can be true just after the EVA is started, because the tanks start near 3000 psi and only drain (2997 psi measured 3 s after start). That is a pass that has nothing to do with the O2 switches, so it is not a verification. Rehearsing egress needs a mock mission feed. Rates for a mock are in reference [section 4](../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation).

What cannot be tested with physical hardware at all yet: in this build a physical BATT or COMM switch, or any of the four EV-1 UIA switches for EMU PWR, OXYGEN, WATER SUPPLY and WATER WASTE, cannot change what teams read (NASA question 10).

### Behaviours worth a test case each

- `UNKNOWN` never matches. `dcu.batt` `UNKNOWN` must block `connect.3`, and a raw 0 must never satisfy `end_depress.3` ("BATT – LOCAL").
- Stale data. A group older than its `stale_after_ms` blocks the step at the moment it goes stale, without a new update, and restarts any hold.
- Zeros before the EVA starts. `prep_o2.2` (`< 10` psi) must not pass on the zeros TSS reports before start.
- Steps already true when they become current. `end_depress.5` to `.9` are five "Verify" steps. With the DCU in its reset positions they all hold, so they complete in one pass with one `procedure.state`.
- Thresholds as data. Changing `2950` or the `within` tolerance in a copy of the file changes the engine's behaviour with no code change. No step number or threshold appears in code.
- Hold across updates. With updates 1.2 s apart, a `hold_ms` of 2000 is met on the third evaluation. A single false or `blocked` evaluation starts it again.
- Command races. A `confirm` whose `step_id` is no longer current gets `stale_step` and changes nothing (contract 4.4).
- Deviation. A tracked control out of position on two consecutive updates is reported; `UNKNOWN` and stale values are not.
- TSS restart. Subscriptions vanish and every switch returns to its default while a procedure is running.
- Flags as numbers. `1` and `true` are the same switch value in `EVA.json`.
- Bad datagrams. A packet with a wrong length or checksum, or a 4-byte status word, is skipped and the receive loop continues.
- Definition hash. The same file gives the same hash on both engines; `4.0` is written `4` in canonical JSON (contract 4.3).

## 7. Undecided things that are the backend owner's to decide or raise

| Item | State |
|---|---|
| Language, framework, process layout | Backend owner's choice. Unknown to the repository owner. |
| WebSocket port (8765 in the draft) and how the headset finds the laptop | undecided; backend owner and UI lead (contract section 8) |
| Whether to accept the contract as drafted | It is a proposal. Change it by pull request (section 9). |
| One engine or two | Current design: the laptop engine is the authority and the headset has a fallback engine. The repository owner has flagged, but not decided, a simpler alternative to raise with the mission leads: the headset engine is always in charge and the laptop receives procedure state. Most of the contract's complexity (section 6, and three of the eight open points in section 8) is the two-engine handover. |
| Suit telemetry source | undecided until NASA answers question 1. Keep it behind one abstraction. |
| Whether NASA allows two devices per team | Decided on our side: plan for both, laptop primary and headset with its own link as a fallback. It needs NASA's answer to question 3. |
| Subteam structure | The repository owner intends to ask the mission leads to make TSS access and the API one shared module. Not decided. |
| How the voice assistant and computer vision get procedure state inside the laptop | undecided; between the backend, AI and vision owners |
| Open points of the contract | Contract [section 8](../docs/backend/headset-backend-contract.md#8-open-points) |

All decisions and open items: [docs/context/decisions.md](../docs/context/decisions.md). Questions for NASA: [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md).

## 8. Suggestions for a first week

Suggestions only. The backend owner decides.

- Suggestion: run TSS locally with the commands in section 5 and watch a switch flip arrive.
- Suggestion: decode the stream in your language and check the codec against the eight verified packets in section 4.
- Suggestion: load `procedures/egress.json`, validate it against the schema, and compute its definition hash.
- Suggestion: read the contract end to end and send the client owner a list of what you would change, before writing server code.
- Suggestion: write the first shared conformance cases together with the client owner (contract section 7), starting with the hold and with `UNKNOWN`.
- Suggestion: fill the Backend tab of the team's Design Docs file, so reviewers see the design before the code.

## 9. What not to do

- Do not change [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md) or `procedures/*.json` or the schema on your own. The headset code depends on them. Propose the change in a pull request and get the client owner's review.
- Do not hard-code procedure steps or thresholds in an engine. Procedures are data files; that is decided.
- Do not write to TSS from the app, and do not send the requests listed as crashing in section 4.
- Do not treat `UNKNOWN`, missing or stale values as a match.
- Do not commit people's contact details or the team roster. The repository is public.
