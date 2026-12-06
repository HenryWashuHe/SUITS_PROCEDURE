# SUITS TDD — UI: Constants panel + Caution & Warning alerts on TSS

> Copied from the UI/Client tab of the team's Design Docs file as it stood on 2026-12-04. The Google Doc is where this document is edited; this copy is for reading alongside the code. The architecture diagram is embedded in the Google Doc and is not reproduced here.

Nov 29, 2026 · Kai

**Project:** NASA SUITS 2026–27 · **Subteam:** UI · **Feature / Component:** Constants strip + Caution & Warning (C&W) alerts

**Owner:** Kai · **Reviewers:** [Erica, Henry, Procedure lead] · **Last updated:** 2026-11-29

**Status:** Draft (brainstorm) · **Code / task link:** [team repo — TBD]

## 1. Overview & Problem

**One-sentence summary:** We are building a vitals strip and C&W alerts on the HoloLens 2 so that the EV sees suit problems from TSS immediately, with the fix.

**Problem / motivation:** Suit telemetry changes every second and the EV can't watch raw numbers. HITL 2 (Dec 13) tests exactly this: telemetry + C&W.

**Context:** HL2 app (Unity 2022.3 + MRTK3) reading NASA's TSS 2027 over UDP. Last year's Magic Leap code (WarningCanvasUI, threshold monitor) can be ported.

## 2. Goals, Requirements & Scope

**Primary goal:** Live vitals + colour-coded alerts with NASA's fix action on the HL2 by Dec 13.

**Must-have behavior:**

1. O2, suit pressure and heart rate on the upper edge of view; hide/show by voice + gesture.
2. Every field classed Nominal / Caution / Warning against the TSS ranges.
3. Alert pops up centre → minimizes to the edge → one button lists all active alerts.
4. Each alert shows its fix (e.g. scrubber > 60 % → flip DCU CO2).

**Constraints:** TSS UDP at 1 Hz · alert < 1 s after the packet · ≥ 60 FPS · additive display, so only alerts are saturated · done before finals (Dec 14).

**Out of scope:** DCU mirror, procedure checklist, Luna voice UI, network-loss handling, 2nd EV.

**Definition of success:** Error injected in TSS → correct alert + fix on the HL2 within 1 s.

**What it looks like (proposal mockups):** frames from "Final Proposal Mockups" in the UI subteam's Figma file (October 2026), exported 2026-12-05 at 1440 × 936. Added to this copy only; not in the Google Doc tab. Figma stays the source. The "SUIT" panel in the top-left corner is the constants strip.

| Frame | Shows | Not final yet |
|---|---|---|
| <img src="img/ui-mockups/egress-step.jpg" width="420" alt="Egress step with the constants strip"> | Constants strip during egress: O2, suit pressure, heart rate · value, unit, trend word ("slow drop", "Steady"), range bar with a tick · header = overall level ("Nominal") | Step text "Turn top knob clockwise to 2" is a placeholder (the TSS DCU has switches) |
| <img src="img/ui-mockups/warning-wrong-switch.jpg" width="420" alt="Wrong-switch warning"> | Warning pop-up in the centre: red, icon, title, one-line fix ("Flip the switch back up.") | Title still says "top knob" · minimized edge state and alert list (must-have 3) not drawn |
| <img src="img/ui-mockups/low-o2-tile.jpg" width="420" alt="O2 tile out of range"> | A value out of range: the O2 tile turns red at 19 % (NASA's minimum for O2 storage is 20 %) | Header still says "Nominal" · heart-rate value blank · no Caution colour or greyed-out state drawn · round buttons = hand menu, not this feature |
| <img src="img/ui-mockups/navigation.jpg" width="420" alt="Navigation with the strip"> | Strip stays in the same corner while navigating | Map, timeline and route markers belong to navigation |
| <img src="img/ui-mockups/poi-task.jpg" width="420" alt="POI task with the strip"> | Strip stays in place during POI work, next to the geology and XRF panels | Heart-rate value blank |

Dark-green panel bodies will look nearly transparent on the additive display; check on the HL2 in low light ([ui-kit.md](ui-kit.md), section 5). Backgrounds are placeholder photos.

## 3. Proposed Architecture & Data Flow

**Architecture diagram:** embedded in the Google Doc.

**How it works:**

1. TssClient polls TSS each second and decodes on a background thread.
2. TelemetryHub hands the data to the Unity main thread.
3. ConstantsStrip updates; CwEvaluator checks each field against ThresholdTable.
4. AlertManager raises or clears alerts → pop-up, edge badge, list.

**Main modules / responsibilities:** TssClient = network · CwEvaluator + ThresholdTable = rules (as data) · AlertManager = state, priority, dedupe (shared by all subteams) · views = rendering only.

**Key assumptions:** HL2 and TSS on the same network · TSS stays at 1 Hz · one app holds every subteam's UI.

## 4. Interfaces & Integration Contract

**Inputs:** TSS 2027 telemetry · UDP port 14141, big-endian · 1 Hz · e.g. HR 92 bpm, suit pressure 4.0 psi. Limits from NASA's range sheet (e.g. HR 50–160, suit O2 3.5–4.1 psi, scrubber ≤ 60 %).

**Outputs:** Alert {id, field, severity, value, limit, message, fixAction} → AlertManager → alert views · VitalsSnapshot → Constants strip.

**Interface / API:** v0.1 — AlertManager.Raise(Alert), Clear(id), Active, OnRaised · TssClient.OnTelemetry.

**Failure behavior:** no data for 3 s → "TSS link lost", values greyed · bad packet dropped · hysteresis so alerts don't flicker.

**Performance budget:** packet → alert < 1 s · ≥ 60 FPS on HL2.

## 5. Implementation Approach & Trade-offs

**Proposed approach:** C# + MRTK3 (follow solver, speech keywords) · thresholds in a ScriptableObject · test in the editor against a local TSS fork, then on HL2 via Device Portal.

**Reuse vs. build:** Reuse MRTK3 UI parts + last year's warning layout · build the 2027 UDP client and AlertManager.

**Alternative considered:** Thresholds hard-coded per panel (last year), or a laptop relaying TSS to the headset.

**Decision & rationale:** One AlertManager + data-driven thresholds: other subteams plug in, ranges change without code edits. Direct UDP avoids a laptop as an extra failure point.

## 6. Dependencies & Integration Plan

**Upstream dependencies:** team repo · Windows build PC + HL2 slot · local TSS fork running · Unity version settled (62f1 vs 62f2).

**Downstream consumers:** the EV · Procedure, Nav, Geology, Luna (raise alerts) · DCU mirror (Jan).

**Coordination needed:** Alert schema + API with all subteams · C&W ownership with Procedure · shared voice-keyword list.

**Integration plan:** Merge at the sprint review before Dec 13; test on HL2 during HITL 2.

## 7. Testing & Acceptance Criteria

**Unit / component tests:** packet decode · Nominal / Caution / Warning per range · dedupe · Warning sorted before Caution.

**Edge / failure cases:** no packets, truncated packet, NaN, value flapping on a limit, wrong TSS IP.

**Integration test:** Inject a scrubber error in the TSS web UI → alert on HL2 → flip DCU CO2 → alert clears.

**Metrics / validation:** packet-to-alert latency · FPS · strip values vs TSS.

**Acceptance criteria:**

- Given an injected TSS error, the alert + fix appears on the HL2 within 1 s.
- Strip values match TSS for a 5-minute run.
- With TSS stopped, "link lost" shows within 3 s and no false alerts fire.

## 8. Milestones & Deliverables

| Milestone | Date | Deliverable | Done when / Owner |
|---|---|---|---|
| M0 — Design review | Sun 12/6 | Agreed interface + architecture | Owner: Kai |
| M1 — Working prototype | Mon 12/7 | Editor demo vs local TSS | Injected error shows a pop-up in Play mode |
| M2 — Integration | Wed 12/9 | Merged into the team build, on HL2 | Strip + full alert flow run on HL2 |
| M3 — Validation & handoff | Sun 12/13 | Tests + short README + demo | All 3 acceptance criteria pass |

## 9. Risks, Open Questions & Decisions

**Top risks:**

- Finals from Dec 14 → milestone slips → finish integration by Dec 9.
- No Windows PC / HL2 slot → no device test → book Dec 8–9 now.
- TSS API changes again → parser breaks → keep decoding isolated in TssClient.

**Open questions:** repo + build owner (Erica / Henry, this week) · caution margin + pop-up timeout (UI + Procedure, at M0) · Unity 62f1 vs 62f2 (build owner).

**Decisions needed from leads:** one shared AlertManager owned by UI · who builds on Windows for HITL 2.

### Design Review Checklist

- Problem and scope are clear
- Requirements are measurable
- Architecture diagram is included
- Inputs and outputs are explicitly defined
- Integration dependencies are identified
- Tests and pass/fail criteria are defined
- Milestones have owners and dates
- Open questions are surfaced

**Reviewer feedback / decision:** [Approved / Approved with changes / Revise and resubmit]

**Review notes:** [Feedback, decisions, next steps]

### References & Links

- [TSS2027 repo (NASA SUITS Tech Team)](https://github.com/SUITS-Techteam/TSS2027) — UDP API, EVA.json, eva-telemetry-ranges (draft, read 2026-10-08; changed 10-19)
- [Microsoft Learn: Choosing a Unity version for HoloLens 2](https://learn.microsoft.com/en-us/windows/mixed-reality/develop/unity/choosing-unity-version)
- Last year's code: columbiaspace/SUITS-MagicLeap-26 (WarningCanvasUI, TssVitalsOxygenMonitor)
- SUITS 2026–27 proposal §UI (submitted 2026-10-22) · team doc "HoloLens 2 VM/Dev Setup on Mac"
