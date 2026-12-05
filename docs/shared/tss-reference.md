# TSS 2027 reference

What the NASA Telemetry Stream Server does, read from its C source and checked by running it. It is for every module: backend, computer vision and client. Use this instead of the TSS README where the two disagree: the README's example Subscribe packet is invalid, and it contradicts itself on switch polarity.

- Source: `SUITS-Techteam/TSS2027` at commit `0fa19a4` (2026-12-03), checked on 2026-12-04. First written against `7dfc42b` (2026-11-19). NASA still marks the repository "not the final version", so recheck this page when it changes.
- "Measured" means observed on 2026-12-04 on a server built from `0fa19a4` with `./build.bat` on Linux, unless another build is named. Everything else is from reading the code.
- File references are paths and line numbers in the TSS repository at `0fa19a4`.
- Where `7dfc42b` behaved differently, one clause says so, for anyone still running the older build. A packet does not say which build sent it. The changes did not land in one commit, so a build between the two can show a mix: the legacy command table changed at `e8b12b6` and the SPM length at `37be61a` (both 2026-11-23), and the battery byte only at `0fa19a4` (2026-12-03) (read, `git log`). On a build in between, legacy command 2011 sets `dcu.batt` in the JSON while byte 0 of the DCU packet still reads 0 (read, not run).
- Advice on structure uses the client as its example. It does not bind the other modules.

## 1. Three interfaces

| Interface | Where | Carries | In the README |
|---|---|---|---|
| Stream protocol | UDP 14141 | UIA switches, DCU switches, one payload device (SPM or SSU) | Yes |
| Legacy request/reply | UDP 14142 + team number | Eight of the nine sections of the team's `EVA.json` as JSON text (all but `spm`), including suit telemetry | No |
| HTTP | TCP 14141 | The whole `EVA.json`; also the web UI's switch and admin controls | Requires UDP "instead of a HTTPS connection" (`README.md:120`) |

Suit telemetry, error flags, position and EVA status are not in the stream protocol (`src/data.c:1435-1509`). They are reachable only through the legacy interface or HTTP, and NASA has not said which is allowed (see [question 1](nasa-questions.md#1-how-do-teams-read-suit-telemetry-in-2027)). The client design puts them behind one `ISuitTelemetrySource` (not written yet) so the transport can change later.

## 2. Stream protocol (UDP 14141)

### Packet layout

All multi-byte fields are big-endian. (`src/network.c:588-621` builds, `src/network.c:628-646` reads)

| Offset | Size | Field | Notes |
|---|---|---|---|
| 0 | 4 | Timestamp, uint32 | UNIX seconds. TSS does not check it on receive. |
| 4 | 2 | Packet length, uint16 | Whole datagram: 10 + data + 1. |
| 6 | 2 | Device ID, uint16 | 15 for every packet a team sends. |
| 8 | 2 | Message code, uint16 | See below. |
| 10 | n | Data | |
| 10 + n | 1 | Checksum | XOR of every byte before it, starting from 0. |

TSS does not treat a packet as a stream packet, and sends no Ack, if it is shorter than 11 bytes, if its length field differs from the bytes received, if its checksum is wrong, or if its device ID is not 15 (measured; `src/network.c:631-639`, `src/server.c:304-309`). Such a datagram of 8 bytes or more is then read as a legacy request, with bytes 4 to 7 as the command number (read, `src/server.c:310-343`). The measured cases got no reply because those bytes were not a legacy command. A command from 1000 to 2999 gets a 4-byte status, and some commands register the sender: see section 5. Apply the length and checksum checks to packets you receive. Do not require device ID 15 there: telemetry carries the source device's ID (1 to 4) and only an Ack carries 15.

### Messages

| Code | Name | Direction | Data |
|---|---|---|---|
| 1 | Subscribe | team → TSS | 2 bytes: device ID, uint16 |
| 2 | Unsubscribe | team → TSS | none; clears the payload-device subscription only |
| 3 | Telemetry | TSS → team | the device's state; header device ID says which device |
| 4 | Ack | TSS → team | 1 byte: 0 ok, 1 device not assigned to a team yet, 2 bad Subscribe (unknown device, or data not 2 bytes) |

A device that is not in a group, or whose group has no team, gets Ack 1 for every Subscribe and Unsubscribe, even one that would otherwise get Ack 2 (unknown device or wrong data length) (measured with Subscribe UIA, Unsubscribe and a Subscribe for device 9; `src/groups.c:375-379`). The packet must still pass the length, checksum and device ID checks.

| Device ID | Device | Stream data |
|---|---|---|
| 1 | DCU | 6 bytes |
| 2 | UIA | 6 bytes |
| 3 | SPM, Solar Power Module | 32 bytes (measured). Build `7dfc42b` sent 31, with the last float cut short. Accept 31 as well if an older server may be in use. |
| 4 | SSU, Seismometer Sensing Unit | 34 bytes |
| 5 | CTS, Comm Tower Station | none yet: Subscribe is acked, nothing is sent (measured) |
| 6 | XRF scanner | none yet: Subscribe is acked, nothing is sent (measured) |
| 15 | Team device | |

### Behaviour

- **Full state on a timer.** TSS sends the complete state of each subscribed device at most once per clock second, whether or not anything changed (`src/groups.c:438-458`). Its main loop makes 12 waits of 0.1 s per pass, one each for the HTTP listener, the ten team ports and port 14141 (read, `src/network.c:389-393`; the calls are at `src/server.c:67, 199-200, 291`), so an idle pass takes about 1.2 s and packets arrive every 1.21 to 1.25 s (measured over 110 packets, mean 1.22 s). A wait ends early when its socket or an open HTTP connection has data (read, `src/network.c:397-409`), so any request shortens a pass, HTTP or UDP, your own included. With the TSS web page open in headless Chrome 153 the gaps were 1.11 to 1.13 s, and with legacy reads sent back to back the replies came 1.11 to 1.13 s apart (both measured). While a script sent POSTs, almost all gaps stayed between 1.11 and 1.15 s. A single gap far below that was seen in two runs: 0.1 s in the first run, whose raw output is not on file, and 0.003 s among 214 gaps in a 240 s run. A 40 s run had none (measured). An earlier run on `7dfc42b` with a browser open saw an average of 1.07 s and gaps down to 0.2 s; its date, browser and packet count were not recorded. It was not reproduced on 2026-12-04: with the page open in headless Chrome 153 a build of `7dfc42b` gave 1.11 to 1.13 s over 80 packets, the same as `0fa19a4`. Do not assume a fixed period. A flipped switch shows up as much as about 1.25 s later.
- **Subscriptions.** DCU and UIA can be subscribed at any time and cannot be unsubscribed over UDP. The payload devices (3 to 6) share one slot; subscribing to one replaces the other (measured). NASA's developer notes say a way to unsubscribe from DCU and UIA may be added, possibly an Unsubscribe that carries a device ID (`src/README.md:165`). Send Unsubscribe with no data, as now, and do not rely on DCU and UIA surviving an Unsubscribe that has data.
- **Subscriptions belong to the group, not the device.** Every team device in the same group receives every subscribed stream, and a Subscribe or Unsubscribe from one device changes what all of them receive (measured with two devices). (`src/groups.c:380-404, 425-432`)
- **One socket.** TSS sends an Ack to the sender of the packet it answers, and telemetry to the address and port your last valid packet came from. Send and receive on the same socket. (`src/groups.c:348-354, 368, 428-431`)
- **Acks are not matched to requests.** They carry no sequence number and arrive mixed in with telemetry, 0 to 1.1 s after the request (measured over 50 requests). Dispatch on device ID and message code.
- **Not everything on the socket is a header packet.** TSS can answer an odd datagram with a bare 4-byte status word (`src/server.c:310-336`). The receive loop must skip anything that fails validation, not stop.
- **No keepalive and no expiry.** After one Subscribe and 330 s of silence the stream was still arriving (measured). But subscriptions are cleared silently by a TSS restart, by staff moving the group to another team, and by staff toggling them on the web page (each measured, the last two by `POST /groups`, the request type the web page uses; the page sends one field at a time, `frontend/index.js:767, 777-786`, and the toggle was measured with the four-field body of NASA's notes, `src/README.md:155`). Re-send Subscribe for DCU and UIA every few seconds, and for the payload device while at its station; it is harmless to repeat, and it is the only health check the stream protocol has. The staff page shows a device as online only if it sent something in the last 3 seconds (`src/groups.h:18`, `src/groups.c:93-95`); that flag does not stop telemetry.
- **A restart wipes team state and subscriptions.** TSS copies its template over every team's state at start (`src/data.c:29-30, 93-125`): switches, position, payload progress and the EVA start all return to defaults. Group and team assignments survive (they are reloaded from `data/groups.json`, `src/groups.c:303-325`), so the next Subscribe is acked 0 (measured).
- **Identity is the IP address.** A device is recognised by source IPv4 address and keeps one reply address. A new address appears as a new unassigned device and gets Ack 1 until staff assign it. Two programs on one address (the Unity editor and the backend on the same laptop, or two devices behind one NAT address) are a single device to TSS: telemetry goes only to whichever sent a valid packet last, whatever its message code (measured). The laptop and the headset need different addresses. (`src/groups.c:50-55, 364-368`)
- **One device per team is not enforced.** The README states it as a rule (`README.md:168`); the code lets any number of devices join a group, up to 64 devices in all. (`src/groups.c:50-71, 148-155, 425-432`)
- **Teams only read.** TSS ignores every message code from a team except 1 and 2 (measured with codes 3 and 9; `src/groups.c:370-373`).

### Verified test packets

Use these in codec tests. Do not use the README's example Subscribe packet: its "Full packet bytes" line has length bytes `00 0c` for a 13-byte packet, so its checksum does not match either, and TSS does not answer it (measured; `README.md:220`, `src/network.c:634-639`). The field list printed above it (`00 0d`, checksum `42`) is right and gives the Subscribe SSU packet below. The README's example Ack is valid at `0fa19a4` and is the same as "Ack, ok" below; at `7dfc42b` its length field was wrong. The README's SSU telemetry example is valid and can serve as a 34-byte SSU vector (the README calls it 33 bytes).

Built by hand with timestamp `0x691B90A7`, the one the README uses. Each passes the length and checksum rules. The five team packets were sent as printed and acked 0 (measured).

| Packet | Hex |
|---|---|
| Subscribe UIA | `691b90a7000d000f0001000244` |
| Subscribe DCU | `691b90a7000d000f0001000147` |
| Subscribe SSU | `691b90a7000d000f0001000442` |
| Subscribe SPM | `691b90a7000d000f0001000345` |
| Unsubscribe | `691b90a7000b000f000243` |
| Ack, ok | `691b90a7000c000f00040042` |
| Ack, not assigned | `691b90a7000c000f00040143` |
| Ack, bad Subscribe | `691b90a7000c000f00040240` |
| UIA telemetry, all switches off | `691b90a700110002000300000000000055` |

Whole datagrams captured on 2026-12-04, with the timestamps TSS sent. Each passes the length and checksum rules.

| Packet | Build | Hex |
|---|---|---|
| DCU telemetry with `dcu.batt` true: byte 0 is 1 | `0fa19a4` | `6b1265fd001100010003010000000000f3` |
| SPM telemetry, power off: 32 data bytes, tilt x 5.0 | `0fa19a4` | `6b1263fe002b00030003000000000000000040a0000000000000000000000000000000000000000000002f` |
| SPM telemetry, power on, status 2 (leveling), sun azimuth hint 90.0 | `0fa19a4` | `6b126407002b00030003010200000000000040a000000000000000000000000000000000000042b4000024` |
| SPM telemetry, status 3 (deploying), level and level locked, tilt x -0.9694 | `0fa19a4` | `6b1265a1002b000300030103000101000000bf782a990000000000000000000000000000000042b4000016` |
| SSU telemetry, power off: both drill temperatures -25.0 | `0fa19a4` | `6b126387002d0004000300000000000000000000c1c800000000000000000000000000c1c800000000000000b7` |
| SSU telemetry, unit complete after a full run (drill, retract, deploy, launch lock): status byte 255, mode BB, both sensors 2 (deployed), both drill states 5 (deployed), both depths 0.0, keep-out 2 (active) | `0fa19a4` | `6b12762f002d0004000301ff0102050000000000c13000000000000002050000000000408800000000000002ce` |
| SSU telemetry, status byte 255 with the drill states set by `POST /` and no drilling to depth: mode SP, both drill states 5 (deployed), both sensors still 1 (primed), SP depth 4.0, keep-out 2 (active). Not what a completed unit sends. | `0fa19a4` | `6b1263b2002d0004000301ff0001050040800000c06000000000000001050000000000c12000000000000002ff` |
| SPM telemetry, power off: 31 data bytes | `7dfc42b` | `6b126a5d002a00030003000000000000000040a000000000000000000000000000000000000000000084` |

## 3. UIA and DCU data

Each byte is the raw value TSS holds: 0 or 1, never inverted. (`src/data.c:1383-1392, 1436-1458`)

### UIA, device 2

| Byte | Switch | TSS key | 0 | 1 | Name in the contract |
|---|---|---|---|---|---|
| 0 | EMU PWR | `uia.eva_power` | OFF | ON | `uia.emu_power` |
| 1 | WATER SUPPLY | `uia.eva_water_supply` | CLOSED | OPEN | `uia.water_supply` |
| 2 | WATER WASTE | `uia.eva_water_waste` | CLOSED | OPEN | `uia.water_waste` |
| 3 | OXYGEN EMU-1 | `uia.eva_oxy` | CLOSED | OPEN | `uia.o2_supply` |
| 4 | O2 VENT | `uia.oxy_vent` | CLOSED | OPEN | `uia.o2_vent` |
| 5 | DEPRESS PUMP | `uia.depress` | OFF | ON | `uia.depress_pump` |

Byte 5 is the switch the procedure text calls "DEPRESS PUMP PWR". The panel prints "DEPRESS PUMP" under the toggle and "PWR" beside it.

### DCU, device 1

| Byte | Switch | TSS key | 0 | 1 | Name in the contract | State |
|---|---|---|---|---|---|---|
| 0 | BATT | `dcu.batt` | LOCAL | UMB | `dcu.batt` | Follows the switch (measured). Always 0 at `7dfc42b`. NASA has not confirmed what the physical DCU sends (question 5). |
| 1 | OXY | `dcu.oxy` | PRI | SEC | `dcu.oxy` | Polarity unconfirmed |
| 2 | COMM | `dcu.comm` | A | B | `dcu.comm` | OK |
| 3 | FAN | `dcu.fan` | PRI | SEC | `dcu.fan` | Polarity unconfirmed |
| 4 | PUMP | `dcu.pump` | CLOSED | OPEN | `dcu.pump` | OK |
| 5 | CO2 | `dcu.co2` | A (TSS label: PRI) | B (TSS label: SEC) | `dcu.co2` | Polarity unconfirmed; A = PRI is our assumption |

Three things for any reader of these bytes to handle (the client does it in `SwitchMapper`), and one for readers of the JSON:

- **Battery.** Byte 0 is the raw `dcu.batt` flag (`src/data.c:1440`). Measured: with `dcu.batt` true the DCU data is `010000000000`, and on the web page the BATTERY switch gives 0 on its LOCAL side and 1 on its UMB side. NASA's sources agree that 0 is LOCAL and 1 is UMB: both README tables (`README.md:97, 189`; the packet table says SUIT for LOCAL), the web page labels and the code comment (`src/data.c:1437`). At `7dfc42b` the byte was always 0, because the code looked for `dcu.batt.lu`. Read 0 as `LOCAL` only when the server is known to be `0fa19a4` or later. On an older build 0 carries no information, and reading it as `LOCAL` would pass "BATT – LOCAL" falsely. A 32-byte SPM packet does not show that the battery byte is fixed: commits `37be61a` to `ed76f13` send 32 bytes and still send 0 for BATT (read, `git show <commit>:src/data.c`, lines 1440 and 1476). Keep that choice in one setting (in the client: `SwitchMapper.BatteryByteTrusted`). What the physical DCU reports in each position is still question 5 for NASA.
- **Polarity of OXY, FAN and CO2.** NASA's sources disagree. The README's peripheral table (`README.md:98-102`) and the TSS web UI say 0 is PRI. The README's packet table (`README.md:190-194`) and the simulation functions that connect switches to telemetry, which never run in this build (section 4), say 1 is PRI. The table above follows the web UI, which is what a developer sees when flipping switches in testing. Keep the mapping in one table so it can be flipped in one place.
- **CO2 naming.** NASA's sources use two sets of names, and that A means PRI is our assumption. It is one of the questions for NASA.
  - PRI/SEC: the switch labels on the TSS web page, in both README tables and on the photographed DCU.
  - A/B: the README's DCU paragraph ("scrubber A", "scrubber B"), the telemetry keys `scrubber_a_co2_storage` and `scrubber_b_co2_storage`, and NASA's mission description and sample procedure ("Verify CO2 – A"). The normalized name follows the procedure wording.
  - One thing supports the assumption: the web page labels `scrubber_a_co2_storage` "Scrubber Primary".
- **Values may arrive as numbers.** This is about the JSON read over the legacy interface or HTTP. The stream bytes are always 0 or 1. A switch written over HTTP as `1` is stored as the number 1, not `true`, and the stream still sends 1 for it. A word such as `True` or `on` is stored as text, and the stream sends 0 for it (measured with `batt=1`, `oxy=True` and `fan=on`; `src/data.c:1383-1392, 1669-1690`). A JSON reader must accept a number or a boolean for a flag.

## 4. Suit telemetry and the simulation

`EVA.json` section `telemetry` has 23 fields; the `suit.*` names of the contract are the same keys, without `eva_elapsed_time`. `eva.started` is TSS `status.started`, and `eva.elapsed_s` is a clock of our own.

NASA's ranges document gives a minimum and maximum for each of the 22 values below, and none for `eva_elapsed_time`. It gives no numeric caution level, but it asks for one:

- Resource values: the user "should be alerted if the values are nearing their minimum nominal value, even if they are still within range".
- Suit CO2, helmet CO2 and other-gas pressure, and temperature: notify when they are nearing their maximum.
- Fans: notify "if the fan speed deviates from 30,000 RPM".

The thresholds for "nearing" are ours to choose. The document's last section, Handling Error Scenarios, gives the response to each off-nominal value, for example swapping to the secondary fan and returning as soon as possible.

| Field | Unit | Min | Max |
|---|---|---|---|
| `primary_battery_level`, `secondary_battery_level` | % | 20 | 100 |
| `oxy_pri_storage`, `oxy_sec_storage` | % | 20 | 100 |
| `oxy_pri_pressure`, `oxy_sec_pressure` | psi | 600 | 3000 |
| `suit_pressure_oxy` | psi | 3.5 | 4.1 |
| `suit_pressure_co2` | psi | 0 | 0.1 |
| `suit_pressure_other` | psi | 0 | 0.5 |
| `suit_pressure_total` | psi | 3.5 | 4.5 |
| `helmet_pressure_co2` | psi | 0 | 0.15 |
| `fan_pri_rpm`, `fan_sec_rpm` | rpm | 29000 | 31000 |
| `scrubber_a_co2_storage`, `scrubber_b_co2_storage` | % | 0 | 60 |
| `temperature` | °C | 10 | 32 |
| `coolant_storage` | % | 80 | 100 |
| `coolant_liquid_pressure` | psi | 100 | 700 |
| `coolant_gas_pressure` | psi | 0 | 700 |
| `heart_rate` | bpm | 50 | 160 |
| `oxy_consumption`, `co2_production` | psi/min | 0.05 | 0.15 |
| `eva_elapsed_time` | simulation ticks | | |

What the current build does (measured, unless a bullet says calculated or read):

- **The simulation ignores every UIA and DCU switch.** Two teams ran side by side for 1,633 ticks, one with switches and error flags changed, and no telemetry field differed. The functions that connect switches to telemetry return immediately because of an inverted check (`src/data.c:354, 372, 424, 510, 716, 735, 810, 864, 919`). Venting, tank fill, suit pressurization, fan and scrubber switching, and error effects never run. Those functions also read UIA keys that are not in `EVA.json` (`uia.eva1_power` and seven more, `src/data.c:2126-2147`), so repairing the checks alone would not connect the UIA switches (read).
- **Two egress wait steps cannot complete in a rehearsal, and two pass for the wrong reason.** Suit oxygen pressure stays 0, so "suit pressure = 4" never becomes true. The tanks drain only at their slow in-EVA rate, so "Tanks < 10 psi" becomes true only after about 7,670 ticks, more than two hours (calculated from the configured rate, not run that long). The two `>= 2950` psi fill waits in `procedures/egress.json` are true for the first 128 ticks after the EVA starts, about 2.5 minutes, whatever the switches say, and never after: 2950.08 psi at tick 128, 2949.69 at tick 129 (calculated from `src/lib/simulation/config/eva.json:21-48`: storage starts at 100 and loses 0.013 per tick; measured: 2996.49 psi at tick 9). That is a false pass, not a verification. Rehearsing egress needs our own mock.
- **Tank pressure is storage × 30**, so it cannot exceed 3000 psi, and "> 3000 psi" can never pass. The 2025-26 procedure used "> 2950 psi". In this build the tanks only drain: 2999.6 psi at the first tick, then 0.39 psi less per tick.
- **Values are placeholders until the EVA is started.** Before start and after reset, tank pressures, suit and helmet pressures, heart rate, `oxy_consumption`, `co2_production` and `coolant_gas_pressure` read 0. `coolant_liquid_pressure` read 500 before the first start and 0 after a reset. Both batteries and both tank storages (100 %), both fans (30000 rpm) and `temperature` (21.1) hold their start values. Do not raise alerts until `status.started` is true, and do not let a wait step pass on these zeros: the procedure file adds an `eva.started` condition to every wait step.
- **Several values sit outside NASA's ranges in this build.** Permanently: `coolant_storage` 0, `suit_pressure_oxy` 0, `suit_pressure_total` 0 to 0.1. Both scrubbers fill together and pass their 60 % maximum at tick 462, about nine minutes after start. Both batteries drain together and fall below their 20 % minimum at tick 1600, about half an hour after start. Both fans read 30000 rpm at once, where NASA's document says only one runs at a time. Heart rate swings between about 145 and 161, so its peaks are above NASA's maximum of 160.
- **`eva_elapsed_time` counts simulation ticks**, one per 1.22 s on an idle server and one per 1.11 s with the web page open. It stops at 10000 (read, `src/lib/simulation/config/eva.json:174-181`). Keep our own clock.
- **Error flags** (`error.fan_error` and the others) change only when someone sets them, on the web page or by `POST /`. No legacy command writes them. They do not alter telemetry (measured with `fan_error` and `oxy_error`).

For a mock, the rates the simulation is written to use once NASA repairs it (read, `src/lib/simulation/sim_algorithms.h:7-8`, `src/lib/simulation/config/eva.json:67-74`, `src/data.c:536-647`; this code never runs): vent 4.3 % of a tank per tick, fill 2.5 % per tick, suit oxygen pressure +0.26 psi per tick up to 4.0. That is about 24 ticks to vent, 40 to fill each tank and 16 to pressurize.

## 5. Other interfaces

### Legacy request/reply (UDP 14142 + team number)

Team numbers are 0 to 9, so the ports are 14142 to 14151 (`src/server.c:47-54`).

Request: 8 bytes, `[uint32 timestamp][uint32 command]`, big-endian. Reply: the section as JSON text with no header or checksum.

| Command | Section |
|---|---|
| 1 | `telemetry` |
| 2 | `status` |
| 3 | `dcu` |
| 4 | `error` |
| 5 | `imu` |
| 6 | `uia` |
| 7 | `ssu` |
| 8 | `spec` |

TSS answers one request per team port per loop pass (read, `src/server.c:199-201`). With requests sent back to back the replies came 1.11 to 1.13 s apart (measured over 20 requests). That is shorter than the 1.22 s idle pass of section 2, because the wait on that port ends at once when the next request is already there (read, `src/network.c:389-409`). Reading telemetry, errors and position this way took 3.3 s per round (measured). An unknown read command returns an empty datagram (measured with 0, 9, 10 and 999).

The same ports accept writes, with no authentication. A 12-byte request `[uint32 timestamp][uint32 command][float32 value]` with a command from the table in `src/data.h:116-142` writes a value; the reply is a bare 4-byte status, 1 or 0, in the server's byte order. A switch is set by any value other than 0 and cleared by 0.

| Commands | Effect on a team port (each measured) |
|---|---|
| 2001, 2002, 2003, 2004 | Set `uia.eva_power`, `uia.eva_oxy`, `uia.eva_water_supply`, `uia.eva_water_waste`. The order is not the stream byte order. |
| 2009, 2010 | Set `uia.oxy_vent`, `uia.depress` |
| 2011 to 2016 | Set `dcu.batt`, `dcu.oxy`, `dcu.comm`, `dcu.fan`, `dcu.pump`, `dcu.co2` |
| 2017, 2018, 2019 | Set `imu.posx`, `imu.posy`, `imu.heading` |
| 2005 to 2008, and any other number from 1000 to 2999 | Not in the table. Answered with status 0. |
| 2020 | Never send it (see below) |

- In `7dfc42b`, commands 2001 to 2008, 2011 and 2013 named keys that did not exist. They were answered with status 1 and changed nothing (measured with 2001, 2005, 2011 and 2013 on a build of `7dfc42b`).
- There is no write command for the error flags or `status.started`. Those change only through HTTP.
- Use writes in test scripts only, never in the app. A team can corrupt its own run with them, and any host can write to any team's port (measured on a second team's port).
- Never send command 3003 or 3004 to a team port. They are not in the `src/data.h` table. With more than 12 bytes, and a JSON object from byte 12 on, they replace the team's whole `spm` or `ssu` section with that JSON and switch TSS's own simulation of that device off for the team. No reply is sent. The simulation comes back only when the group that holds the team is given another team, or TSS restarts (read, `src/server.c:276-283`, `src/data.c:1006-1013, 1039-1067, 1081-1088, 1127-1150, 1164-1216`, `src/groups.c:129-133`; not run). These are the snapshots a physical SPM or SSU sends (`src/groups.c:10`).
- On port 14141 every one of these commands is answered with status 0 and changes nothing (measured with 2001, 2005, 2011, 2012 and 2017). That is why `scripts/simulate_position.py` has no effect (measured): it sends to port 14141. Do not repoint it at a team port unchanged, because it also sends 2020.
- Never send a legacy request (8 bytes or longer) to port 14141. Commands 1 to 6 and 15 register your address in the staff device list, and no reply is sent (measured). Commands 3003 and 3004 register too (read, `src/groups.c:11-20, 98-105`). The list holds 64 entries, and when it is full TSS ignores new devices, team devices included (read, `src/groups.c:57-60`).

### HTTP (TCP 14141)

- `GET /data/instances/<team>/EVA.json` returns the whole state in one request. This is what NASA's own web UI polls, once a second.
- `GET /data/groups.json` lists each group (`name`, `assigned_team`, and the subscriptions `dcu`, `uia`, `poi`) and each registered device (`address`, `type`, `group`, `online`, `last_seen`). (`src/groups.c:226-272`)
- `POST /` with body `team=<n>&eva.uia.eva_power=true` sets a value, and `eva.status.started=true` or `false` starts or resets the simulation. None of it is authenticated. Use it in test scripts only, never in the app.
- `POST /groups` takes four form bodies and answers `201` or `400` (`src/server.c:153-162`, `src/groups.c:200-221`): `device=0&group=0` puts a device in a group, `group=0&team=3` gives the group a team, `device=2&forget=1` removes a device, and `group=0&dcu=1&uia=0&poi=4` sets the group's subscriptions. The last is the only request that switches one DCU or UIA subscription off by itself. Giving the group a different team (`group=0&team=5`) and a restart clear all three (section 2). Each was measured. NASA's notes say `team=-1` clears a group's team (`src/README.md:152`); measured, it answered `400` while the other group had no team and `201` once the other group had one, so only one of the two groups can be cleared this way (`src/groups.c:122-127`). Test scripts only.
- The reply to a successful `POST /` is `304`, and it is also `304` when the section or field name is misspelled and nothing changed (measured). `400` comes back when the team number is missing or not 0 to 9, or when `eva` itself is misspelled (measured). Read the state back to confirm.
- **Requests that can crash TSS.** Never send legacy command 2020 or any `spec.*` route (`eva.spec.*` is safe), and always send a `Content-Length: ` header, spelled exactly so, on a POST. Each of these reaches code that reads memory it should not (`src/data.c:2049`, `src/data.c:2067-2069`, `src/server.c:143-148`). Measured: `POST /` with `spec.a.b=1` killed the server. Command 2020 and a POST with the header missing or in lower case were answered (status 0, `400`) and the plain build survived, but the same sources built with the address sanitizer stopped at both. Whether the plain build survives depends on what memory holds.
- The `Content-Length` value must equal the body length. With a larger or a smaller value TSS never replies and changes nothing (measured with a value 5 too large and 4 too small).

### Running TSS for development

- TSS builds on macOS and Linux with `./build.bat` (the Linux build was run at `0fa19a4`; the macOS build was not repeated at this commit). It binds to one network address, the last non-loopback IPv4 interface it finds, and prints it at start (`src/network.c:99-124`). It does not answer on `localhost` unless the machine has no other IPv4 interface, in which case it binds 127.0.0.1 only.
- In the web UI, assign your device to a group and the group to a team before expecting data. Until then every Subscribe gets Ack 1.
- TSS exits when its standard input receives a line or closes, so start it from a terminal you leave open.
- On the web page the START button is enabled while the EVA is not started and RESET while it is running (measured in headless Chrome 153). In `7dfc42b` the two were swapped, so START could not be clicked. Starting by `POST /` with `eva.status.started=true` works on both.

## 6. Payload devices

NASA's README asks teams to subscribe to a payload device on arrival at its station and to unsubscribe on leaving (`README.md:179`). TSS does not enforce it. Only one can be subscribed at a time.

### SSU, Seismometer Sensing Unit (device 4): 34 bytes

Two sensors, short period (SP) and broadband (BB). For each: drill to a target depth, retract, deploy. Then release the launch lock, which arms a keep-out zone.

| Byte | Field | Values |
|---|---|---|
| 0 | power | 0, 1 |
| 1 | status | 0 off, 1 booting, 2 ready. Reads 255 once the unit is complete (measured; a bug: "complete" is missing from the table at `src/data.c:1403`). Treat 3 as complete too, in case NASA fixes it. NASA's SSU README names `complete` but still gives this byte only the values 0 to 2. |
| 2 | mode | 0 SP, 1 BB |
| 3 / 18 | SP / BB sensor | 0 stowed (NASA's README calls it NOT READY), 1 primed, 2 deployed |
| 4 / 19 | SP / BB drill state | 0 idle, 1 drilling, 2 overheated, 3 retracting, 4 retracted, 5 deployed |
| 5 / 20 | SP / BB thermal | 0 nominal, 1 warning, 2 critical |
| 6-9 / 21-24 | depth | float, cm |
| 10-13 / 25-28 | drill temperature | float, °C |
| 14-17 / 29-32 | rpm | float; 0 to 600 per NASA's README, not clamped by TSS |
| 33 | keep-out | 0 inactive, 1 arming, 2 active, 3 breached |

- Target depths: 50 cm (SP), 80 cm (BB). They are constants in the simulation (`src/lib/ssu_simulation/ssu_sim.c:28-29`). `EVA.json` carried them as `ssu.sp_target_depth` and `ssu.bb_target_depth` at `7dfc42b`; they were removed in commit `c5f9c46` (2026-11-24) and are absent at `0fa19a4`, so do not read them. Retract is accepted only when the drill is idle at or past the target.
- The drill overheats at 35 °C and stays locked until it cools to 25 °C (measured). Key the lockout on drill state 2, not on the thermal byte, which drops back earlier.
- BB heats twice as fast once it is 50 cm deep or deeper. Only the drill for the selected mode runs or cools.
- Releasing the launch lock gives 5 simulation ticks to clear the keep-out zone (3 m, per the SSU README, which says 5 seconds). Measured: byte 33 read 1 in five packets, about 6 s, then 2. Follow byte 33 (arming, then active or breached) and do not run a separate timer. Breached is not latched: the byte returns to active when the zone is clear again (measured).
- Switching power off wipes all progress (measured).
- The RPM sliders on the web page carry no data path at `0fa19a4` and send nothing (`frontend/index.html:320-329`, `frontend/index.js:506`; measured in headless Chrome 153: moving the SP slider made no request and `sp_rpm` stayed 0). To run the drill without hardware, set `eva.ssu.sp_rpm` or `eva.ssu.bb_rpm` by `POST /` from a test script (measured with both).
- The buttons are `POST /` routes too: `eva.ssu.retract_pressed`, `eva.ssu.deploy_pressed`, `eva.ssu.launch_lock_pressed`, and `eva.ssu.keepout_clear`, which flips the zone between clear and occupied on every post, whatever value is sent (`src/data.c:1286-1295`; each measured: with keep-out active, one `keepout_clear` post took byte 33 from 2 to 3 and a second took it back). Test scripts only.

### SPM, Solar Power Module (device 3): 32 bytes

Build `7dfc42b` sent 31 bytes: the last float was cut short. NASA fixed it in commit `37be61a` (2026-11-23), and `0fa19a4` has the fix (`src/data.c:1476`; measured on `7dfc42b` and `0fa19a4`). Accept both lengths while older builds are in use. A 32-byte SPM packet does not show that the DCU battery byte is live: builds from `37be61a` to `ed76f13` send 32 bytes and still always send 0 for BATT (read; section 3).

Level a platform, raise and lock a truss, then turn the array to the sun using a rough hint and a noisy voltage reading.

| Byte | Field | Values |
|---|---|---|
| 0 | power | 0, 1 |
| 1 | status | 0 off, 1 booting, 2 leveling, 3 deploying, 4 orienting, 5 complete |
| 2 | mode | 0 LEVEL, 1 ORIENT |
| 3, 4 | level, level locked | 0, 1 |
| 5 | truss | 0 stowed, 1 unlocked, 2 raising, 3 deployed, 4 locked |
| 6, 7 | azimuth aligned, orientation locked | 0, 1 |
| 8-11, 12-15 | tilt x, tilt y | float, degrees |
| 16-19 | truss height | float, 0.0 to 1.0 |
| 20-23 | azimuth | float, degrees |
| 24-27 | voltage | float, volts; peaks facing the sun |
| 28-31 | sun azimuth hint | float, degrees; a multiple of 10 from 60 to 300, 0 while off (measured: 70, 80, 90, 170, 290, 300). Build `7dfc42b` sent only bytes 28-30; appending a zero byte recovers the value there. |

- A lock press is ignored while the platform or array is still moving (measured for the level lock), and speed is not in the packet. Judge "still" from consecutive samples.
- Without hardware, the buttons are `POST /` routes: `eva.spm.unlock_pressed`, `raise_pressed`, `lock_pressed` and `verify_pressed`, and `nudge_left`, `nudge_right`, `push_left` and `push_right` in place of the joystick (`src/data.c:1303-1328`; each measured except `verify_pressed`, which was only read). Test scripts only.
- Verify succeeds only while the orientation is locked and within 1° of the sun, and fails silently otherwise (`src/lib/spm_simulation/spm_sim.c:282-286`).
- Any unknown enum text is sent as 255 (`src/data.c:1394-1401`). Parse 255 as "unknown" for every enum byte.

### CTS (device 5) and XRF scanner (device 6)

Neither sends anything yet (`src/data.c:1508`; NASA's `src/README.md:184` says the same). Both share the one payload slot, so subscribing to either stops the SSU or SPM stream (measured).

The rock composition lives in the `spec` section of `EVA.json` (name, type, id, and nine oxide percentages plus `other`), readable only through the legacy interface or HTTP. No working route loads a rock from `RockData.json` by id in this build: `spec.<x>.id` returns 304 and changes nothing (measured), and the other `spec.*` routes can crash TSS. For tests, set the fields one at a time with `POST /`: `eva.spec.name=...`, `eva.spec.id=...`, `eva.spec.data.SiO2=...` (measured).

`RockData.json` holds 15 rocks, ids 0 to 14. Names repeat, so key on id. Some values are negative, and one rock sums to 100.74.

## 7. NASA documents inside the TSS repository

- Every document in `documents/` is the 2025-26 edition, including the mission description stored there. The ranges and acronym documents print no year but describe the 2025-26 scenario (PR, LTV). No 2026-27 procedure or POI document is in the TSS repository at `0fa19a4` (2026-12-03). Other NASA channels were not checked.
- The FY27 sample egress (26 steps) is word for word the Appendix A of the 2025-26 mission description, so it was not rewritten for 2027. (The 2025-26 side was checked at `0fa19a4`: Appendix A of `documents/mission_description/mission-description.pdf` has 26 steps. The FY27 side is stated in the FY27 mission description, which is not in the TSS repository; not looked at again on 2026-12-04.)
- The 2025-26 Test Week procedure (32 egress steps) differed from that sample: a 4-step coolant fill, "> 2950 psi" instead of "> 3000 psi", an extra "DCU: BATT - PRI" step, "CO2 - PRI" instead of "Verify CO2 – A", no COMMS step, and two closing steps (announce completion, begin navigation). Expect the real 2026-27 procedure to differ from the sample in similar ways.
- The 2025-26 procedure also has a 12-step ingress (printed as steps 5 to 16). FY27 prints no ingress procedure, but says the EV "will conduct final procedures with the UIA" at the lander (FY27 side: stated in the FY27 mission description, which is not in the TSS repository; not looked at again on 2026-12-04). We expect one to follow.
- The 2025-26 procedure has CAPCOM reset all UIA switches to the down position and all DCU switches to the back position before the run. `procedures/egress.json` takes its `initial` values from that.
- **The physical DCU photographed in `documents/peripherals/dcu_top_new.jpg` does not match TSS.** It has two BATT switches (UMB/LOCAL and PRI/SEC), labels CO2 as PRI/SEC, and has no COMM switch. The other two DCU photos do not show all six labels: `dcu_front_new.jpg` has no readable label, and in `dcu.jpeg` only FAN, PUMP, BATT and OXY can be read (looked at on 2026-12-04). TSS, its web page and the FY27 text have one BATT switch and a COMM A/B switch, and the DCU photo on page 8 of the FY27 mission description shows the same (seen by the team in that document, which is not in the TSS repository; not looked at again on 2026-12-04). At `0fa19a4` the legacy command table follows suit: one battery command and a COMM command (`src/data.h:126-131`). On CO2 the sources split differently: the FY27 text says A/B, while the TSS web page, the TSS README's tables and the photographed DCU all say PRI/SEC. Draw the DCU mirror from a layout file, not from a fixed picture.
- All UIA toggles are up for OPEN or ON. The UIA has ten toggles. TSS models six: the four on the EV-1 side and the two shared ones in the centre (O2 VENT, DEPRESS PUMP).
- Coordinates are a local grid in metres (`imu.posx`, `imu.posy`): on the Rock Yard map X increases to the right and Y increases upward. No origin and no heading convention is stated. The only sign of north is a small north arrow in the lower right of the annotated map (`documents/maps/annotated/rock-yard.tiff`); it points up, toward increasing Y.
