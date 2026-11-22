# UI kit: reusable headset parts and how to build them with MRTK3

For every subteam that puts something on the headset. Each part below wraps one MRTK3 mechanism, so feature code uses the kit and never calls MRTK3 directly. Visual design (colour, type, layout) comes from the UI design team as theme tokens and prefab variants; this page covers mechanisms only.

Sources: the MRTK3 repository (`MixedRealityToolkit/MixedRealityToolkit-Unity`, commit `83c8c1d`), read file by file. Class and member names here were confirmed in that source. The code samples have not been compiled yet; treat them as a starting point for the first kit pull request.

## 1. Project facts to know first

| Fact | Detail |
|---|---|
| Packages | `org.mixedrealitytoolkit.*` (core, input, uxcore, uxcomponents, spatialmanipulation, standardassets, windowsspeech) |
| XR Interaction Toolkit | Use **2.x**; the MRTK3 sample project pins 2.6.3. The MRTK3 README says 3.0, but every package manifest and all the code are 2.x. |
| Scene | `MRTK XR Rig.prefab`, no other Main Camera, `MRTKInputSimulator` for the editor, and an EventSystem (the rig has none; copy `EventSystem.prefab` from the MRTK3 sample project) |
| MRTK profile | A fresh project has no profile assigned. Create our own `MRTKProfile` asset and assign it on both tabs of **Project Settings > MRTK3**: Standalone (used by the Mac editor) and UWP (used by the headset build). |
| UWP capabilities | Microphone, InternetClient, InternetClientServer, PrivateNetworkClientServer (local network), GazeInput, SpatialPerception, WebCam |
| UI | Canvas-based (`uxcomponents`), which MRTK3 recommends over its non-canvas set |
| Canvas | Create with **GameObject > UI > MRTK > Canvas**: world space, scale 0.001, so 1 unit = 1 mm. A plain Unity canvas does not respond to hands. |
| Standard button | `Action Button.prefab`, 32 × 32 mm |
| Not in MRTK3 | Toast or alert banner, progress bar, tooltip, billboard, haptics. The kit builds the first four; HoloLens has no haptics, so feedback is visual and audio. |
| Data binding | MRTK3's data-binding and theming package is marked experimental and is not wired into the Canvas prefabs. Do not use it; bind views to view models with C# events. |

## 2. One control, every kind of input

Any object with a collider and a `StatefulInteractable` (or its subclass `PressableButton`) receives all of these as the same click, `OnClicked`. A feature never handles them separately.

| Input | How the crew member does it | Works in the Mac editor |
|---|---|---|
| Far ray + pinch | Point the hand ray, pinch thumb and index | Yes: hold Space, left-click |
| Gaze + pinch | Look at the target, pinch | Yes: Tab + mouse to aim, then pinch |
| Finger press | Push the button with the index finger | Yes: hold Space, scroll the wheel to push in |
| Dwell | Hold the ray or gaze on the target for a set time | Yes |
| Voice | Say the control's phrase | **No.** Windows and the headset only |
| Mouse | Click | Yes, on controls with `UGUIInputAdapter` |

- **Near and far switch by themselves.** Within about 10 cm of a control, the hand's ray and gaze-pinch turn off and finger press turns on.
- **The hand has to be posed for pinch to count.** The far ray works only while the palm faces away from the user. Gaze + pinch is stricter: the hand must also be raised into view, within 45° of straight ahead.
- **Only gaze dwell and voice need no hand at all.** Far-ray dwell still needs a tracked hand with the palm facing away.
- **A release during tracking loss does not click.** This is MRTK3's design, and it is why every kit control also takes a voice phrase.

## 3. The parts

| Part | Use it for | MRTK3 underneath | Mac editor |
|---|---|---|---|
| `Tappable` | Any button or selectable object | `StatefulInteractable.OnClicked` | Yes |
| Finger-press button | Buttons the crew member pushes | `PressableButton` in `Action Button.prefab` | Yes |
| `HoldToConfirm` | Actions that must not fire by accident | `StatefulInteractable.isSelected` plus a timer | Yes |
| `VoiceCommands` | Phrases that work without looking at anything | Keyword recognition subsystem | Stand-in: keyboard keys |
| `PinchGesture` | A pinch with no target, for example "drop a pin here" | Hands aggregator, `TryGetPinchProgress` | Yes |
| `PalmUp` / hand menu | A menu that appears when the palm faces the user | `HandConstraintPalmUp`, `HandMenuBase.prefab` | Yes, by rotating the hand |
| `FloatingPanel` | A panel that follows the user and can be pinned | `Follow` solver, `ObjectManipulator` | Yes |
| `AlertBanner` | A message that appears centred, then docks to the edge | `Follow` solver on a small canvas | Yes |
| `ConfirmDialog` | A yes/no question | `DialogPool`, `CanvasDialog.prefab` | Yes |
| `StepProgress`, `LiveValue` | "6 of 26" bar; a live number with its target | Plain UGUI on an MRTK canvas | Yes |
| `WorldLabel` | A label fixed in the world that faces the user | Small script (MRTK3 has no billboard) | Yes |
| `SpeechOut` | Reading text aloud | Text-to-speech subsystem | Stand-in: logs the sentence |

## 4. How to build each part

### Tappable

1. Give the object a collider that is not a trigger, on a normal layer.
2. Add `StatefulInteractable`. For a button pushed by a finger, use `PressableButton` (or start from `Action Button.prefab`).
3. Add the script and wire `Tapped`.
4. In the Inspector, set a unique **Speech Recognition Keyword** and decide whether **Voice Requires Focus**. The default keyword on every control is "select" with focus required, so leaving it means every control shares one phrase.

```csharp
using MixedReality.Toolkit;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(StatefulInteractable))]
public class Tappable : MonoBehaviour
{
    public UnityEvent Tapped = new UnityEvent();
    private StatefulInteractable interactable;

    private void Awake() => interactable = GetComponent<StatefulInteractable>();
    private void OnEnable() => interactable.OnClicked.AddListener(HandleClicked);
    private void OnDisable() => interactable.OnClicked.RemoveListener(HandleClicked);
    private void HandleClicked() => Tapped.Invoke();
}
```

For visuals, the UI team reads `GetSelectionProgress()` (0 to 1) and the hover flags `IsRayHovered`, `IsPokeHovered`, `IsGazeHovered`.

To limit how a control can be activated, for example finger press only on a critical button:

```csharp
interactable.DisableInteractorType(typeof(IRayInteractor));        // no far ray
interactable.DisableInteractorType(typeof(IGazePinchInteractor));  // no gaze + pinch
interactable.DisableInteractorType(typeof(IGrabInteractor));       // no near pinch (PressableButton already does this)
interactable.AllowSelectByVoice = false;
```

Set the keyword and these options in the Inspector or in `Start`. Changing them later re-registers the control and cancels any press in progress.

### Finger-press button

Use `Action Button.prefab`. For a custom shape:

1. Orient the object so its local +Z points away from the user, into the surface.
2. Add a non-trigger `BoxCollider` as the first collider. It is the press footprint and must span the full travel.
3. Add `PressableButton`; set `StartPushPlane` at the front face and `EndPushPlane` deeper along +Z.
4. Leave `EnforceFrontPush` and `RejectXYRollOff` on.

A button that faces the wrong way, uses a trigger collider, or sits on the Ignore Raycast layer never presses, and nothing reports why.

### HoldToConfirm

```csharp
using MixedReality.Toolkit;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(StatefulInteractable))]
public class HoldToConfirm : MonoBehaviour
{
    [SerializeField] private float holdSeconds = 1.5f;
    [SerializeField] private float dropoutGraceSeconds = 0.25f;   // brief tracking loss
    public UnityEvent Confirmed = new UnityEvent();
    public UnityEvent Cancelled = new UnityEvent();
    public float Progress { get; private set; }

    private StatefulInteractable interactable;
    private float held, gap;
    private bool fired;

    private void Awake() => interactable = GetComponent<StatefulInteractable>();

    private void Update()
    {
        if (interactable.isSelected)
        {
            gap = 0f;
            held += Time.deltaTime;
            if (!fired && held >= holdSeconds) { fired = true; Confirmed.Invoke(); }
        }
        else if (held > 0f)
        {
            gap += Time.deltaTime;
            if (gap > dropoutGraceSeconds)
            {
                if (!fired) Cancelled.Invoke();
                held = 0f; gap = 0f; fired = false;
            }
        }
        Progress = Mathf.Clamp01(held / holdSeconds);
    }
}
```

Voice and dwell hold a selection for only 0.3 s, so they can never complete a hold. Turn both off on this control and give it a separate spoken path, such as a phrase followed by a `ConfirmDialog`.

### VoiceCommands

MRTK3 routes speech through a keyword recognition subsystem. Its only implementation is Windows speech, so it runs on the headset and in a Windows editor. On macOS the subsystem never registers and the helper below returns null.

```csharp
using MixedReality.Toolkit;
using MixedReality.Toolkit.Subsystems;

IKeywordRecognitionSubsystem keywords = XRSubsystemHelpers.KeywordRecognitionSubsystem;   // null on a Mac
if (keywords != null)
{
    keywords.CreateOrGetEventForKeyword("next step").AddListener(OnNextStep);
}
```

- The kit wraps this in `IVoiceCommands.Register(phrase, handler)`. On a Mac the stand-in maps each phrase to a keyboard key, so a feature can be developed and tested without speech.
- A phrase registered this way is global: it works without looking at anything. A phrase set on a control fires only while the control has focus, unless **Voice Requires Focus** is off.
- To switch voice on: tick the keyword subsystem in our MRTK profile, activate the rig's `MRTK Speech` object (inactive by default), and declare the Microphone capability. Until all three are done, voice does nothing and reports no error.
- Phrases are matched in lower case. Keep them short, distinct from one another, and identical to the button label ("see it, say it").

### PinchGesture

Raw pinch started and ended, independent of any target.

```csharp
using MixedReality.Toolkit;
using MixedReality.Toolkit.Subsystems;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

public class PinchGesture : MonoBehaviour
{
    [SerializeField] private XRNode hand = XRNode.RightHand;
    [SerializeField, Range(0f, 1f)] private float pressAt = 0.9f;
    [SerializeField, Range(0f, 1f)] private float releaseAt = 0.6f;
    public UnityEvent PinchStarted = new UnityEvent();
    public UnityEvent PinchEnded = new UnityEvent();
    public bool IsPinching { get; private set; }

    private void Update()
    {
        IHandsAggregatorSubsystem hands = XRSubsystemHelpers.HandsAggregator;
        if (hands == null || Camera.main == null) return;
        if (!hands.TryGetPinchProgress(hand, out bool ready, out _, out float amount))
        {
            if (IsPinching) { IsPinching = false; PinchEnded.Invoke(); }
            return;
        }
        if (!IsPinching && ready && amount >= pressAt) { IsPinching = true; PinchStarted.Invoke(); }
        else if (IsPinching && amount <= releaseAt) { IsPinching = false; PinchEnded.Invoke(); }
    }
}
```

- Use `pinchAmount` with your own thresholds. The `isPinching` output is true for any partial pinch.
- This also fires while the user is pinching a button. Ignore it while any control is selected.

### PalmUp and hand menu

Start from `HandMenuBase.prefab` (`uxcomponents/HandMenu`). It combines `SolverHandler` (tracking a hand joint), `HandBounds` and `HandConstraintPalmUp`, and shows its content on `OnFirstHandDetected`.

- The prefab ships with **Require Flat Hand** and **Use Gaze Activation** on. Both are demanding in gloves; expect to turn the first off and to test on the device.
- Its content canvas starts active, so a freshly placed menu is visible until a hand has been seen and lost. In our variant, set the content canvas inactive by default. Keep the root active, or the palm-up check stops running.

### FloatingPanel

A world-space canvas that follows the user at a distance, without being locked to the head, and can be pinned.

1. Root object with `SolverHandler` (Tracked Target Type = Head) and `Follow`.
2. Under it, an MRTK canvas with a backplate (`UIPanelBackplate_R16.prefab`). The prefab arrives as a centred 40 × 40 square; set its anchors to stretch.
3. A grab bar: `BoxCollider`, `ObjectManipulator` with **Host Transform** set to the root. Give the collider about 10 mm of depth; on a canvas a default collider is 1 mm thick and hard to hit.
4. A follow/pin toggle: `Action Button.prefab` with Toggle Mode = Toggle.

```csharp
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using UnityEngine;

public class FloatingPanel : MonoBehaviour
{
    [SerializeField] private Follow follow;
    [SerializeField] private StatefulInteractable followToggle;
    [SerializeField] private ObjectManipulator grabBar;

    private void Awake()
    {
        followToggle.ForceSetToggled(follow.enabled, fireEvents: false);
        followToggle.IsToggled.OnEntered.AddListener(_ => follow.enabled = true);
        followToggle.IsToggled.OnExited.AddListener(_ => follow.enabled = false);
        grabBar.firstSelectEntered.AddListener(_ => followToggle.ForceSetToggled(false));   // grabbing pins it
    }
}
```

Starting values for a procedure panel at arm's length and beyond, to tune on the device:

| `Follow` setting | Value | Why |
|---|---|---|
| Min / Default / Max Distance | 1.0 / 1.25 / 1.6 m | Readable without near focus; reachable by ray |
| Max View Horizontal / Vertical Degrees | 40 / 30 | These are full widths, so ±20° and ±15°, about the HoloLens view. The panel moves only when it is leaving view. |
| Move Lerp Time | 0.5 to 1.0 s | Drifts back into view without snapping |

- Inside that cone the panel stays fixed in the world. That is what makes it a tag-along and not head-locked.
- A solver left enabled overrides a manual move every frame. Pinning must disable the solver, as the script does.
- Stock MRTK3 dialogs and slates follow at 0.3 to 0.9 m, which is finger-press range. Override the distances for anything used by ray.

### AlertBanner

MRTK3 has no toast. Build a small canvas with `SolverHandler` (Head) and a `Follow` with a tight cone (about 8° × 5°) and equal min, default and max distance.

- To show it centred: clear `SolverHandler.AdditionalRotation` and call `Follow.Recenter()`.
- To dock it: set `AdditionalRotation` to pitch the tracked target up by about 9°. The tight cone drags the banner to the top edge.
- Give it no colliders, so it never blocks a ray or a press.
- Keep the banner's centre plus half its height under about 14°, or it leaves the view.

### ConfirmDialog

One `DialogPool` in the scene; any feature calls:

```csharp
dialogPool.Get()
    .SetHeader("Abort procedure?")
    .SetBody("Progress on this step will be lost.")
    .SetPositive("Abort", _ => session.Abort())
    .SetNegative("Cancel")
    .Show();
```

Only one dialog is visible at a time across the whole app; a second call dismisses the first.

### StepProgress, LiveValue, WorldLabel

- **StepProgress:** a track with a fill image whose `anchorMax.x` is `done / total`, plus a label. Display only, so no collider.
- **LiveValue:** a number, its unit, its target and a met/not-met state, for wait steps ("1432 psi, waiting for below 10").
- **WorldLabel:** a small canvas placed at a world position, with a script that turns it to face the camera each frame. Point the label's +Z away from the viewer; MRTK3's `Orbital` solver with camera facing shows canvas content from behind.

### SpeechOut

`ISpeechOut.Say(text, priority)`. View models call it; views do not.

```csharp
using MixedReality.Toolkit;
using MixedReality.Toolkit.Subsystems;

TextToSpeechSubsystem tts = XRSubsystemHelpers.GetFirstRunningSubsystem<TextToSpeechSubsystem>();
bool spoke = tts != null && await tts.TrySpeak("UIA. Oxygen vent, open.", audioSource);
```

- `TrySpeak` needs an `AudioSource` and plays through it. A new call replaces the one in progress.
- MRTK3 has no queue, no priority and no stop. The kit adds them: alerts interrupt routine reading, and stopping is `audioSource.Stop()`.
- On a Mac the subsystem is present but does nothing: `TrySpeak` returns false. The stand-in logs the sentence when that happens, so do not use "is the subsystem null" as the test.
- Each call creates an audio clip that MRTK3 never frees. The kit destroys the previous clip it created.

## 5. Designing for gloves, low light and a small view

- **Voice first.** Every action has a phrase. Hand input is the second path, never the only one.
- **Pinch is thumb tip to index tip.** Whether the headset's own air-tap or MRTK3's distance measure decides a pinch, both depend on the hand tracker seeing those two fingertips. Whether a thick glove gives usable tracking has to be tested on the device before we rely on it.
- **Large targets and dwell.** Buttons can use `UseGazeDwell` so that holding gaze on them clicks with no hand at all.
- **Black is transparent.** The display adds light, so dark backplates nearly vanish. The stock MRTK3 backplate is dark blue; the UI team should check its brightness on the device in low light.
- **43° × 29° field of view.** Keep few things on screen and keep the ground clear.

## 6. The input simulator on a Mac

| Action | Keys |
|---|---|
| Right hand / left hand | Hold Space / hold Left Shift (T and Y latch a hand on) |
| Pinch | Left mouse button while holding the hand key |
| Push the hand in or out (finger press) | Hand key + mouse wheel |
| Rotate the hand (palm up) | Left Ctrl + mouse (right hand), Left Alt + mouse (left hand) |
| Eye gaze | Tab + mouse |
| Look around | Right mouse button + mouse |
| Move | W A S D, Q and E for down and up |

- The Game view must have focus.
- To simulate losing hand tracking mid-press: hold the hand key and the left mouse button, then let go of the hand key first.
- The simulator's pinch is a clean ramp, so it shows nothing about real pinch noise, gloves or the narrow view.

## 7. Rules for kit parts

1. A kit part wraps MRTK3 and exposes plain events and properties. Features do not import MRTK3 namespaces.
2. Anything that only runs on Windows or the device (voice, speech) sits behind an interface with a stand-in for the Mac editor.
3. Each part ships with a play-mode test. MRTK3's own tests simulate hands with `InputTestUtilities` and `TestHand`; ours can do the same once `Packages/manifest.json` lists the MRTK3 core and input packages and `com.unity.inputsystem` under `testables`.
4. Anything under an MRTK3 `Experimental` folder (scroll lists, in-scene keyboard) is used only through a kit wrapper, because MRTK3 may change it.
5. Looks are set by theme tokens and prefab variants from the UI design team, never by values typed into a kit script.
