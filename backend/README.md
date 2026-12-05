# Backend and API

Code for the laptop backend goes here: the server the headset connects to, the laptop's link to NASA's telemetry server (TSS), and the procedure engine.

Owner: other team members. No name is recorded here because the repository is public.

Coding agents and new contributors: start with [AGENTS.md](AGENTS.md), the context file for this module.

## Status

No code yet. Language, framework and layout are the owner's choice.

## How this module meets the others

- The headset talks to the backend over one WebSocket. The proposed messages are in [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md). It is a proposal for this module's owner to agree to or change. Where it goes beyond message shapes, and what it leaves undefined, is listed in [AGENTS.md](AGENTS.md), section 3.
- Procedures are data files under [procedures/](../procedures/), checked by [procedures/procedure.schema.json](../procedures/procedure.schema.json).
- What TSS sends and how it behaves is in [docs/shared/tss-reference.md](../docs/shared/tss-reference.md). Commands that run TSS locally are in [AGENTS.md](AGENTS.md), section 5.

The design for this module belongs in the Backend tab of the team's Design Docs file.
