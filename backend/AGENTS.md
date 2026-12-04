# Backend module: context for coding agents

Read the root [AGENTS.md](../AGENTS.md) first. This file holds only what is specific to the backend. Terms such as TSS, UIA, DCU, EVA, EV and HMD are in the root glossary. Others used here: LLM (large language model), HITL (human-in-the-loop test), C&W (caution and warning).

How statements are marked here:

| Mark | Meaning |
|---|---|
| measured | Observed on a locally built TSS, either in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md) (on commit `0fa19a4`, 2026-12-04) or for this file on 2026-12-04 (section 5, on commit `7dfc42b` unless another commit is named). |
| source | Read in NASA's C code, not run. |
| document | Stated in a document only. |
| proposal | A draft from the client owner that the backend owner may accept or change. |
| undecided | Nobody has decided. |

The runnable examples here are Python because it was at hand. That is not a recommendation of a language.

## 1. Purpose and status

- This folder is for the laptop program the headset connects to: the laptop's TSS link, the procedure engine, and the WebSocket server.
- The proposal also places speech-to-text, the local LLM and computer vision on a laptop. Whether they live in this module is for their owners.
- Status: empty, no code. Owner: other team members, not named in this public repository. Language, framework and file layout are the backend owner's choice, and the repository owner does not know which language is planned.
- The design belongs in the Backend tab of the team's Design Docs file, which is still an empty template. A component goes through design review before major implementation ([team-workflow.md, section 7](../docs/context/team-workflow.md#7-design-documents)).

The repository owner (Henry He) works on the headset client only and does not prescribe this module's internals.

## 2. What NASA and the proposal ask of the laptop side

NASA's requirements that reach the laptop side. The ids and the reading of who is concerned are those of [mission.md, section 4](../docs/context/mission.md#4-requirements); NASA assigns nothing to a machine.

| NASA id | Requirement | Why the laptop side is concerned |
|---|---|---|
| 3a (body text) | The device "must be able to retrieve" suit telemetry, DCU, spectrometer, camera, UIA and payload data from TSS "and display this information at any time". | The laptop is the primary TSS client. |
| 4a.1.a, SHALL | Display the EV's suit and biomedical data. | The data route (section 4). |
| 4a.3.a, SHALL | Display correct procedures for each POI station. | The procedure engine. |
| 4a.6.a, 4a.6.b, SHALL | A caution and warning system that alerts on off-nominal suit or biometric telemetry. | Undecided where alerts are computed (section 7). |
| 2b (body text) | "establish guardrails for mission-critical aspects of your design" against hallucination. | Checks that run outside the LLM. |

What the proposal committed the laptop side to. The short list; every statement with its part is in [proposal.md, section 3](../docs/context/proposal.md#3-backend-every-commitment). B is the proposal's "Software and Hardware Design Description", D its "Artificial Intelligence" part.

| Commitment | Proposal part |
|---|---|
| A rule-based procedure engine for the UIA and DCU procedures. Steps are structured data: instruction, required action, expected telemetry conditions. | B, Suit Procedure |
| Each step is checked by comparing switch states and values from TSS with the expected ones. The check is deterministic and independent of the LLM. | B, Suit Procedure; D, AI Safety |
| A wrong or skipped step raises an alert on the headset that names the step and says how to correct it. | B, Suit Procedure |
| A step completes and the engine advances by itself once every condition holds. | B, Suit Procedure |
| Suit telemetry is compared with predefined ranges all the time, independently of the procedure engine. Alerts still reach the EV when the model is slow or the laptop connection is unavailable. The proposal does not say which machine does the comparison. | B, Suit Procedure; D, AI Safety |
| On a team laptop: speech-to-text (Whisper small, stated as 2 GB RAM) and a local tool-using LLM (Gemma4 26B-A4B, about 20 GB RAM at Q4 quantization). The LLM acts through predefined tools that run as backend functions. | D |
| Headset to laptop over WebSockets. TSS to the laptop over UDP. | Appendix C; B, Suit Procedure |

Dates in the proposal's schedule that touch the backend. They are the team's plan, written before selection. All tests and the sprint table: [proposal.md, sections 10 and 11](../docs/context/proposal.md#10-human-in-the-loop-tests).

| Date | What |
|---|---|
| Dec 13 | End of HITL test 2 (telemetry, DCU states, procedures, C&W, on a mock TSS and then NASA's). Milestone: telemetry and C&W working on the TSS. |
| Jan 25 | HITL test 3: egress and ingress on a cardboard UIA mock-up. |
| Mar 28 | HITL test 6: network loss and a second device. Milestone: every SHALL requirement. |
| May 2 | HITL test 8: full EVA simulation on NASA's TSS. |
| May 16 to 20 | Test Week in the proposal's schedule. NASA's mission description says only "May 2027". |

- No backend milestone is written in any document. [decisions.md, section 3](../docs/context/decisions.md#3-milestones-of-the-client-design) lists the client's only.
- Nobody is named as the builder of a mock. The proposal's schedule has "Mock TSS" in the Procedures column for sprint 1 (Oct 25 to Nov 7). The client design plans a scripted mock mission feed inside the client core for its milestone M1; it is not written. No mock TSS server exists in this repository.
- Where the proposal no longer holds (source, measured): it says the backend retrieves everything "through UDP requests". The documented UDP protocol is a subscription stream, and it carries no suit telemetry (section 4). The full list of differences: [proposal.md, section 12](../docs/context/proposal.md#12-where-the-repo-now-differs).

## 3. Interfaces that already exist

| Thing | Where defined | State |
|---|---|---|
| Headset to backend message contract, v1 draft | [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md) | proposal |
| Egress procedure, 26 steps | [procedures/egress.json](../procedures/egress.json) | data; validates against the schema |
| Procedure file format | [procedures/procedure.schema.json](../procedures/procedure.schema.json), JSON Schema draft 2020-12 | data |
| How a step is evaluated, how a deviation is found | Contract [section 5](../docs/backend/headset-backend-contract.md#5-procedure-definitions) | proposal |
| Lint rules the schema cannot express | Contract [section 7](../docs/backend/headset-backend-contract.md#7-conformance-tests) | proposal; no lint code exists |
| Shared conformance cases, `procedures/tests/` | Contract section 7 | does not exist yet |
| Normalized state names (`uia.*`, `dcu.*`, `suit.*`, `error.*`, `eva.*`) | Contract [section 4.2](../docs/backend/headset-backend-contract.md#42-statemission-lh); TSS mapping in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md#3-uia-and-dcu-data) | names: proposal; mapping to TSS bytes: measured |
| TSS behaviour | [docs/shared/tss-reference.md](../docs/shared/tss-reference.md) | measured where marked, otherwise source |
| Headset client core in C#: TSS codec, TSS link, mission state | [client/](../client/README.md) | 379 unit tests pass (re-run 2026-12-04). Its three integration tests passed against a real TSS in the owner's run. Never imported into Unity. |
| The client's view of the backend link, `IBackendLink` | [docs/client/client-api.md](../docs/client/client-api.md) | interface designed, class not written |

### What the contract asks of a backend, as drafted

An index, not a second copy. The contract is the source; numbers are its sections.

| Section | Asks the laptop side to |
|---|---|
| 2 | Serve one WebSocket, `ws://<laptop-ip>:8765/v1`, one JSON object per text frame. The port is a draft value (8). |
| 3 | Use one envelope on every message; ignore unknown types and fields. |
| 4.1 | Answer `sys.hello` with `sys.welcome`, compare contract versions once, keep a heartbeat and a time-out. |
| 4.2 | Send `state.mission`: its own `tss.link` and five groups with `age_ms`, a group being `null` when it has no source. |
| 4.3 | Send `procedure.state`, always a full snapshot, with the definition's hash. |
| 4.4 | Answer every `procedure.command` with exactly one `procedure.ack`. |
| 4.5 | Answer `procedure.get` with `procedure.definition`. |
| 5 | Evaluate steps, holds and deviations by the rules given there. |
| 6 | Stop, adopt the headset's state and resume by the handover rules given there. |

### Where the draft reaches inside the laptop

These parts go beyond message shapes. They are part of the proposal, so the backend owner may accept, change or reject them.

- Section 5 fixes an evaluation model: when a step is evaluated, the "pass", the hold, the deviation rule with its tie-break, and how `rev` counts. It is there so that two engines give the same result. With one engine (undecided, section 7) most of it would not need to be shared.
- Section 7 says both engines run every conformance case "in CI" and that a lint runs "in CI". No CI (continuous integration) exists in this repository. How the backend is tested is its owner's decision.
- Sections 1 and 6 place the voice assistant and computer vision on the laptop, and say the laptop "uses the headset's state for the assistant and computer vision". That follows the proposal. How programs on the laptop are split is undecided.

### What the draft does not define

Found by a first reader on 2026-12-04. None of these has an answer in any document.

- `tss.team` appears in the example of section 4.2 and in no field table. The stream protocol's Ack carries no team number (source: one data byte). Over HTTP, `data/groups.json` gives a device's `group` and that group's `assigned_team` (measured).
- The types and meaning of `client`, `app_version`, `device_id` and `server_version`. `session_id` is only "for logs".
- Whether `sys.welcome` and `procedure.definition` carry `reply_to`. It is stated for `sys.pong` and `procedure.ack`, and for `sys.error` "when it answers a request".
- What the laptop does with a first message that is not `sys.hello`.
- A second client at the same time. The proposal's architecture figure has a second EV headset on WebSockets ([proposal.md, section 2](../docs/context/proposal.md#2-architecture-figure-in-words)).
- Names or messages for position (`imu` in TSS), payload devices and the spectrometer, which the proposal has the backend retrieve. `nav.*` and `geo.*` are reserved for the Navigation and Geology subteams and are empty.
- `alert.*` is reserved for the UI subteam and is empty.

## 4. TSS in practice for the laptop

- Full reference, with file and line numbers in NASA's source: [docs/shared/tss-reference.md](../docs/shared/tss-reference.md). Packet layout, message codes, the three interfaces and the verified test packets are there (sections 1 and 2) and are not repeated here.
- The reference is for every module. Its facts about TSS hold for any client. Where it gives advice on structure it uses the client as its example (`SwitchMapper`, `ISuitTelemetrySource`), and that does not bind the backend.
- Decided by the repository owner: follow the stream protocol as NASA's C source implements it, not as its README describes it where the two differ.
- TSS source: https://github.com/SUITS-Techteam/TSS2027. The reference describes commit `0fa19a4` (2026-12-03), rechecked on 2026-12-04. The runs made for this file (section 5) were on `7dfc42b`; where the newer build differs, the text says so. What changed between the two: [decisions.md, section 5](../docs/context/decisions.md#5-corrections-waiting-on-the-existing-documents).

### What trips a laptop client

- **Checks on received packets.** Validate by size (at least 11 bytes), length field and checksum. Do not require device ID 15 on what you receive: an Ack carries 15, telemetry carries the source device (1 DCU, 2 UIA; measured). The client's `PacketCodec.TryDecode` accepts any device ID and `TssLink` checks 15 on Acks only.
- **Identity is the source IPv4 address.** Two programs on one address are one device to TSS, and telemetry goes to whichever sent a valid packet last (measured). A backend and a Unity editor on the same laptop take each other's telemetry. The laptop and the headset need different addresses.
- **Subscriptions belong to the group.** With the headset on its own TSS link and in the same group, the headset's Subscribe or Unsubscribe changes what the laptop receives, and the reverse (measured with two devices).
- **Resubscribe every few seconds.** A TSS restart, staff moving the group, or staff toggling the web page clears subscriptions silently. A restart also resets every team's switches, position and payload progress.
- **Cadence.** Full state of each subscribed device about every 1.2 s on an idle server, a little faster while requests arrive, HTTP or UDP, for example about every 1.1 s with the web page open (measured). Single much shorter gaps were seen under POST load.
- **SPM telemetry** is 32 data bytes on `0fa19a4` and was 31 on `7dfc42b` (both measured). Accept both.
- Do not use the example Subscribe packet in NASA's README: its length field is wrong. The Ack example was also wrong at `7dfc42b` and is corrected at `0fa19a4`.

### More test packets

Whole datagrams captured from a local TSS on 2026-12-04, with the timestamps TSS sent. Each passes the length and checksum checks. They add to the packets in the [reference](../docs/shared/tss-reference.md#2-stream-protocol-udp-14141).

| Packet | Build | Hex |
|---|---|---|
| Ack, not assigned | `7dfc42b` | `6b123e28000c000f00040169` |
| DCU telemetry, every byte 0 | `7dfc42b` | `6b123e3500110001000300000000000061` |
| UIA telemetry, every byte 0 | `7dfc42b` | `6b123e3500110002000300000000000062` |
| DCU telemetry with `dcu.oxy` and `dcu.batt` true: byte 1 (OXY) is 1, byte 0 (BATT) stays 0 | `7dfc42b` | `6b123e3d00110001000300010000000068` |
| UIA telemetry with `uia.eva_power` and `uia.depress` true: bytes 0 and 5 are 1 | `7dfc42b` | `6b123e3d0011000200030100000000016a` |
| DCU telemetry with `dcu.batt` true: byte 0 (BATT) is 1 | `0fa19a4` | `6b123ee4001100010003010000000000b1` |

### Where suit telemetry is

- Suit telemetry, error flags, position and EVA status are not in the stream protocol. They are reachable only over the legacy interface or HTTP (measured).
- NASA has not said which route teams may use: question 1 in [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md). The same question asks for the team number, which sets the legacy port. Locally, team 0 and port 14142 work (section 5). The mission description also promises a Unity/Unreal plugin, and the TSS repository contains none (question 2).
- Decided by the repository owner for the shared design and the client: no transport is chosen for suit telemetry until NASA answers. On the client the choice sits behind `ISuitTelemetrySource` (not written). How the backend isolates the choice is its owner's decision.
- Until then the contract expects `suit`, `error` and `eva` in `state.mission` to be `null` when the sender has no source (contract 4.2).
- Cost of the legacy route: TSS answers one request per team port per loop pass, about one reply every 1.1 s when requests are sent back to back (measured, in the reference). Three sections, for example telemetry, errors and position, therefore take over 3 s per round.
- The data itself: the template is `data/EVA.json` in the TSS repository, and a team's live copy is `GET /data/instances/<team>/EVA.json`. Sections and keys (source): `telemetry` (23 keys, listed in reference [section 4](../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation)), `status` (`started`), `error` (`fan_error`, `oxy_error`, `power_error`, `scrubber_error`), `imu` (`posx`, `posy`, `heading`), `uia` and `dcu` (six keys each, section 5), `ssu`, `spm`, `spec`.

### Defects in TSS that affect an engine

| Defect | Effect | State |
|---|---|---|
| DCU battery byte (byte 0) is always 0 on builds before `0fa19a4` | On such a build "BATT – UMB" and "BATT – LOCAL" cannot be verified, and reading 0 as `LOCAL` would pass a step falsely. A packet does not say which build sent it. The client still reports `dcu.batt` as `UNKNOWN` by default. | measured on `7dfc42b`. Fixed in `0fa19a4`: byte 0 follows `dcu.batt`, 0 on the LOCAL side and 1 on the UMB side of the web page switch (measured). What the physical DCU sends is NASA question 5. |
| Polarity of DCU OXY, FAN and CO2 | NASA's sources disagree on whether 0 is PRI or SEC. The reference follows the TSS web page: 0 is PRI (for CO2: A, an assumption). NASA's answer may flip it. Suggestion: keep the mapping in one place, as the client does in `SwitchMapper`. | undecided, NASA question 6 |
| The simulation ignores every UIA and DCU switch | Venting, tank fill and suit pressurization never run. Telemetry does not react to the procedure. | measured on `0fa19a4` and on `7dfc42b` |
| Tank pressure is storage × 30, capped at 3000 psi | "> 3000 psi" can never pass. `egress.json` uses `>= 2950`. | measured |
| Values read 0 until the EVA is started | Tank pressures, suit pressures and heart rate are 0 before start and after reset. `< 10 psi` would pass on those zeros without the `eva.started` condition. | measured |
| Switch values can arrive as numbers | A switch written over HTTP as `1` is stored as the number 1, not `true`. The stream still sends 1 for it. A word such as `True` or `on` is stored as text and the stream sends 0. | measured |
| Several values sit outside NASA's ranges | For example `coolant_storage` 0 and `suit_pressure_oxy` 0, permanently. Range alerts would fire on this build. | measured |

Details and more defects: reference sections [3](../docs/shared/tss-reference.md#3-uia-and-dcu-data) and [4](../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation).

### Requests that can crash or corrupt TSS

From the reference, [section 5](../docs/shared/tss-reference.md#5-other-interfaces):

- Never send legacy command 2020.
- Never use any `spec.*` route over HTTP. `eva.spec.*` is safe.
- Always send an exact `Content-Length: ` header on a POST. `curl -d` does.
- Never send a legacy request (8 bytes or longer) to port 14141. Commands 1 to 6 and 15 register your address in the staff device list (measured); 3003 and 3004 do too (read, not run).
- Never send legacy command 3003 or 3004 to a team port. They replace the team's whole `spm` or `ssu` section and switch TSS's own simulation of that device off for the team (read, not run).
- Writes (HTTP POST, legacy commands 2001 to 2019) are for test scripts only, never for the app.

## 5. Run TSS locally and drive it without hardware

Every command in this section was run for this file on 2026-12-04, on Linux, against a scratch copy of TSS at commit `7dfc42b`. The output shown is what was seen. The code blocks were then extracted from this file and run once more as printed. They were not repeated as printed on `0fa19a4`. That commit also builds with `./build.bat` (measured), and the one difference known in the output below is DCU byte 0 after the BATT POST.

- Needs: `git`, `gcc` (`build.bat` is one `gcc` command), Python 3, `curl`. The headless start also uses `mkfifo` and `stdbuf` (GNU coreutils 9.4 here).
- Not run: the public `git clone`, since the copy came from a local clone, and anything on macOS or Windows. The team develops on Macs ([team-workflow.md, section 1](../docs/context/team-workflow.md#1-who-develops-where)). The reference says TSS builds on macOS with `./build.bat` (document). On a Mac the terminal start below needs neither `mkfifo` nor `stdbuf`; whether a Mac has `stdbuf` was not checked.

### Build and start

```bash
git clone https://github.com/SUITS-Techteam/TSS2027 && cd TSS2027 && git checkout 7dfc42b
./build.bat                      # a one-line gcc command; "sh build.bat" also worked
```

TSS exits when its standard input receives a line or closes. In a terminal, run `./server.exe`, leave the terminal open, and set `TSS` by hand to the address it prints. Headless, as run here:

```bash
mkfifo tss.stdin
nohup stdbuf -oL ./server.exe <> tss.stdin > tss.log 2>&1 &
sleep 1
grep "Launching Server" tss.log
export TSS=$(grep -o 'IP: [0-9.]*' tss.log | cut -d' ' -f2)
```

```text
Launching Server at IP: 192.0.2.2:14141
```

- The commands below read the address from the shell variable `TSS`. It was `192.0.2.2` here.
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

`online` and `last_seen` vary. `online` read `False` on some runs here straight after the listener exited. What matters is `'group': -1`: registered, not assigned.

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

Afterwards `groups.json` shows the device with `'group': 0` and group A with `"assigned_team": 0`.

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
- DCU byte 0 (BATT) is still 0 although `dcu.batt` is `true` in `EVA.json`: the battery defect of `7dfc42b`. A build of `0fa19a4` printed `010000000000` for the DCU after the BATT POST alone.
- Tank pressure is about 2997 psi just after start, and suit pressure stays near 0.

The other switches follow the same pattern, with the key names of `EVA.json`. Run for this file: `eva.uia.eva_power`, `eva.uia.depress`, `eva.dcu.oxy`, `eva.dcu.batt`. Not run: `eva.uia.eva_water_supply`, `eva.uia.eva_water_waste`, `eva.uia.eva_oxy`, `eva.uia.oxy_vent`, `eva.dcu.fan`, `eva.dcu.pump`, `eva.dcu.co2`, `eva.dcu.comm`.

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

## 6. Test ideas for an engine

Test ideas, not design. The numbers come from [procedures/egress.json](../procedures/egress.json), counted by script, set against the TSS reference.

### The 26 egress steps against TSS

| Kind | Steps | Count | Can TSS verify it |
|---|---|---|---|
| UIA switch steps | `connect.2`, `connect.4`, `prep_o2.1`, `.3`, `.5`, `.7`, `.9`, `.11`, `end_depress.2`, `.4` | 10 | Yes, from the stream, when the switch is flipped on the TSS web page or by `POST /`. |
| DCU COMM and PUMP | `end_depress.6`, `.8` | 2 | Yes, from the stream. |
| DCU OXY, FAN, CO2 | `prep_o2.4`, `.8`, `.12`, `end_depress.5`, `.7`, `.9` | 6 | Yes against the web page, with the polarity assumption (0 is PRI or A). Wrong if NASA's answer is the opposite. |
| DCU BATT | `connect.3`, `end_depress.3` | 2 | On `0fa19a4`: yes, from the stream, for a reader that trusts byte 0 (0 LOCAL, 1 UMB; measured against the web page). On `7dfc42b`: no, the byte is always 0. With the client's default the battery is `UNKNOWN` on either build, the step is `blocked`, and the EV confirms by hand. |
| Wait steps (actor `HMD`) | `prep_o2.2`, `.6`, `.10`, `end_depress.1` | 4 | No. They read `suit.*`, which the stream does not carry, and the simulation ignores the switches. See the note below. |
| Manual steps | `connect.1`, `end_depress.10` | 2 | Never. TSS has no field for the umbilical. The EV confirms. |

Total on `7dfc42b`: 12 of the 26 steps can be verified from the stream with no assumption (the UIA steps, COMM and PUMP), 18 with the polarity assumption. The other 8 (BATT, wait and manual steps) need the EV's confirmation. On `0fa19a4` the two BATT steps can join them when byte 0 is trusted: 14 and 20, leaving 6.

Note on the wait steps. "Suit pressure = 4" never becomes true, and "Tanks < 10 psi" only after more than two hours of draining (calculated in the reference). The two `>= 2950` conditions are true just after the EVA is started, for the first 128 ticks (calculated in the reference; about 2.5 minutes), because the tanks start near 3000 psi and only drain (2997 psi measured a few seconds after start). That is a pass that has nothing to do with the O2 switches, so it is not a verification. Rehearsing egress therefore needs mock mission data, which nobody is named to build (section 2). Rates for a mock are in reference [section 4](../docs/shared/tss-reference.md#4-suit-telemetry-and-the-simulation).

Physical hardware: on `7dfc42b` a physical BATT or COMM switch, or any of the four EV-1 UIA switches for EMU PWR, OXYGEN, WATER SUPPLY and WATER WASTE, could not change what teams read. NASA rewrote that command table in commit `e8b12b6` (2026-11-23), and it is the same at `0fa19a4`: on a team port, legacy commands 2001 to 2004 and 2009 to 2016 set all twelve switches (measured). How the physical devices will send them is NASA question 10.

### Behaviours worth a test case each

- `UNKNOWN` never matches. `dcu.batt` `UNKNOWN` blocks `connect.3`. While the battery byte is not trusted (the client's default, and the only safe reading on a build before `0fa19a4`), a raw 0 does not satisfy `end_depress.3` ("BATT – LOCAL").
- Stale data. A group older than its `stale_after_ms` blocks the step at the moment it goes stale, without a new update, and restarts any hold.
- Zeros before the EVA starts. `prep_o2.2` (`< 10` psi) does not pass on the zeros TSS reports before start.
- Steps already true when they become current. `end_depress.5` to `.9` are five "Verify" steps. With the DCU in its reset positions they all hold, so under the contract's section 5 they complete in one pass with one `procedure.state`.
- Thresholds as data. Changing `2950` or the `within` tolerance in a copy of the file changes the engine's behaviour with no code change.
- Hold across updates. With updates 1.2 s apart, a `hold_ms` of 2000 is met on the third evaluation. A single false or `blocked` evaluation starts it again.
- Command races. A `confirm` whose `step_id` is no longer current gets `stale_step` and changes nothing (contract 4.4).
- Deviation. A tracked control out of position on two consecutive updates is reported; `UNKNOWN` and stale values are not.
- TSS restart. Subscriptions vanish and every switch returns to its default while a procedure is running.
- Flags as numbers. `1` and `true` are the same switch value in `EVA.json`.
- Bad datagrams. A packet with a wrong length or checksum, or a 4-byte status word, is skipped and the receive loop continues.
- Definition hash. The same file gives the same hash on both engines; `4.0` is written `4` in canonical JSON (contract 4.3).

A hash to compare against. The contract plans one expected hash per procedure file in `procedures/tests/`, which does not exist. Computed for this file on 2026-12-04 by two independent implementations (Node.js and Python) of the contract's rule, RFC 8785 canonical JSON of the parsed object:

```text
procedures/egress.json   git blob 5546acb   canonical form 8020 bytes
sha256:b47d7275c050e0528f987ee23716c1872ebff3e91f8a811b661afb43be628964
```

It is a computed value, not an agreed conformance case, and it changes with any edit to the file. `git hash-object procedures/egress.json` tells whether the file is still the one hashed.

## 7. Undecided things that are the backend owner's to decide or raise

| Item | State |
|---|---|
| Language, framework, process layout | Backend owner's choice. Unknown to the repository owner. |
| WebSocket port (8765 in the draft) and how the headset finds the laptop | undecided; backend owner and UI lead (contract section 8) |
| Whether to accept the contract as drafted | It is a proposal. The client design's milestone M0 counts it agreed when "Leads and Backend owner sign off"; no sign-off is recorded. Who settles a disagreement is not written anywhere. |
| One engine or two | Current design: the laptop engine is the authority and the headset has a fallback engine. The repository owner has flagged, but not decided, a simpler alternative to raise with the mission leads: the headset engine is always in charge and the laptop receives procedure state. Most of the contract's complexity (section 6, and three of the eight open points in section 8) is the two-engine handover. |
| Where cautions and warnings are computed | undecided, and no document names who decides. The proposal names no machine. The client design computes alerts on the headset (`AlertService`, not written) "wherever suit telemetry reaches the headset". The proposal's schedule has "Caution and warning alerts" in the UI column (sprint 3). `alert.*` is reserved for UI and empty. `state.mission` carries the `suit` and `error` groups to the headset. No document puts alert computation on the backend, and none rules it out. |
| Suit telemetry source | undecided until NASA answers question 1. |
| Team number and legacy port at Test Week | unknown; part of NASA question 1. |
| Whether NASA allows two devices per team | Decided on our side: plan for both, laptop primary and headset with its own link as a fallback. It needs NASA's answer to question 3. |
| Who builds a mock TSS or mock mission data | Nobody is named (section 2). |
| Subteam structure | The repository owner intends to ask the mission leads to make TSS access and the API one shared module. Not decided. |
| How the voice assistant and computer vision get procedure state inside the laptop | undecided; between the backend, AI and vision owners |
| Open points of the contract, and what it does not define | Contract [section 8](../docs/backend/headset-backend-contract.md#8-open-points); section 3 above |

All decisions and open items: [docs/context/decisions.md](../docs/context/decisions.md). Questions for NASA: [docs/shared/nasa-questions.md](../docs/shared/nasa-questions.md).

## 8. Suggestions for a first week

Suggestions only. The backend owner decides.

- Suggestion: run TSS locally with the commands in section 5 and watch a switch flip arrive.
- Suggestion: check your stream decoder against the verified packets in the reference and the six in section 4.
- Suggestion: load `procedures/egress.json`, validate it against the schema, and compare its definition hash with the one in section 6.
- Suggestion: read the contract end to end and send the client owner a list of what you would change, before writing server code.

## 9. Constraints that come from outside this module

- [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md), `procedures/*.json` and the schema are shared. The client core already uses the contract's field names (section 4.2), and both planned engines are to run the same procedure files. Suggestion: propose changes in a pull request and ask the client owner to review.
- The proposal commits the engine to steps as structured data, and the repository owner decided those are the files in `procedures/`. A step or threshold written into engine code would break both.
- TSS writes are for test scripts, not the app. The requests listed as crashing in section 4 are never sent.
- `UNKNOWN`, missing or stale values are never a match (contract 4.2).
- The repository is public: no contact details and no team roster.
