# Backend and API

Code for the laptop backend goes here: the server the headset connects to, the laptop's link to NASA's telemetry server (TSS), and the procedure engine.

Owner: to assign.

Coding agents and new contributors: start with [AGENTS.md](AGENTS.md), the context file for this module.

## Status

Empty. No code yet.

## How this module meets the others

- The headset talks to the backend over one WebSocket. The proposed messages are in [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md). It is a proposal for this module's owner to agree to or change; it describes messages only, and how the backend is built inside is the owner's decision.
- Procedures are data files under [procedures/](../procedures/), checked by [procedures/procedure.schema.json](../procedures/procedure.schema.json).
- What TSS sends and how it behaves is in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md).

The design for this module belongs in the Backend tab of the team's Design Docs file.
