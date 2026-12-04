# TSS 2027 reference for client developers

What the NASA Telemetry Stream Server does, read from its C source and checked by running it. Use this instead of the TSS README where the two disagree: two of the README's example packets are invalid, and it contradicts itself on switch polarity.

- Source: `SUITS-Techteam/TSS2027` at commit `7dfc42b` (2026-11-19). NASA marks it "not the final version", so recheck this page when the repository changes.
- "Measured" means observed on a locally built server. Everything else is from reading the code.
- File references are paths in the TSS repository.

## 1. Three interfaces

| Interface | Where | Carries | In the README |
|---|---|---|---|
| Stream protocol | UDP 14141 | UIA switches, DCU switches, one payload device (SPM or SSU) | Yes |
| Legacy request/reply | UDP 14142 + team number | Eight of the nine sections of the team's `EVA.json` as JSON text (all but `spm`), including suit telemetry | No |
| HTTP | TCP 14141 | The whole `EVA.json`; also the web UI's switch and admin controls | Requires UDP "instead of a HTTPS connection" |

Suit telemetry, error flags, position and EVA status are not in the stream protocol. They are reachable only through the legacy interface or HTTP, and NASA has not said which is allowed (see [nasa-questions.md](nasa-questions.md)). Our code reads them through one `ISuitTelemetrySource` so the transport can change later.

## 2. Stream protocol (UDP 14141)

### Packet layout

All multi-byte fields are big-endian. (`src/network.c:588-621`)

| Offset | Size | Field | Notes |
|---|---|---|---|
| 0 | 4 | Timestamp, uint32 | UNIX seconds. TSS does not check it on receive. |
| 4 | 2 | Packet length, uint16 | Whole datagram: 10 + data + 1. |
| 6 | 2 | Device ID, uint16 | 15 for every packet a team sends. |
| 8 | 2 | Message code, uint16 | See below. |
| 10 | n | Data | |
| 10 + n | 1 | Checksum | XOR of every byte before it, starting from 0. |

TSS drops, with no reply, any packet that is shorter than 11 bytes, whose length field differs from the bytes received, whose checksum is wrong, or whose device ID is not 15. Apply the same checks to packets you receive.

### Messages

| Code | Name | Direction | Data |
|---|---|---|---|
| 1 | Subscribe | team → TSS | 2 bytes: device ID, uint16 |
| 2 | Unsubscribe | team → TSS | none; clears the payload-device subscription only |
| 3 | Telemetry | TSS → team | the device's state; header device ID says which device |
| 4 | Ack | TSS → team | 1 byte: 0 ok, 1 device not assigned to a team yet, 2 bad Subscribe (unknown device, or data not 2 bytes) |

| Device ID | Device | Stream data |
|---|---|---|
| 1 | DCU | 6 bytes |
| 2 | UIA | 6 bytes |
| 3 | SPM, Solar Power Module | 31 bytes (a bug: the last float is cut short). Accept 32 as well, in case NASA fixes it. |
| 4 | SSU, Seismometer Sensing Unit | 34 bytes |
| 5 | CTS, Comm Tower Station | none yet: Subscribe is acked, nothing is sent |
| 6 | XRF scanner | none yet: Subscribe is acked, nothing is sent |
| 15 | Team device | |

### Behaviour

- **Full state on a timer.** TSS sends the complete state of each subscribed device at most once per second, whether or not anything changed. Its main loop takes about 1.2 s per pass when idle, so packets arrive every 1.1 to 1.2 s (measured). While a browser has the TSS web page open the loop runs faster: the average drops to about 1.07 s and single gaps can be as short as 0.2 s (measured). Do not assume a fixed period. A flipped switch shows up as much as 1.2 s later.
- **Subscriptions.** DCU and UIA can be subscribed at any time and cannot be unsubscribed over UDP. The payload devices (3 to 6) share one slot; subscribing to one replaces the other.
- **Subscriptions belong to the group, not the device.** Every team device in the same group receives every subscribed stream, and a Subscribe or Unsubscribe from one device changes what all of them receive. (`src/groups.c:399-431`)
- **One socket.** TSS sends Acks and telemetry to the address and port your last valid packet came from. Send and receive on the same socket.
- **Acks are not matched to requests.** They carry no sequence number and arrive mixed in with telemetry, up to 1.1 s after the request (measured). Dispatch on device ID and message code.
- **Not everything on the socket is a header packet.** TSS can answer an odd datagram with a bare 4-byte status word. The receive loop must skip anything that fails validation, not stop.
- **No keepalive and no expiry.** But subscriptions are cleared silently by a TSS restart, by staff moving the group to another team, and by staff toggling them on the web page. Re-send Subscribe for DCU and UIA every few seconds, and for the payload device while at its station; it is harmless to repeat, and it is the only health check there is.
- **A restart wipes team state and subscriptions.** TSS copies its template over every team's state at start: switches, position and payload progress all return to defaults. Group and team assignments survive (they are reloaded from `data/groups.json`), so the next Subscribe is acked 0.
- **Identity is the IP address.** A device is recognised by source IPv4 address and keeps one reply address. A new address appears as a new unassigned device and gets Ack 1 until staff assign it. Two programs on one address (the Unity editor and the backend on the same laptop, or two devices behind one NAT address) are a single device to TSS: telemetry goes only to whichever sent a valid packet last (measured). The laptop and the headset need different addresses. (`src/groups.c:50-55, 364-368`)
- **One device per team is not enforced.** The README states it as a rule; the code lets any number of devices join a group. (`src/groups.c:50-71`)
- **Teams only read.** TSS ignores every message code from a team except 1 and 2.

### Verified test packets

Timestamp `0x691B90A7` throughout. Use these in codec tests. Do not use the README's example Subscribe and Ack packets: their length fields are wrong, and TSS rejects the Subscribe. The README's SSU telemetry example is valid and can serve as a 34-byte SSU vector (the README calls it 33 bytes).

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

## 3. UIA and DCU data

Each byte is the raw value TSS holds: 0 or 1, never inverted. (`src/data.c:1383-1392, 1436-1458`)

### UIA, device 2

| Byte | Switch | TSS key | 0 | 1 | Our name |
|---|---|---|---|---|---|
| 0 | EMU PWR | `uia.eva_power` | OFF | ON | `uia.emu_power` |
| 1 | WATER SUPPLY | `uia.eva_water_supply` | CLOSED | OPEN | `uia.water_supply` |
| 2 | WATER WASTE | `uia.eva_water_waste` | CLOSED | OPEN | `uia.water_waste` |
| 3 | OXYGEN EMU-1 | `uia.eva_oxy` | CLOSED | OPEN | `uia.o2_supply` |
| 4 | O2 VENT | `uia.oxy_vent` | CLOSED | OPEN | `uia.o2_vent` |
| 5 | DEPRESS PUMP | `uia.depress` | OFF | ON | `uia.depress_pump` |

### DCU, device 1

| Byte | Switch | TSS key | 0 | 1 | Our name | State |
|---|---|---|---|---|---|---|
| 0 | BATT | reads `dcu.batt.lu`, which does not exist | | | `dcu.batt` | Broken: always 0. Report `UNKNOWN`. |
| 1 | OXY | `dcu.oxy` | PRI | SEC | `dcu.oxy` | Polarity unconfirmed |
| 2 | COMM | `dcu.comm` | A | B | `dcu.comm` | OK |
| 3 | FAN | `dcu.fan` | PRI | SEC | `dcu.fan` | Polarity unconfirmed |
| 4 | PUMP | `dcu.pump` | CLOSED | OPEN | `dcu.pump` | OK |
| 5 | CO2 | `dcu.co2` | A (TSS label: PRI) | B (TSS label: SEC) | `dcu.co2` | Polarity unconfirmed; A = PRI is our assumption |

Four things to handle in the adapter:

- **Battery.** Byte 0 is always 0 whatever the switch says (measured). Never read 0 as `LOCAL`: that would pass "BATT – LOCAL" falsely.
- **Polarity of OXY, FAN and CO2.** NASA's sources disagree. The README's peripheral table and the TSS web UI say 0 is PRI. The README's packet table and the simulation functions that connect switches to telemetry, which never run in this build (section 4), say 1 is PRI. The table above follows the web UI, which is what a developer sees when flipping switches in testing. Keep the mapping in one table in the adapter so it can be flipped in one place.
- **CO2 naming.** NASA's sources use two sets of names, and that A means PRI is our assumption. It is one of the questions for NASA.
  - PRI/SEC: the switch labels on the TSS web page, in both README tables and on the photographed DCU.
  - A/B: the README's DCU paragraph ("scrubber A", "scrubber B"), the telemetry keys `scrubber_a_co2_storage` and `scrubber_b_co2_storage`, and NASA's mission description and sample procedure ("Verify CO2 – A"). Our normalized name follows the procedure wording.
  - One thing supports the assumption: the web page labels `scrubber_a_co2_storage` "Scrubber Primary".
- **Values may arrive as numbers.** A switch written over HTTP as `1` is stored as the number 1, not `true`. A JSON reader must accept either for a flag.

## 4. Suit telemetry and the simulation

`EVA.json` section `telemetry` has 23 fields; our `suit.*` names are the same keys, without `eva_elapsed_time`. `eva.started` is TSS `status.started`, and `eva.elapsed_s` is our own clock.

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

What the current build does (measured, unless a bullet says calculated):

- **The simulation ignores every UIA and DCU switch.** The functions that connect switches to telemetry return immediately because of an inverted check (`src/data.c:354, 372, 424, 510, 716, 735, 810, 864, 919`). Venting, tank fill, suit pressurization, fan and scrubber switching, and error effects never run.
- **The egress wait steps cannot complete.** "Tanks < 10 psi" and "suit pressure = 4" never become true. Rehearsing egress needs our own mock.
- **Tank pressure is storage × 30**, so it cannot exceed 3000 psi, and "> 3000 psi" can never pass. The 2025-26 procedure used "> 2950 psi". In this build the tanks only drain: about 2999.6 psi at start, then falling.
- **Values are placeholders until the EVA is started.** Before start and after reset, tank pressures, heart rate and suit pressures read 0. Do not raise alerts until `status.started` is true, and do not let a wait step pass on these zeros: the procedure file adds an `eva.started` condition to every wait step.
- **Several values sit outside NASA's ranges in this build.** Permanently: `coolant_storage` 0, `suit_pressure_oxy` 0, `suit_pressure_total` 0 to 0.1. During a long run the scrubbers and the batteries leave their ranges too: both scrubbers fill together past their 60 % maximum, and both batteries drain together below their 20 % minimum (calculated from the configured rates, not run that long). Both fans read 30000 rpm at once, where NASA's document says only one runs at a time. Heart rate swings between about 145 and 161.
- **`eva_elapsed_time` counts simulation ticks**, about one per 1.2 s. Keep our own clock.
- **Error flags** (`error.fan_error` and the others) change only when someone ticks them in the web UI. They do not alter telemetry.

For a mock, the rates the simulation is written to use once NASA repairs it: vent 4.3 % of a tank per tick, fill 2.5 % per tick, suit oxygen pressure +0.26 psi per tick up to 4.0. That is about 24 ticks to vent, 40 to fill each tank and 16 to pressurize.

## 5. Other interfaces

### Legacy request/reply (UDP 14142 + team number)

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

TSS answers one request per loop pass, so about one reply every 1.1 s (measured). Reading telemetry, errors and position this way takes over 3 s per round. An unknown read command returns an empty datagram.

The same ports accept writes, with no authentication. A 12-byte request `[uint32 timestamp][uint32 command][float32 value]` with a command from 2001 to 2020 writes a value (table in `src/data.h:116-146`); the reply is a bare 4-byte status, 1 or 0, in the server's byte order.

| Commands | Effect on a team port |
|---|---|
| 2009, 2010 | Set `uia.oxy_vent`, `uia.depress` |
| 2012, 2014, 2015, 2016 | Set `dcu.oxy`, `dcu.fan`, `dcu.pump`, `dcu.co2` (2012 measured) |
| 2017, 2018, 2019 | Set `imu.posx`, `imu.posy`, `imu.heading` (2017 measured) |
| 2001 to 2008, 2011, 2013 | Name keys that no longer exist (`uia.eva1_*`, `uia.eva2_*`, `dcu.batt.lu`, `dcu.batt.ps`) and change nothing |
| 2020 | Never send it (see below) |

- There is no write command for `dcu.batt`, `dcu.comm`, the four EV-1 UIA switches, the error flags or `status.started`. Those change only through HTTP.
- Use writes in test scripts only, never in the app. A team can corrupt its own run with them.
- On port 14141 every one of these commands is answered with status 0 and changes nothing. That is why `scripts/simulate_position.py` has no effect: it sends to port 14141. Do not repoint it at a team port unchanged, because it also sends 2020.
- Never send an 8-byte legacy request to port 14141. Commands 1 to 6 register your address as a NASA peripheral in the staff device list.

### HTTP (TCP 14141)

- `GET /data/instances/<team>/EVA.json` returns the whole state in one request. This is what NASA's own web UI polls.
- `GET /data/groups.json` shows each registered device with its group, team and subscriptions.
- `POST /` with body `team=<n>&eva.uia.eva_power=true` sets a value, and `eva.status.started=true` or `false` starts or resets the simulation. `POST /groups` assigns devices. None of it is authenticated. Use these in test scripts only, never in the app.
- The reply to a successful `POST /` is `304`, and it is also `304` when the field name is misspelled and nothing changed. Read the state back to confirm.
- **Requests that can crash TSS.** Never send legacy command 2020 or any `spec.*` route (`eva.spec.*` is safe), and always send an exact `Content-Length: ` header on a POST. Each of these reaches code that reads memory it should not.

### Running TSS for development

- TSS builds on macOS and Linux with `./build.bat`. It binds to one network address, the last non-loopback IPv4 interface it finds, and prints it at start. It does not answer on `localhost` unless the machine has no other IPv4 interface, in which case it binds 127.0.0.1 only.
- In the web UI, assign your device to a group and the group to a team before expecting data. Until then every Subscribe gets Ack 1.
- TSS exits when its standard input receives a line or closes, so start it from a terminal you leave open.

## 6. Payload devices

A device at a station is subscribed on arrival and unsubscribed on leaving. Only one can be subscribed at a time.

### SSU, Seismometer Sensing Unit (device 4): 34 bytes

Two sensors, short period (SP) and broadband (BB). For each: drill to a target depth, retract, deploy. Then release the launch lock, which arms a keep-out zone.

| Byte | Field | Values |
|---|---|---|
| 0 | power | 0, 1 |
| 1 | status | 0 off, 1 booting, 2 ready. Reads 255 once the unit is complete (a bug: "complete" is missing from TSS's table). Treat 3 as complete too, in case NASA fixes it. |
| 2 | mode | 0 SP, 1 BB |
| 3 / 18 | SP / BB sensor | 0 stowed, 1 primed, 2 deployed |
| 4 / 19 | SP / BB drill state | 0 idle, 1 drilling, 2 overheated, 3 retracting, 4 retracted, 5 deployed |
| 5 / 20 | SP / BB thermal | 0 nominal, 1 warning, 2 critical |
| 6-9 / 21-24 | depth | float, cm |
| 10-13 / 25-28 | drill temperature | float, °C |
| 14-17 / 29-32 | rpm | float, 0 to 600 |
| 33 | keep-out | 0 inactive, 1 arming, 2 active, 3 breached |

- Target depths: 50 cm (SP), 80 cm (BB). Retract is accepted only when the drill is idle at or past the target.
- The drill overheats at 35 °C and stays locked until it cools to 25 °C. Key the lockout on drill state 2, not on the thermal byte, which drops back earlier.
- BB heats twice as fast once it is 50 cm deep or deeper. Only the drill for the selected mode runs or cools.
- Releasing the launch lock gives 5 simulation ticks, about 6 s on the built-in simulation, to clear the keep-out zone (3 m, per the SSU README). Follow byte 33 (arming, then active or breached) and do not run a separate timer.
- Switching power off wipes all progress.

### SPM, Solar Power Module (device 3): 31 bytes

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
| 28-30 | sun azimuth hint | first 3 bytes of a float; the 4th is never sent. Appending a zero byte recovers the value, because the hint is a multiple of 10. |

- A lock press is ignored while the platform or array is still moving, and speed is not in the packet. Judge "still" from consecutive samples.
- Verify succeeds only within 1° of the sun, and fails silently otherwise.
- Any unknown enum text is sent as 255. Parse 255 as "unknown" for every enum byte.

### CTS (device 5) and XRF scanner (device 6)

Neither sends anything yet. Both share the one payload slot, so subscribing to either stops the SSU or SPM stream.

The rock composition lives in the `spec` section of `EVA.json` (name, type, id, and nine oxide percentages plus `other`), readable only through the legacy interface or HTTP. No working route loads a rock from `RockData.json` by id in this build: `spec.<x>.id` returns 304 and changes nothing, and the other `spec.*` routes can crash TSS. For tests, set the fields one at a time with `POST /`: `eva.spec.name=...`, `eva.spec.id=...`, `eva.spec.data.SiO2=...` (measured).

`RockData.json` holds 15 rocks, ids 0 to 14. Names repeat, so key on id. Some values are negative, and one rock sums to 100.74.

## 7. NASA documents inside the TSS repository

- Every procedure, coordinate, acronym and range document in `documents/` is the 2025-26 edition. No 2026-27 procedure or POI document is published yet.
- The FY27 sample egress (26 steps) is word for word the Appendix A of the 2025-26 mission description, so it was not rewritten for 2027.
- The 2025-26 Test Week procedure (32 egress steps) differed from that sample: a 4-step coolant fill, "> 2950 psi" instead of "> 3000 psi", an extra "DCU: BATT - PRI" step, "CO2 - PRI" instead of "Verify CO2 – A", no COMMS step, and two closing steps (announce completion, begin navigation). Expect the real 2026-27 procedure to differ from the sample in similar ways.
- The 2025-26 procedure also has a 12-step ingress. FY27 prints no ingress procedure, but says the EV "will conduct final procedures with the UIA" at the lander, so one is coming.
- The 2025-26 procedure has CAPCOM reset all UIA switches to the down position and all DCU switches to the back position before the run. `procedures/egress.json` takes its `initial` values from that.
- **The physical DCU in NASA's photos does not match TSS.** It has two BATT switches (UMB/LOCAL and PRI/SEC), labels CO2 as PRI/SEC, and has no COMM switch. TSS, its web page and the FY27 text have one BATT switch and a COMM A/B switch. On CO2 the sources split differently: the FY27 text says A/B, while the TSS web page, the TSS README's tables and the photographed DCU all say PRI/SEC. Draw the DCU mirror from a layout file, not from a fixed picture.
- All UIA toggles are up for OPEN or ON. The UIA has ten toggles; TSS models the six for EV-1.
- Coordinates are a local grid in metres (`imu.posx`, `imu.posy`): on the Rock Yard map X increases to the right and Y increases upward. No origin, north reference or heading convention is stated.
- The web page's START button is disabled while the EVA is not started, which looks like a bug. Starting by `POST /` with `eva.status.started=true` works.
