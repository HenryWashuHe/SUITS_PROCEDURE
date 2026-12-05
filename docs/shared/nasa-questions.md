# Questions for the NASA SUITS tech team

For the mission leads to send to `nasa-suits@mail.nasa.gov`, or raise at NASA orientation. Prepared by Procedures, 2026-11-22. Rechecked against NASA's newer TSS commit on 2026-12-04.

Everything under "What we found" comes from three sources: reading and running the TSS at `SUITS-Techteam/TSS2027`, first at commit `7dfc42b` (2026-11-19) and rechecked against `0fa19a4` (2026-12-03) on 2026-12-04; the documents in its `documents/` folder, which are all 2025-26 editions; and the FY27 mission description. File and line references are for `0fa19a4`. Details are in [tss-reference.md](tss-reference.md). The questions are ordered by how much they block us.

NASA has answered none of the questions directly. NASA's commits up to `0fa19a4` answer parts of questions 5, 10 and 12 in code. Each keeps its number and says what was found, and what is still open.

## A. Blocking our design

### 1. How do teams read suit telemetry in 2027?

- **What we found.** The documented subscribe protocol on UDP 14141 sends only UIA switches, DCU switches and the SPM or SSU state. It has no device ID for suit telemetry (oxygen, suit pressure, heart rate, battery), error flags, position or EVA status. Those are reachable only through the older request/reply interface on UDP ports 14142 to 14151, which the README does not mention, or by fetching `EVA.json` over HTTP, where the README requires UDP "instead of a HTTPS connection". NASA's developer notes say TSS "only translates to binary when it sends to students" (`src/README.md:163`), which suggests the subscribe protocol is the intended route, yet it has no device for suit telemetry.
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

### 5. DCU battery byte

- **Answered by commit `0fa19a4`: the byte is fixed.** In commit `7dfc42b` byte 0 of the DCU telemetry packet was always 0, because it was read from `dcu.batt.lu`, a key that does not exist. At `0fa19a4` it is read from `dcu.batt` (`src/data.c:1440`) and follows the switch. Measured: `dcu.batt` true gives DCU data `01 00 00 00 00 00`, and the BATTERY switch on the web page gives 0 on its LOCAL side and 1 on its UMB side.
- **What we found.** Both README tables, the web page labels and the code comment agree: 0 is LOCAL (the telemetry table calls it SUIT) and 1 is UMB. The firmware of the physical DCU is not in the repository.
- **Question.** Will the physical DCU report the same, 0 = LOCAL and 1 = UMB?
- **Why it matters.** "BATT – UMB" and "BATT – LOCAL" in the egress procedure are verified from this byte. A team that still runs a build older than `0fa19a4` reads 0 in both positions.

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
  - TSS and its web page have one BATT switch (LOCAL/UMB) and a COMM A/B switch, as the mission description does. The DCU photo on page 8 of the FY27 mission description also shows a COMMS switch and one BATT switch. For CO2 the mission description says A/B, while the TSS web page, the README's tables and the photographed DCU all say PRI/SEC.
  - The 2025-26 Test Week procedure has "BATT - PRI" and "CO2 - PRI" steps, which match the photo. The FY27 sample procedure has "Verify COMMS – A" and "Verify CO2 – A", which match the mission description's switch list. That sample is unchanged from the 2025-26 mission description, and last year's Test Week procedure did not follow it.
  - The ranges document tells the crew to switch "from primary to secondary battery on the DCU". TSS has no such switch. Up to commit `7dfc42b` its command table for the physical DCU also had two battery commands (`dcu.batt.lu`, `dcu.batt.ps`) and none for COMM. At `0fa19a4` it has one battery command (2011, `dcu.batt`) and a COMM command (2013, `dcu.comm`) (`src/data.h:126-131`), which matches the web page and the mission description. The photos in the repository did not change.
- **Question.** Which set of six switches will the Test Week DCU have, and what will TSS report for each?
- **Why it matters.** Our display draws a copy of the DCU so the crew member can find switches they cannot see on their chest.

### 8. "BOTH DCU", two crews and one UIA

- **What we found.**
  - The sample procedure gives the actor of nine egress steps as "BOTH DCU" and of one as "DCU".
  - The scenario "begins with two EV crews egressing", while each team deploys its solution "for one EVA crew member".
  - The UIA in `documents/peripherals/uia.jpeg` has an EV-1 and an EV-2 set of switches.
  - TSS gives each team one set of six UIA values and has two peripheral groups, A and B.
  - At `0fa19a4` the command table for the physical UIA has no commands for the EV-2 switches. The four `eva2_*` entries of `7dfc42b` (commands 2005 to 2008) were removed (`src/data.h:118-123`).
- **Question.** What does "BOTH DCU" mean for a team with one crew member? Will two teams use one UIA at the same time, one of them on the EV-2 side? If so, will the procedure text and the TSS values for that team refer to EV-2 and EMU-2?
- **Why it matters.** The step text ("EV-1", "EMU-1"), the switch we highlight on the UIA and the DCU copy on our display all depend on the answer.

## B. Blocking our testing

### 9. The suit simulation does not respond to switches

- **What we found.**
  - Flipping UIA or DCU switches changes no telemetry value (measured again on `0fa19a4`: two teams ran side by side for 1,633 ticks, one with switches changed, and no telemetry field differed). The functions that link switches to the simulation return early (`src/data.c`, lines 354 to 919, the check `if (!backend || backend->sim_engine)`).
  - Tank venting, tank fill and suit pressurization never happen, so the "Wait until" steps in the egress procedure cannot be rehearsed in a test session. The vent wait and the suit pressure wait never become true in a session. The two tank fill waits, with the 2025-26 threshold of 2950 psi, are true for the first 128 ticks after the EVA starts and never after, whatever the switches say (calculated from `src/lib/simulation/config/eva.json:21-48`).
  - The simulation also reads UIA keys that do not exist in `EVA.json` (`uia.eva1_power`, `uia.eva1_oxy` and six more, `src/data.c:2126-2147`); the file has `uia.eva_power`. So removing the early returns alone would not make venting or filling work. The DCU battery key was corrected at `0fa19a4` (`dcu.batt`, `src/data.c:2170`).
- **Question.** Is this known, and when will a build with working switch-driven telemetry be available?

### 10. How do the physical UIA and DCU reach TSS?

- **Answered in part by code: the command table accepts all twelve switches.** NASA rewrote the table in commit `e8b12b6` (2026-11-23; read, `git log -S`), and it is unchanged at `0fa19a4`. Up to `7dfc42b` ten of the commands for the physical UIA and DCU named keys that did not exist (`uia.eva1_*`, `uia.eva2_*`, `dcu.batt.lu`, `dcu.batt.ps`), and there was no command for COMM. At `0fa19a4` commands 2001 to 2004 write `uia.eva_power`, `uia.eva_oxy`, `uia.eva_water_supply` and `uia.eva_water_waste`, 2009 and 2010 write `uia.oxy_vent` and `uia.depress`, and 2011 to 2016 write `dcu.batt`, `dcu.oxy`, `dcu.comm`, `dcu.fan`, `dcu.pump` and `dcu.co2` (`src/data.h:116-131`). Measured on a per-team port: each of the twelve was answered with status 1 and changed its byte in the telemetry stream.
- **What we found.**
  - On port 14141 the switch commands (2001 to 2016) are still answered with status 0 and change nothing (measured with 2001, 2011 and 2012; `src/server.c:325-335`). They are accepted only on the per-team ports (`src/server.c:263-274`). A comment in the code plans to move them to port 14141 (`src/server.c:264`).
  - Commands 2005 to 2008, the EV-2 side of the UIA, were removed and are answered with status 0 (measured).
  - NASA's developer notes still give the old example, command 2003 for `eva.uia.eva1_power` (`src/README.md:132`). In the table 2001 is power and 2003 is water supply.
  - Port 14141 already registers a sender as a DCU or a UIA (commands 1 and 2, `src/groups.c:11-20, 98-113`) and routes the SPM and SSU snapshots (commands 3003 and 3004) to the group's team (`src/server.c:337-342`). No command on that port carries a switch value (read).
  - NASA's notes say the UIA and DCU "only send when something happens" (`src/README.md:141`). They do not say to which port.
  - The firmware of the devices is not in the repository.
- **Question.** How will the physical UIA and DCU send their switch positions at Test Week: to a per-team port with these command numbers, or to port 14141 once it accepts them?
- **Why it matters.** Until we know, we test by setting values on the TSS web page or with these commands from a test script.

### 11. Egress thresholds

- **What we found.**
  - The sample procedure in the mission description says "Wait until EV1 Primary O2 tank > 3000 psi". Tank pressure in TSS is storage × 30 and cannot exceed 3000, so "> 3000" can never be true.
  - The 2025-26 Test Week procedure said "> 2950 psi".
  - "Wait until SUIT Pressure, O2 Pressure = 4" needs a tolerance.
- **Question.** What are the intended thresholds and tolerances?

### 12. Errors in the README examples and payloads

- **Answered in the code at `0fa19a4`: two of the six errors are fixed.**
  - The README's example Ack had length bytes `00 0a` for a 12-byte packet. It now reads `00 0c` and is a valid packet (`README.md:221`; changed in commit `9496ddf`, 2026-11-24).
  - The SPM payload was 31 bytes in code and 32 in its README, with the last float cut short. The code now sends 32 (`src/data.c:1476`; changed in commit `37be61a`, 2026-11-23; measured: 32 data bytes on `0fa19a4`, where a build of `7dfc42b` sent 31).
- **What we found.** Four still true at `0fa19a4`:
  - The README's example Subscribe packet ("Full packet bytes") has length bytes `00 0c` for a 13-byte packet, although the field list above it says `00 0d` (`README.md:214, 220`). TSS itself does not answer the packet as printed (measured).
  - The SSU status "complete" is sent as 255 (measured). The SSU README now lists `complete`, but in its drill-state table, and its status byte still ends at 2.
  - Telemetry arrives about every 1.2 s on an idle server (measured), where the README says every second.
  - `scripts/simulate_position.py` changes nothing when run against this build (measured). It sends to port 14141 (`scripts/simulate_position.py:60`), where its commands are refused.
- **Also found at `0fa19a4`**, two smaller README errors (read): the README's SSU example calls the 34-byte payload 33 bytes (`README.md:236`), and the SSU README names sensor value 0 NOT READY (`src/lib/ssu_simulation/README.md:27`) where the code and `EVA.json` say stowed (`src/data.c:1404`).
- **Question.** Which of the remaining four, and of the two smaller ones, will change, so we know what to code against?

## C. Needed before we build those features

### 13. XRF and comm tower data

- **What we found.**
  - Subscribing to the XRF scanner (device 6) or CTS (device 5) is accepted, but nothing is ever sent (measured); the code says the layouts are "still to define" (`src/data.c:1508`). NASA's developer notes at `0fa19a4` say the same and call the CTS "in progress" (`src/README.md:23, 184`).
  - No table maps an RFID tag to a rock in `RockData.json`.
  - A group holds one payload subscription at a time, so subscribing to the XRF scanner replaces the SSU or SPM subscription, while the mission description says "Spectroscopy readings are taken at each POI."
- **Question.** What will the XRF and CTS packets contain, and when? Will the rock name and composition be in the XRF packet? Will a team be able to receive XRF data and the payload device's data at the same POI?

### 14. Position and other crew

- **What we found.**
  - Last year's coordinate document says "All coordinates follow the same units found in the TSS (meters)" and puts the HAB at (-5670, -10060).
  - The annotated Rock Yard map shows X increasing to the right and Y upward.
  - Nothing states the origin or what `imu.heading` is measured from. The only sign of north is a small north arrow in the lower right of the annotated map; it points up, toward increasing Y.
  - In the code, position is written by commands 2017 to 2019 "from the TSS-Location-App Python server".
  - `EVA.json` holds one suit.
  - The mission description says "NASA will provide a method for simulating the DCU location system to assist with your development."
- **Question.** How does the EV's position reach TSS this year, and do teams send it? Is the grid the same as last year, where is north, and what is `imu.heading` relative to? Will POI coordinates use this grid? Where does the second crew member's position come from? When will the location simulator be available?
- **Why it matters.** The map must show our own position and "the location of live assets, such other crew members" (requirement 2b).

### 15. Procedures for 2026-27

- **What we found.**
  - The procedure, mission description and coordinate documents inside the TSS repository are the 2025-26 versions. The sample egress procedure in the FY27 mission description is identical to the one in the 2025-26 mission description.
  - TSS already takes state from a physical SPM and SSU (commands 3003 and 3004, `src/server.c:337-342`, `src/data.c:1039, 1127`) and streams it as devices 3 and 4. NASA's SSU README says "During the challenge, the SSU is a physical device" (`src/lib/ssu_simulation/README.md:8`). TSS holds no camera data: a search of the repository outside `documents/` for "camera" and "gopro" finds nothing (read).
- **Question.** When will the 2026-27 egress, ingress, camera deployment and teardown, sample marker and scientific payload procedures be published? Will the camera report any state through TSS? Are the SPM, SSU and CTS that TSS models the scientific payloads of the 2026-27 procedures?

### 16. Telemetry ranges and warnings

- **What we found.**
  - The ranges document gives a minimum and maximum for each value.
  - It also says the user "should be alerted if the values are nearing their minimum nominal value, even if they are still within range", and gives no threshold for "nearing".
  - In the current build some values sit outside their range all the time (coolant storage 0, suit oxygen pressure 0, total suit pressure about 0; measured on `0fa19a4`).
- **Question.** Is this the ranges document for 2026-27? Is there an intended threshold for "nearing", or do teams choose it? At Test Week, will faults be injected through the `error` flags, through telemetry going out of range, or both?

### 17. Network at Test Week

- **What we found.** TSS identifies a device by its IP address. A device whose address changes reappears as a new, unassigned device.
- **Question.** Will device addresses stay fixed for a session? What should we do if the headset's address changes mid-run?
