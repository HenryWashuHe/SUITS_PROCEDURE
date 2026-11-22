# SUITS_PROCEDURE

Design documents and procedure data for the Procedures subteam of Lunar Lions (Columbia Space Initiative), NASA SUITS 2026-27.

## Start here

| Document | What it is |
|---|---|
| [docs/ui-client-design.md](docs/ui-client-design.md) | Technical design document for the HoloLens client, in the team template. This is the text for the UI/Client tab of the shared Design Docs file. |
| [Interactive architecture](https://claude.ai/artifact/HUXZp6LVz3fknU9sv4egEB) | The same architecture as a clickable diagram: failure cases and step-through data flows. |
| [docs/ui-kit.md](docs/ui-kit.md) | Reusable headset parts (pinch, finger press, voice, panels, dialogs) and how to build each with MRTK3. |
| [docs/headset-backend-contract.md](docs/headset-backend-contract.md) | Message contract between the headset and the laptop backend. |
| [docs/tss-reference.md](docs/tss-reference.md) | What NASA's telemetry server does, read from its source and checked by running it. |
| [docs/nasa-questions.md](docs/nasa-questions.md) | Questions for the NASA SUITS tech team, for the mission leads to send. |

## Procedure data

| File | What it is |
|---|---|
| [procedures/egress.json](procedures/egress.json) | The 26-step egress procedure from the FY27 mission description, as data. |
| [procedures/procedure.schema.json](procedures/procedure.schema.json) | JSON Schema for procedure files. |

Check a procedure file against the schema:

```bash
python3 -c "import json, jsonschema; jsonschema.validate(json.load(open('procedures/egress.json')), json.load(open('procedures/procedure.schema.json')))"
```

## Status

Draft for design review. There is no client or engine code in this repository yet.
