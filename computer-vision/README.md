# Computer vision

Code for the computer vision module goes here: finding the UIA panel in the headset camera image and locating the switch the current procedure step needs, so the headset can highlight it.

Owner: to assign.

Coding agents and new contributors: start with [AGENTS.md](AGENTS.md), the context file for this module.

## Status

Empty. No code yet.

## How this module meets the others

- It runs on the laptop, next to the backend.
- It reaches the headset over the same WebSocket as the backend, with message types under the `cv.` prefix. The envelope and the rules for adding message types are in [docs/backend/headset-backend-contract.md](../docs/backend/headset-backend-contract.md), section 3. The `cv.*` messages themselves are for this module's owner to define.
- The switch a step is about is the step's `target` in the procedure files under [procedures/](../procedures/).

The design for this module belongs in the Computer Vision tab of the team's Design Docs file.
