# Questions for the NASA SUITS tech team

For the mission leads to send to `nasa-suits@mail.nasa.gov`, or raise at NASA orientation. Prepared by Procedures, 2026-11-22.

Everything under "What we found" comes from reading and running the TSS at `SUITS-Techteam/TSS2027`, commit `7dfc42b` (2026-11-19). Details and file references are in [tss-reference.md](tss-reference.md). The questions are ordered by how much they block us.

## A. Blocking our design

### 1. How do teams read suit telemetry in 2027?

- **What we found.** The documented subscribe protocol on UDP 14141 sends only UIA switches, DCU switches and the SPM or SSU state. It has no device ID for suit telemetry (oxygen, suit pressure, heart rate, battery), error flags, position or EVA status. Those are reachable only through the older request/reply interface on UDP ports 14142 to 14151, which the README does not mention, or by fetching `EVA.json` over HTTP, which the README says teams must not use.
- **Question.** Which route should teams use at Test Week: a new device ID in the subscribe protocol, the older per-team UDP ports, or HTTP? If the older ports, what is our team number and is it fixed for the week?
- **Why it matters.** The mission description requires the display to show suit and biomedical data and to warn on off-nominal values, and the egress procedure has steps such as "wait until primary O2 tank > 3000 psi".

### 2. May a team connect two devices?

- **What we found.** The README says "Teams can only have one device connected to TSS". The code does not enforce it: several devices can be assigned to the same group and each receives the stream.
- **Question.** May we register both our HoloLens and our backend laptop as team devices in the same group at Test Week?
- **Why it matters.** With both connected, the headset can keep verifying procedure steps and raising suit warnings if the laptop fails. With one, it cannot.

### 3. DCU battery switch always reads 0

- **What we found.** Byte 0 of the DCU telemetry packet is read from `dcu.batt.lu`, but `EVA.json` stores `dcu.batt` as a single true/false value. The byte is 0 whatever the switch position (`src/data.c:1440`).
- **Question.** Will this be fixed, and will the value be 0 = LOCAL, 1 = UMB?
- **Why it matters.** "BATT – UMB" and "BATT – LOCAL" in the egress procedure cannot be verified, and a 0 would wrongly pass "BATT – LOCAL".

### 4. Which way round are DCU OXY, FAN and CO2?

- **What we found.** The README's peripheral table says false = PRI and true = SEC for OXYGEN, FAN and CO2, and the TSS web page labels the switches the same way. The README's telemetry table says 0 = SEC and 1 = PRI, and the TSS simulation code treats true as primary. Last year's TSS used true = PRI throughout, so the telemetry table may simply not have been updated.
- **Question.** For each of OXY, FAN and CO2, what does the physical DCU report in each position? Is "CO2 – A" in the procedure the same as the primary scrubber?
- **Why it matters.** Six of the 26 egress steps check one of these three switches.

### 5. Which DCU will be used: the one in the photos or the one in TSS?

- **What we found.** The DCU in `documents/peripherals/dcu_top_new.jpg` has two BATT switches (UMB/LOCAL and PRI/SEC), a CO2 switch labelled PRI/SEC, and no COMM switch. TSS, its web page and the mission description have one BATT switch, a COMM A/B switch and CO2 A/B. The 2025-26 procedure has a "BATT – PRI" step that matches the photo; the FY27 sample procedure has "Verify COMMS – A", which matches TSS.
- **Question.** Which set of six switches will the Test Week DCU have, and what will TSS report for each?
- **Why it matters.** Our display draws a copy of the DCU so the crew member can find switches they cannot see on their chest.

## B. Blocking our testing

### 6. The suit simulation does not respond to switches

- **What we found.** Flipping UIA or DCU switches changes no telemetry value. The functions that link switches to the simulation return early (`src/data.c`, lines 354 to 919, the check `if (!backend || backend->sim_engine) return;`). Tank venting, tank fill and suit pressurization never happen, so the "wait until" steps in the egress procedure can never complete. The simulation also still reads last year's key names (`uia.eva1_power`, `dcu.batt.lu`), which no longer exist in `EVA.json`.
- **Question.** Is this known, and when will a build with working switch-driven telemetry be available?

### 7. Egress thresholds

- **What we found.** The mission description says "wait until primary O2 tank > 3000 psi". Tank pressure in TSS is storage × 30 and cannot exceed 3000, so "> 3000" can never be true. Last year's procedure said "> 2950 psi". "SUIT pressure, O2 pressure = 4" needs a tolerance.
- **Question.** What are the intended thresholds and tolerances?

### 8. Errors in the README examples and payloads

- **What we found.**
  - The README's example Subscribe packet has length bytes `00 0c` for a 13-byte packet, and the example Ack has `00 0a` for a 12-byte packet. TSS itself rejects the Subscribe as printed.
  - The SPM payload is 31 bytes in code and 32 in its README; the last float is cut short.
  - The SSU status "complete" is sent as 255.
  - Telemetry arrives about every 1.2 s, where the README says every second.
  - `scripts/simulate_position.py` changes nothing when run against this build.
- **Question.** Which of these will change, so we know what to code against?

## C. Needed before we build those features

### 9. XRF and comm tower data

- **What we found.** Subscribing to the XRF scanner (device 6) or CTS (device 5) is accepted, but nothing is ever sent; the code says the layouts are "still to define". No table maps an RFID tag to a rock in `RockData.json`.
- **Question.** What will the XRF and CTS packets contain, and when? Will the rock name and composition be in the XRF packet?

### 10. Position and other crew

- **Question.** How does the EV's position reach TSS this year, and do teams send it? What are the units and reference frame of `imu.posx`, `imu.posy` and `imu.heading`, and do POI coordinates use the same frame? Where does the second crew member's position come from, given `EVA.json` holds one suit?

### 11. Procedures for 2026-27

- **What we found.** The procedure, mission description and coordinate documents inside the TSS repository are the 2025-26 versions.
- **Question.** When will the 2026-27 egress, ingress, camera deployment and teardown, sample marker and scientific payload procedures be published? Will the camera or the payload hardware report any state through TSS?

### 12. Telemetry ranges and warnings

- **What we found.** The ranges document gives a minimum and maximum for each value and no caution tier. In the current build some values sit outside their range all the time (coolant storage 0, suit oxygen pressure 0).
- **Question.** Is this the ranges document for 2026-27? Are caution versus warning levels left to teams? At Test Week, will faults be injected through the `error` flags, through telemetry going out of range, or both?

### 13. Network at Test Week

- **What we found.** TSS identifies a device by its IP address. A device whose address changes reappears as a new, unassigned device.
- **Question.** Will device addresses stay fixed for a session? What should we do if the headset's address changes mid-run?
