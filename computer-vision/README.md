# Computer vision

Code for the computer vision module goes here. In the team's proposal its job is to find the UIA panel in the headset camera image and locate the switch the current procedure step needs, so the headset can highlight it.

Owner: other team members. No name is recorded here because the repository is public.

Coding agents and new contributors: start with [AGENTS.md](AGENTS.md), the context file for this module.

## Status

No code yet. Language, framework, models and layout are the owner's choice.

## How this module meets the others

Proposed, not settled:

- Per the proposal it runs on a laptop, not on the headset. Whether that is the backend's laptop is not decided.
- The draft [headset to backend contract](../docs/backend/headset-backend-contract.md) has one WebSocket between headset and laptop and reserves message types under the `cv.` prefix for this module. Its envelope and the rules for adding message types are in its section 3. The `cv.*` messages themselves are for this module's owner to define. How this module's results reach that socket is undecided.
- The switch a step is about is the step's `target` in the procedure files under [procedures/](../procedures/).

The design for this module belongs in the Computer Vision tab of the team's Design Docs file.
