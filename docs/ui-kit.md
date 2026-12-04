# UI kit: reusable headset parts and how to build them with MRTK3

For every subteam that puts something on the headset. Each part below wraps one MRTK3 mechanism, so feature code uses the kit and never calls MRTK3 directly. Visual design (colour, type, layout) comes from the UI design team as theme tokens and prefab variants; this page covers mechanisms only.

Sources: the MRTK3 repository (`MixedRealityToolkit/MixedRealityToolkit-Unity`, commit `83c8c1d`), read file by file. Class and member names here were confirmed in that source. The code samples have not been compiled yet; treat them as a starting point for the first kit pull request.

## 1. Project facts to know first

| Fact | Detail |
|---|---|
| Packages | `org.mixedrealitytoolkit.*` (core, input, uxcore, uxcomponents, spatialmanipulation, standardassets, windowsspeech) |
| XR Interaction Toolkit | Use **2.x**; the MRTK3 sample project pins 2.6.3. The MRTK3 README says 3.0, but every package manifest and all the code are 2.x. |
| Scene | `MRTK XR Rig.prefab`, no other Main Camera, `MRTKInputSimulator` for the editor, and an EventSystem (the rig has none; copy `EventSystem.prefab` from the MRTK3 sample project) |
| MRTK profile | A fresh project has no profile assigned. On both tabs of **Project Settings > MRTK3**, Standalone (used by the editor) and UWP (used by the headset build), press **Assign MRTK Default**. A profile made with **Create > MRTK > MRTKProfile** is empty and needs the entries in the profile table below. |
| Input handling | Input System only, as in the MRTK3 sample project. `UnityEngine.Input.GetKeyDown` throws under this setting; kit code reads `Keyboard.current`. |
| UWP capabilities | Microphone, InternetClient, InternetClientServer, PrivateNetworkClientServer (local network), GazeInput, SpatialPerception, WebCam |
| UI | Canvas-based (`uxcomponents`), which MRTK3 recommends over its non-canvas set |
| Canvas | Create with **GameObject > UI > MRTK > Canvas**: an ordinary canvas set to world space at scale 0.001 (1 unit = 1 mm), with no graphic raycaster. A default Unity canvas is screen-space, which is wrong for the headset. MRTK controls take hand input through their own colliders. Stock Unity UI controls (Button, Toggle, ScrollRect) answer hand rays only on a canvas made with **MRTK > Canvas + Graphic Raycasting**; the kit does not use them. |
| Standard button | `Action Button.prefab`, 32 × 32 mm |
| Not in MRTK3 | Toast or alert banner, progress bar, tooltip, billboard, haptics. The kit builds the first four; HoloLens has no haptics, so feedback is visual and audio. |
| Data binding | MRTK3's data-binding and theming package is marked experimental and is not wired into the Canvas prefabs. Do not use it; bind views to view models with C# events. |

**What an MRTK profile must hold.** The default profile (`org.mixedrealitytoolkit.core/Configuration/Default Profiles/MRTKProfile.asset`) has every row. A profile of our own starts as a copy of it, or has each row added by hand.

| Subsystem to tick | Configuration asset | Needed for |
|---|---|---|
| `MRTKHandsAggregatorSubsystem` | `MRTKHandsAggregatorConfig` | Pinch and hand joints, real or simulated |
| `SyntheticHandsSubsystem` | `MRTKSyntheticHandsConfig` | Hands in the input simulator |
| `OpenXRHandsSubsystem` | none | Hands on the headset |
| `WindowsKeywordRecognitionSubsystem` | `MRTKWinKeyRecogConfig` | Voice commands |
| `WindowsTextToSpeechSubsystem` | `MRTKWinTextToSpeechConfig` | Speech output |

- An empty profile starts no subsystem and logs nothing: the scene has no hands, no pinch, no voice and no speech.
- Ticking a subsystem does not assign its configuration asset. A subsystem that starts without one logs "Configuration could not be retrieved", and the keyword and hands aggregator subsystems then fail on a null reference.
- The default profile also ticks dictation and accessibility, which the kit does not use. The inspector shows a warning for accessibility, because we do not install that package.

**Where each kit dependency lives.** The kit's assembly definition references the assemblies in the last column. The last row applies to kit test assemblies only.

| Types | Namespace | Assembly |
|---|---|---|
| `StatefulInteractable`, `XRSubsystemHelpers`, the interactor interfaces (`IRayInteractor` and the others) | `MixedReality.Toolkit` | `MixedReality.Toolkit.Core` |
| `IKeywordRecognitionSubsystem`, `TextToSpeechSubsystem`, `IHandsAggregatorSubsystem` | `MixedReality.Toolkit.Subsystems` | `MixedReality.Toolkit.Core` |
| `PressableButton`, `DialogPool`, `IDialog` | `MixedReality.Toolkit.UX` | `MixedReality.Toolkit.UXCore` |
| `Follow`, `SolverHandler`, `ObjectManipulator`, `HandConstraintPalmUp` | `MixedReality.Toolkit.SpatialManipulation` | `MixedReality.Toolkit.SpatialManipulation` |
| `isSelected`, `firstSelectEntered` (inherited from `XRBaseInteractable`) | `UnityEngine.XR.Interaction.Toolkit` | `Unity.XR.Interaction.Toolkit` |
| `Keyboard` | `UnityEngine.InputSystem` | `Unity.InputSystem` |
| `InputTestUtilities`, `TestHand` (test assemblies only) | `MixedReality.Toolkit.Input.Tests` | `MixedReality.Toolkit.Input.Runtime.Tests` and `MixedReality.Toolkit.Core.TestUtilities` |

- `Unity.XR.Interaction.Toolkit` is required although no kit script names one of its types. Without it, a script that reads `isSelected` does not compile.
- The two test assemblies carry the define constraint `UNITY_INCLUDE_TESTS`, so a kit test assembly sets it too.

## 2. One control, every kind of input

Any object with a collider and a `StatefulInteractable` (or its subclass `PressableButton`) receives all of these as the same click, `OnClicked`. A feature never handles them separately.

| Input | How the crew member does it | Works in the Mac editor |
|---|---|---|
| Far ray + pinch | Point the hand ray, pinch thumb and index | Yes: hold Space, left-click |
| Gaze + pinch | Look at the target, pinch | Yes: Tab + mouse to aim, then pinch |
| Finger press | Push the button with the index finger | Yes: hold Space, scroll the wheel to push in |
| Dwell | Hold the ray or gaze on the target for a set time. Off by default: tick **Use Gaze Dwell** or **Use Far Dwell** on the control (1.0 s each by default). | Yes |
| Voice | Say the control's phrase | **No.** Windows and the headset only |
| Mouse | Click | Yes, on controls with `UGUIInputAdapter` |

- **Near and far switch by themselves.** Within about 10 cm of a control, the hand's ray and gaze-pinch turn off and finger press turns on.
- **The hand has to be posed for pinch to count.** The far ray works only while the palm faces away from the user. Gaze + pinch is stricter: the hand must also be raised into view, within 45° of straight ahead.
- **Only gaze dwell and voice need no hand at all.** Far-ray dwell still needs a tracked hand with the palm facing away.
- **A far selection is sticky.** By far ray or gaze + pinch, a control stays selected from the moment the pinch closes until it opens, wherever the hand or gaze moves in between. A dropped selection cannot be taken up again until the pinch has opened: pinch amount below 0.5 for the ray, below 0.1 for gaze + pinch.
- **A release during tracking loss does not click.** This is MRTK3's design, and it is why every kit control also takes a voice phrase.

## 3. The parts

| Part | Use it for | MRTK3 underneath | Mac editor |
|---|---|---|---|
| `Tappable` | Any button or selectable object | `StatefulInteractable.OnClicked` | Yes |
| Finger-press button | Buttons the crew member pushes | `PressableButton` in `Action Button.prefab` | Yes |
| `HoldToConfirm` | Actions that must not fire by accident | `StatefulInteractable.isSelected` plus a timer | Yes |
| `VoiceCommands` | Phrases that work without looking at anything | Keyword recognition subsystem | Stand-in: keyboard keys |
| `PinchGesture` | A pinch with no target, for example "drop a pin here" | Hands aggregator, `TryGetPinchProgress` | Yes |
| `PalmUp` / hand menu | A menu that appears when the palm faces the user | `HandConstraintPalmUp`, `HandMenuBase.prefab` | Yes: rotate the hand and, while **Use Gaze Activation** is on, aim the eye gaze at the palm (Tab + mouse) |
| `FloatingPanel` | A panel that follows the user and can be pinned | `Follow` solver, `ObjectManipulator` | Yes |
| `AlertBanner` | A message that appears centred, then docks to the edge | `Follow` solver on a small canvas | Yes |
| `ConfirmDialog` | A yes/no question | `DialogPool`, `CanvasDialog.prefab` | Yes |
| `StepProgress`, `LiveValue` | "6 of 26" bar; a live number with its target | Plain UGUI on an MRTK canvas | Yes |
| `WorldLabel` | A label fixed in the world that faces the user | Small script (MRTK3 has no billboard) | Yes |
| `SpeechOut` | Reading text aloud; chimes | Text-to-speech subsystem; `AudioSource` for chimes | Stand-in: logs the sentence |
| `ViewBase<T>` | Base class of every view: binds the view to one view model | None: a plain `MonoBehaviour` | Yes |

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
    [SerializeField] private float dropoutGraceSeconds = 0.25f;   // short gap between two presses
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

- Voice and dwell hold a selection for only 0.3 s, so they can never complete a hold. Turn both off on this control and give it a separate spoken path, such as a phrase followed by a `ConfirmDialog`.
- A far selection is sticky (section 2), so moving the ray off the control does not cancel a hold. The only way to cancel is to open the pinch before the time is up. Show that on the control.
- The grace time joins two presses made in quick succession. It does not ride through tracking loss, because MRTK3 will not select again until the pinch has opened. Test on the device how often tracking drops a hold, and set `holdSeconds` from that.

### VoiceCommands

MRTK3 routes speech through a keyword recognition subsystem. Its only implementation is Windows speech, so it runs on the headset and in a Windows editor. On macOS the subsystem never registers and the helper below returns null.

```csharp
using MixedReality.Toolkit;
using MixedReality.Toolkit.Subsystems;
using UnityEngine;

public class VoiceExample : MonoBehaviour
{
    private void Start()   // not Awake or OnEnable: MRTK3 may not have started the subsystem yet
    {
        IKeywordRecognitionSubsystem keywords = XRSubsystemHelpers.KeywordRecognitionSubsystem;
        if (keywords != null)
        {
            keywords.CreateOrGetEventForKeyword("confirm").AddListener(OnConfirm);
        }
    }

    private void OnConfirm() => Debug.Log("confirm");
}
```

The kit wraps this in `IVoiceCommands.Register(phrase, handler)`. A phrase registered this way is global: it works without looking at anything. A phrase set on a control fires only while the control has focus, unless **Voice Requires Focus** is off.

Phrases of the procedure feature:

| Phrase | Effect |
|---|---|
| "confirm" | Confirms the current step when it is manual or blocked |
| "repeat" | Reads the current step again |
| "show steps", "hide steps" | Opens and closes the full step list |
| "mute" | Turns routine step reading off; said again, turns it back on. Alerts are always spoken. |
| "override" | Ends an auto step whose data never matches. It always opens a `ConfirmDialog` first. |

Switching voice on:

- Tick the keyword subsystem in the MRTK profile (the default profile has it) and declare the Microphone capability. That is enough for global phrases.
- For keywords set on controls, also activate the rig's `MRTK Speech` object, which is inactive by default. It holds the `SpeechInteractor`, which serves control keywords only.
- A missed step is almost silent. The only signals are one console warning from `SpeechInteractor` when no keyword subsystem is running, and an entry in MRTK3's project validation.

When to look the subsystem up:

- MRTK3 creates its subsystems in `MRTKLifecycleManager.Awake` and starts them in its `OnEnable`, on the `MRTK XR Rig` root. The helpers return running subsystems only, and script order between objects is not fixed.
- A lookup in another object's `Awake` or `OnEnable` can therefore return null on the headset too. Kit services look subsystems up in `Start` or later.
- A null can mean "too early" as well as "not on this platform". The kit chooses the Mac stand-in by platform (`#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX`), never by a null result. A null on Windows or the headset is logged as an error.

The Mac stand-in:

- It maps each phrase to a keyboard key, so a feature can be developed and tested without speech.
- It reads keys through the Input System (`Keyboard.current`), because the project runs with Input System only.
- It uses digits and function keys, which the input simulator leaves free. Taken by the simulator: W A S D Q E, the arrow keys, Page Up, Page Down, Space, Left Shift, Left Ctrl, Right Ctrl, Left Alt, Tab, T, Y, F, G and P.

Rules for phrases:

- **Casing.** MRTK3 lower-cases the keywords set on controls. It stores a phrase passed to the subsystem as given, so `Register` lower-cases it.
- **Register once, at start-up.** Each new phrase, and each `RemoveKeyword`, rebuilds the Windows recognizer on the next frame.
- **Disposing a registration removes its listener only.** The kit never calls `RemoveKeyword`, which would also silence every control that uses the same phrase.
- **One voice path per action.** A global phrase and a control keyword with the same text share one event, and both fire. Use a control keyword or a global phrase, never both.
- **Wording.** Keep phrases short, distinct from one another, and identical to the button label ("see it, say it").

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

MRTK3 ships two follow-and-pin references. Open them before building ours:

| Prefab | Package | Solver and distance | Pin wiring |
|---|---|---|---|
| `NearMenuBase.prefab` | `uxcomponents` (`NearMenu` folder) | `RadialView`, 0.3 to 0.6 m | A Pin toggle switches the solver off and on. Grabbing the bar switches the solver off directly and leaves the toggle as it was. A menu that was following therefore still shows "not pinned" after a grab, although it no longer follows. |
| `Slate.prefab` | `uxcomponents.noncanvas`, which we do not install; read it in the MRTK3 repository | `Follow`, 0.3 to 0.9 m | A follow toggle switches the solver on and off. Grabbing the bar calls `ForceSetToggled(false)` on the toggle, so toggle and solver stay in step. |

We build our own because both are tuned for finger-press range. Wire the grab as the slate does, which is what the script below does. Copy the near menu's grab bar: `ObjectManipulator`, `ConstraintManager` with `FaceUserConstraint`, and `UGUIInputAdapterDraggable` so the bar can be dragged with the mouse in the editor.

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

Starting values for a 300 × 200 mm procedure panel at arm's length and beyond, to tune on the device:

| `Follow` setting | Value | Why |
|---|---|---|
| Min / Default / Max Distance | 1.0 / 1.25 / 1.6 m | Readable without near focus; reachable by ray |
| Max View Horizontal / Vertical Degrees | 25 / 17 | Keeps the whole panel inside the 43° × 29° view (worked out below) |
| Move Lerp Time | 0.5 to 1.0 s | Drifts back into view without snapping |

How the cone is chosen:

- The two angles are full widths, and the solver measures them to the panel's centre. With 25 / 17 the centre may sit up to 12.5° to the side and 8.5° up or down before the solver moves the panel.
- The panel's edges reach half its angular size further. At the 1.0 m minimum the panel spans 17.1° × 11.4°, so its edges reach at most 12.5 + 8.5 = 21.0° and 8.5 + 5.7 = 14.2°. The view reaches 21.5° and 14.5°. At greater distances the panel spans less and the margin grows.
- The rule for another panel: horizontal cone = 43° minus the panel's angular width at Min Distance, vertical cone = 29° minus its angular height.
- MRTK3's default cone is 30 / 20. With that or anything larger, part of this panel is off the display before the solver reacts.

Other behaviour:

- Inside the cone the panel stays fixed in the world. That is what makes it a tag-along and not head-locked.
- A solver left enabled overrides a manual move every frame. Pinning must disable the solver, as the script does.
- Stock MRTK3 dialogs and slates follow at 0.3 to 0.9 m, which is finger-press range. Override the distances for anything used by ray. For dialogs, see ConfirmDialog.

### AlertBanner

MRTK3 has no toast. Build a small canvas with `SolverHandler` (Head) and a `Follow` with a tight cone (about 8° × 5°) and equal min, default and max distance.

- To show it centred: clear `SolverHandler.AdditionalRotation` and call `Follow.Recenter()`.
- To dock it: set `AdditionalRotation` to `new Vector3(-9f, 0f, 0f)`, which pitches the tracked target up by 9° (a positive X angle pitches down). The tight cone drags the banner to the top edge.
- Give it no colliders, so it never blocks a ray or a press.
- Keep the banner's centre plus half its height under about 14°, or it leaves the view.

### ConfirmDialog

One `DialogPool` in the scene; any feature calls:

```csharp
using System;
using MixedReality.Toolkit.UX;
using UnityEngine;

public class AbortPrompt : MonoBehaviour
{
    [SerializeField] private DialogPool dialogPool;

    public void Ask(Action onAbort, Action onCancelled)
    {
        IDialog dialog = dialogPool.Get()
            .SetHeader("Abort procedure?")
            .SetBody("Progress on this step will be lost.")
            .SetPositive("Abort", _ => onAbort())
            .SetNegative("Cancel", _ => onCancelled());
        dialog.OnDismissed += args => { if (args.Choice == null) onCancelled(); };   // replaced by another dialog
        dialog.Show();
    }
}
```

- **One dialog at a time.** Only one dialog is visible across the whole app; a second `Get()` dismisses the first.
- **Dismissal calls neither button callback.** A dialog dismissed this way raises only `OnDismissed`, with `Choice == null`; `ShowAsync` returns the same. The kit's `ConfirmDialog` treats that as "cancelled", as the sample does.
- **Follow distance.** `CanvasDialog.prefab` has no `Follow`. `Dialog.Awake` adds one in code when the prefab has none, with the defaults of 0.3 / 0.7 / 0.9 m, so the stock prefab has nothing to edit. The kit uses a variant of `CanvasDialog.prefab` that carries a `Follow` with our distances (adding it also adds `SolverHandler`), assigned as the `DialogPool`'s **Dialog Prefab**.
- **Voice.** The stock dialog buttons keep the default keyword "select" with focus required, and `Dialog` does not expose its buttons. A script on the kit's variant holds references to the buttons. When a dialog is shown, it sets each visible button's `SpeechRecognitionKeyword` to the label in lower case and turns `VoiceRequiresFocus` off. These are control keywords, so the `MRTK Speech` object must be active.
- **Labels.** A dialog label must not repeat a global phrase, because the two would share one event. The dialog that follows "override" offers "Yes" and "Cancel".

### StepProgress, LiveValue, WorldLabel

- **StepProgress:** a track with a fill image whose `anchorMax.x` is `done / total`, plus a label. Display only, so no collider.
- **LiveValue:** a number, its unit, its target and a met/not-met state, for wait steps ("1432 psi, waiting for below 10").
- **WorldLabel:** a small canvas placed at a world position, with a script that turns it to face the camera each frame. Point the label's +Z away from the viewer; MRTK3's `Orbital` solver with camera facing shows canvas content from behind.

### SpeechOut

`ISpeechOut.Say(text, priority)`, `Chime(kind)` and `Stop()`. View models call them; views do not.

```csharp
using System.Threading.Tasks;
using MixedReality.Toolkit;
using MixedReality.Toolkit.Subsystems;
using UnityEngine;

public class SpeechExample : MonoBehaviour
{
    [SerializeField] private AudioSource audioSource;

    public async Task<bool> SpeakAsync(string text)   // main thread, in Start or later
    {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        Debug.Log("[speech] " + text);                // stand-in: TrySpeak must not run on macOS
        return await Task.FromResult(false);
#else
        TextToSpeechSubsystem tts = XRSubsystemHelpers.GetFirstRunningSubsystem<TextToSpeechSubsystem>();
        return tts != null && await tts.TrySpeak(text, audioSource);
#endif
    }
}
```

What `TrySpeak` does:

- It needs an `AudioSource`. It first synthesizes the audio, which it awaits, then sets `audioSource.clip` and calls `Play()`.
- It returns `Task<bool>` and creates an `AudioClip`, so it is awaited inside an async method on the main thread. `ISpeechOut.Say` returns void: it starts a private async method and logs any exception from it.
- MRTK3 does no ordering and no cancelling. Two overlapping calls can finish out of order: the one that finishes synthesizing last is the one heard, and a call still synthesizing starts to play even after `audioSource.Stop()`.
- Each call creates an audio clip that MRTK3 never frees.

What the kit adds:

- **One call at a time.** The kit runs a single `TrySpeak` and queues the rest, so sentences are heard in the order they were asked for.
- **A sequence number per request.** After the await, the kit stops the source if a newer request or a `Stop()` arrived in the meantime.
- **Priority.** An alert raises the sequence number, stops the source and goes next. Routine reading waits.
- **Clean-up.** The kit destroys the previous clip it created.
- **Chimes.** `Chime(kind)` plays a short clip with `PlayOneShot` on a second `AudioSource`, so a chime never cuts a sentence off.

On a Mac:

- The subsystem is present when ticked in the profile, but does nothing. `TrySpeak` returns false, and its first call logs an error ("The Windows Text-To-Speech subsystem is not supported on the current platform").
- An unexpected error log fails a Unity play-mode test, and rule 3 in section 7 asks for a play-mode test per part. So the kit never calls `TrySpeak` on macOS: it chooses the stand-in by platform, as in the sample, and the stand-in logs the sentence.
- The lookup rules under VoiceCommands apply here too: look the subsystem up in `Start` or later, and treat a null on Windows or the headset as an error.

### ViewBase

The base `MonoBehaviour` of every view. A feature's installer calls `Bind` once with the view model ([client-api.md](client-api.md), section 3). The view subscribes to the view model's `Changed` event in `OnEnable` and removes the subscription in `OnDisable`, so a hidden view does no work and redraws when it is shown again.

```csharp
using UnityEngine;

public abstract class ViewBase<T> : MonoBehaviour where T : class
{
    protected T ViewModel { get; private set; }

    public void Bind(T viewModel)
    {
        if (isActiveAndEnabled) Detach();
        ViewModel = viewModel;
        if (isActiveAndEnabled) Attach();
    }

    protected virtual void OnEnable() => Attach();
    protected virtual void OnDisable() => Detach();

    protected abstract void Subscribe(T viewModel);     // viewModel.Changed += Refresh;
    protected abstract void Unsubscribe(T viewModel);   // viewModel.Changed -= Refresh;
    protected abstract void Refresh();                  // redraw from ViewModel

    private void Attach() { if (ViewModel != null) { Subscribe(ViewModel); Refresh(); } }
    private void Detach() { if (ViewModel != null) Unsubscribe(ViewModel); }
}
```

## 5. Designing for gloves, low light and a small view

- **Voice first.** Every action has a phrase. Hand input is the second path, never the only one.
- **Pinch is thumb tip to index tip.** Whether the headset's own air-tap or MRTK3's distance measure decides a pinch, both depend on the hand tracker seeing those two fingertips. Whether a thick glove gives usable tracking has to be tested on the device before we rely on it.
- **Large targets and dwell.** Buttons can use `UseGazeDwell` so that holding gaze on them clicks with no hand at all.
- **Black is transparent.** The display adds light, so dark backplates nearly vanish. The stock MRTK3 backplate is dark blue; the UI team should check its brightness on the device in low light.
- **43° × 29° field of view.** Keep few things on screen and keep the ground clear.

## 6. The input simulator on a Mac

| Action | Keys |
|---|---|
| Right hand / left hand | Hold Space / hold Left Shift. To latch a hand on without holding: Y for the right hand, T for the left. |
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
3. Each part ships with a play-mode test. MRTK3's own tests simulate hands with `InputTestUtilities` and `TestHand`; ours can do the same once `Packages/manifest.json` lists the MRTK3 core and input packages and `com.unity.inputsystem` under `testables`, and the test assembly references the two test assemblies in the table of section 1.
4. Anything under an MRTK3 `Experimental` folder (scroll lists, in-scene keyboard) is used only through a kit wrapper, because MRTK3 may change it.
5. Looks are set by theme tokens and prefab variants from the UI design team, never by values typed into a kit script.
