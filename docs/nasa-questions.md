# Questions for the NASA SUITS tech team

For the mission leads to send to `nasa-suits@mail.nasa.gov`, or raise at NASA orientation. Prepared by Procedures, 2026-11-22.

Everything under "What we found" comes from three sources: reading and running the TSS at `SUITS-Techteam/TSS2027`, commit `7dfc42b` (2026-11-19); the documents in its `documents/` folder, which are all 2025-26 editions; and the FY27 mission description. Details and file references are in [tss-reference.md](tss-reference.md). The questions are ordered by how much they block us.

## A. Blocking our design

### 1. How do teams read suit telemetry in 2027?

- **What we found.** The documented subscribe protocol on UDP 14141 sends only UIA switches, DCU switches and the SPM or SSU state. It has no device ID for suit telemetry (oxygen, suit pressure, heart rate, battery), error flags, position or EVA status. Those are reachable only through the older request/reply interface on UDP ports 14142 to 14151, which the README does not mention, or by fetching `EVA.json` over HTTP, where the README requires UDP "instead of a HTTPS connection".
- **Question.** Which route should teams use at Test Week: a new device ID in the subscribe protocol, the older per-team UDP ports, or HTTP? If the older ports, what is our team number and is it fixed for the week?
- **Why it matters.** The mission description requires the display to show suit and biomedical data and to warn on off-nominal values, and the sample egress procedure has steps such as "Wait until EV1 Primary O2 tank > 3000 psi".

### 2. The Unity plugin

- **What we found.** The mission description (section 3a) says "NASA will provide a Unity/Unreal plugin to assist in integrating the TSS with your device." The TSS repository does not contain a plugin or link to one.
- **Question.** When will the Unity plugin be released? Which TSS interface does it use, in particular for suit telemetry? Does it run on HoloLens 2 (UWP, ARM64, Unity 2022.3)? Are teams required to use it?
- **Why it matters.** We are writing our own TSS client now. If the plugin is required, or uses a different interface, that work changes.

### 3. May a team connect two devices?

- **What we found.** The README says "Teams can only have one device connected to TSS". The code does not enforce it: several devices can be assigned to the same group and each receives the stream.
- **Question.** May we register both our HoloLens and our backend laptop as team devices in the same group at Test Week?
- **Why it matters.** With both connected, the headset can keep verifying switch steps if the laptop fails, and can keep raising suit warnings if the route from question 1 is open to it. With one, it cannot.

### 4. Will procedures come from TSS during the run?

- **What we found.**
  - The mission description has the EV "Retrieve PLCD procedures", "Retrieve physical sample marker deployment (PSMD) procedures" and "Retrieve PLCT procedures" at each POI, and says "Procedures and documents will be provided after team selection."
  - Last year's procedure document said of the LTV repair procedures: "Actual procedures will be sourced from the TSS during Test Week."
  - This TSS build holds no procedure data and has no request that returns any.
- **Question.** In 2027, will procedures be delivered by TSS during the run, or published in advance for teams to build into their app? If by TSS: through which interface, in what format, and can they change between sessions?
- **Why it matters.** It decides whether the procedure format is ours to define, and whether the app can ship with the procedures inside it.

### 5. DCU battery switch always reads 0

- **What we found.** Byte 0 of the DCU telemetry packet is read from `dcu.batt.lu`, but `EVA.json` stores `dcu.batt` as a single true/false value. The byte is 0 whatever the switch position (`src/data.c:1440`).
- **Question.** Will this be fixed, and will the value be 0 = LOCAL, 1 = UMB?
- **Why it matters.** "BATT – UMB" and "BATT – LOCAL" in the egress procedure cannot be verified, and a 0 would wrongly pass "BATT – LOCAL".

### 6. Which way round are DCU OXY, FAN and CO2?

- **What we found.**
  - The README's peripheral table says false = PRI and true = SEC for OXYGEN, FAN and CO2, and the TSS web page labels the switches the same way.
  - The README's telemetry table says 0 = SEC and 1 = PRI, and the TSS simulation code treats true as primary.
  - The TSS web page and both README tables label the two CO2 positions PRI and SEC. The README's DCU paragraph and the telemetry keys speak of scrubber A and scrubber B, and the mission description and the sample procedure call the positions A and B. We assume A is PRI.
- **Question.** For each of OXY, FAN and CO2, what does the physical DCU report in each position? Is "CO2 – A" in the procedure the same as the primary scrubber?
- **Why it matters.** Six of the 26 egress steps check one of these three switches.

### 7. Which DCU will be used: the one in the photos or the one in TSS?

- **What we found.**
  - The DCU in `documents/peripherals/dcu_top_new.jpg` has two BATT switches (UMB/LOCAL and PRI/SEC), a CO2 switch labelled PRI/SEC, and no COMM switch.
  - TSS and its web page have one BATT switch (LOCAL/UMB) and a COMM A/B switch, as the mission description does. For CO2 the mission description says A/B, while the TSS web page, the README's tables and the photographed DCU all say PRI/SEC.
  - The 2025-26 Test Week procedure has "BATT - PRI" and "CO2 - PRI" steps, which match the photo. The FY27 sample procedure has "Verify COMMS – A" and "Verify CO2 – A", which match the mission description's switch list. That sample is unchanged from the 2025-26 mission description, and last year's Test Week procedure did not follow it.
  - The ranges document tells the crew to switch "from primary to secondary battery on the DCU". The TSS command table for the physical DCU has two battery commands (`dcu.batt.lu`, `dcu.batt.ps`) and none for COMM.
- **Question.** Which set of six switches will the Test Week DCU have, and what will TSS report for each?
- **Why it matters.** Our display draws a copy of the DCU so the crew member can find switches they cannot see on their chest.

### 8. "BOTH DCU", two crews and one UIA

- **What we found.**
  - The sample procedure gives the actor of nine egress steps as "BOTH DCU" and of one as "DCU".
  - The scenario "begins with two EV crews egressing", while each team deploys its solution "for one EVA crew member".
  - The UIA in `documents/peripherals/uia.jpeg` has an EV-1 and an EV-2 set of switches.
  - TSS gives each team one set of six UIA values and has two peripheral groups, A and B.
- **Question.** What does "BOTH DCU" mean for a team with one crew member? Will two teams use one UIA at the same time, one of them on the EV-2 side? If so, will the procedure text and the TSS values for that team refer to EV-2 and EMU-2?
- **Why it matters.** The step text ("EV-1", "EMU-1"), the switch we highlight on the UIA and the DCU copy on our display all depend on the answer.

## B. Blocking our testing

### 9. The suit simulation does not respond to switches

- **What we found.**
  - Flipping UIA or DCU switches changes no telemetry value. The functions that link switches to the simulation return early (`src/data.c`, lines 354 to 919, the check `if (!backend || backend->sim_engine)`).
  - Tank venting, tank fill and suit pressurization never happen, so the "Wait until" steps in the egress procedure can never complete.
  - The simulation also reads keys that do not exist in `EVA.json` (`uia.eva1_power`, `dcu.batt.lu`).
- **Question.** Is this known, and when will a build with working switch-driven telemetry be available?

### 10. Physical UIA and DCU switches do not reach TSS

- **What we found.**
  - The command table for the physical UIA and DCU (`src/data.h`) writes `uia.eva1_power`, `uia.eva1_oxy`, `uia.eva1_water_supply`, `uia.eva1_water_waste`, `dcu.batt.lu` and `dcu.batt.ps`. None of these keys exist in `EVA.json`, and the table has no command for COMM.
  - On port 14141 the switch commands (2001 to 2016) are answered with status 0 and change nothing; they are accepted only on the per-team ports.
  - So in this build a physical BATT or COMM switch, or any of the four EV-1 switches on the UIA (EMU PWR, OXYGEN, WATER SUPPLY, WATER WASTE), cannot change what teams read.
  - The firmware of the devices is not in the repository.
- **Question.** How will the physical UIA and DCU send their switch positions at Test Week? Will that build accept all six UIA values and all six DCU values?
- **Why it matters.** Until then we can test only by setting values on the TSS web page.

### 11. Egress thresholds

- **What we found.**
  - The sample procedure in the mission description says "Wait until EV1 Primary O2 tank > 3000 psi". Tank pressure in TSS is storage × 30 and cannot exceed 3000, so "> 3000" can never be true.
  - The 2025-26 Test Week procedure said "> 2950 psi".
  - "Wait until SUIT Pressure, O2 Pressure = 4" needs a tolerance.
- **Question.** What are the intended thresholds and tolerances?

### 12. Errors in the README examples and payloads

- **What we found.**
  - The README's example Subscribe packet has length bytes `00 0c` for a 13-byte packet, and the example Ack has `00 0a` for a 12-byte packet. TSS itself rejects the Subscribe as printed.
  - The SPM payload is 31 bytes in code and 32 in its README; the last float is cut short.
  - The SSU status "complete" is sent as 255.
  - Telemetry arrives about every 1.2 s on an idle server, where the README says every second.
  - `scripts/simulate_position.py` changes nothing when run against this build. It sends to port 14141, where its commands are refused.
- **Question.** Which of these will change, so we know what to code against?

## C. Needed before we build those features

### 13. XRF and comm tower data

- **What we found.**
  - Subscribing to the XRF scanner (device 6) or CTS (device 5) is accepted, but nothing is ever sent; the code says the layouts are "still to define".
  - No table maps an RFID tag to a rock in `RockData.json`.
  - A group holds one payload subscription at a time, so subscribing to the XRF scanner replaces the SSU or SPM subscription, while the mission description says "Spectroscopy readings are taken at each POI."
- **Question.** What will the XRF and CTS packets contain, and when? Will the rock name and composition be in the XRF packet? Will a team be able to receive XRF data and the payload device's data at the same POI?

### 14. Position and other crew

- **What we found.**
  - Last year's coordinate document says "All coordinates follow the same units found in the TSS (meters)" and puts the HAB at (-5670, -10060).
  - The annotated Rock Yard map shows X increasing to the right and Y upward.
  - Nothing states the origin, which way is north, or what `imu.heading` is measured from.
  - In the code, position is written by commands 2017 to 2019 "from the TSS-Location-App Python server".
  - `EVA.json` holds one suit.
  - The mission description says "NASA will provide a method for simulating the DCU location system to assist with your development."
- **Question.** How does the EV's position reach TSS this year, and do teams send it? Is the grid the same as last year, where is north, and what is `imu.heading` relative to? Will POI coordinates use this grid? Where does the second crew member's position come from? When will the location simulator be available?
- **Why it matters.** The map must show our own position and "the location of live assets, such other crew members" (requirement 2b).

### 15. Procedures for 2026-27

- **What we found.** The procedure, mission description and coordinate documents inside the TSS repository are the 2025-26 versions. The sample egress procedure in the FY27 mission description is identical to the one in the 2025-26 mission description.
- **Question.** When will the 2026-27 egress, ingress, camera deployment and teardown, sample marker and scientific payload procedures be published? Will the camera or the payload hardware report any state through TSS?

### 16. Telemetry ranges and warnings

- **What we found.**
  - The ranges document gives a minimum and maximum for each value.
  - It also says the user "should be alerted if the values are nearing their minimum nominal value, even if they are still within range", and gives no threshold for "nearing".
  - In the current build some values sit outside their range all the time (coolant storage 0, suit oxygen pressure 0, total suit pressure about 0).
- **Question.** Is this the ranges document for 2026-27? Is there an intended threshold for "nearing", or do teams choose it? At Test Week, will faults be injected through the `error` flags, through telemetry going out of range, or both?

### 17. Network at Test Week

- **What we found.** TSS identifies a device by its IP address. A device whose address changes reappears as a new, unassigned device.
- **Question.** Will device addresses stay fixed for a session? What should we do if the headset's address changes mid-run?
