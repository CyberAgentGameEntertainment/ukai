---
name: integrating-ukai
description: >-
  Integrates the Ukai capture and replay package (jp.co.cyberagent.ukai) into
  an existing Unity game project: installing the package, opening the
  capture/replay dialogs from the debug menu, adding capture calls to the
  game's UI code, and customizing for the game title. Use this skill whenever
  installing or setting up Ukai, making a button, toggle, drag, text input, or
  field movement capturable, writing the harness of a custom UI component (a
  custom ReplayableObject, GameObjectMatcher, Operator, and ReplayableAction
  for, e.g., a custom Button; a custom Paginator for a scroller, infinite
  scroll, or carousel), writing a custom ReplayableAction, connecting the
  upload/download backend, or fixing Ukai runtime errors in an IL2CPP player
  build with managed code stripping.
license: MIT
compatibility: Requires jp.co.cyberagent.ukai v1.0.0 or newer
metadata:
  author: CyberAgent, Inc.
  last-updated: "2026-12-25"
---

# Integrating Ukai into a Game Title

Covers installing Ukai into an existing Unity project, opening its dialogs from the game's debug menu, adding capture calls to the game's code, and the game-title customizations.

Out of scope:

- The capture data YAML format — see the `editing-ukai-capture-data` skill
- Replaying capture data from a coding agent — see the `replaying-ukai-capture-data` skill

## What the integration is for

Ukai is a capture and replay framework for games made with Unity.
Built into the game's runtime, it captures the player's operations at the action level ("clicked the Start button", not "pressed at (120, 90)"), saves and shares them, and reproduces them on another device.

- **Main purpose**: a tester captures the steps that led to a bug, a developer replays them, and the fix is confirmed with the same capture data.
  This removes the back-and-forth of describing reproduction steps in words.
- **Also**: automating use case tests by replaying capture data.

Judge every choice in the steps below against that purpose:

- **Capture every operation a tester can perform.**
  One operation left uncaptured makes the replay diverge from there, so the bug is not reached.
- **Record what the player perceives, not where it was.**
  A capture is replayed on another device, at another resolution, on a later build: a button found by its label still replays after the layout changes; one found by coordinates does not.
- **Record what the operation meant.**
  The capture data is read by humans and LLMs, so an operation whose meaning the name of its target does not tell gets `notes`.
- **Capture before the game processes the operation.**
  The captures worth the most end in a crash or a freeze.

Ukai fits poorly where exact timing decides the outcome (fighting and racing games, timing-dependent bugs), since it replays actions, not device input.
When the game is of that kind, tell the user before integrating.

## Conventions of the code examples

- The Ukai APIs return `Awaitable`, and the examples leave it unhandled.
  Await it, or fire and forget it, the way the project's own code handles an async call.
- An assembly definition references no other one automatically, so each step names the references its code needs.
  Add each to the assembly definition that holds that code.

## Steps

Steps 1 to 6 are the base integration; run them in order, and skip whatever the project already has.
[Additions](#additions) come after it, each on its own.

### 1. Survey the project

Find these before changing anything, because they decide every later step:

- **Installation**: which items of step 2 the project already has.
- **Debug menu**: the runtime menu the game already has, and how an item is added to it.
- **UI components**: every component type that receives player input, sorted into:
  - **the title's own**: a component the title wrote for buttons, toggles, text fields, and so on, whether or not it derives from a uGUI component.
    For each, note whether it derives from a uGUI component, and whether it has a property of its own that tells one instance from another (a label, an icon, an ID).
  - **uGUI as is**: `Button`, `Toggle`, `InputField`, `TMP_InputField`, and so on, placed in scenes without the title's own component.
- **Pageable components**: every component type that scrolls or pages the UI components above (scroll views, infinite scrolls, carousels, dialogs with pages), noting whether it is `ScrollRect`/`Scrollbar` itself, a subclass, or the title's own.
- **Field movement**: whether the player moves a character on a field.
- **`Time.timeScale`**: whether the game changes it (pause, hit stop, slow motion).

Done when each item above has an answer naming files.

### 2. Install

Do only the items the project lacks.

1. Install the **VYaml** NuGet package v1.3.0 or newer.
   The project already has it when it holds `VYaml.dll`, `VYaml.Annotations.dll`, and exactly one VYaml source generator DLL labeled `RoslynAnalyzer`, however they got there; leave them as they are.
   Otherwise install it with NuGetForUnity (**NuGet > Manage NuGet Packages**); when the project lacks [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity), install that first.
   Installing VYaml needs the Unity Editor UI, so ask the user to do it.
   Use NuGetForUnity, never UnityNuGet (`org.nuget.*` scope): Unity ignores the Define Constraints that UnityNuGet relies on to select one of VYaml's two source generators, so both run and their output conflicts.
   When `org.nuget.vyaml` is already in `Packages/manifest.json`, replace it with the NuGetForUnity one.
2. Install the Ukai package from one of these:
   - [OpenUPM](https://openupm.com/packages/jp.co.cyberagent.ukai/): the package `jp.co.cyberagent.ukai`.
     Register the scoped registry below with the scope `jp.co.cyberagent` and the scopes of the dependencies.
   - [GitHub](https://github.com/CyberAgentGameEntertainment/ukai): the git URL `https://github.com/CyberAgentGameEntertainment/ukai.git`, or a submodule at `Packages/jp.co.cyberagent.ukai`.
     Package Manager installs the dependencies of such a package only from a registry the project has, so register the scoped registry below with the scopes of the dependencies.

   The scoped registry goes in `Packages/manifest.json`; add it, or add the missing scopes to an existing `package.openupm.com` entry:
   - URL: `https://package.openupm.com`
   - Scopes of the dependencies: `com.cysharp`, `com.nowsprinting`, `jp.hadashikick.vyaml`
3. Define the scripting symbols for the player builds that use Ukai:

   - `ENABLE_CYBERAGENT_UKAI`
   - `INCLUDE_COM_NOWSPRINTING_TEST_HELPER`

   Define `ENABLE_CYBERAGENT_UKAI` in one of these places; Ukai packs its prefabs and textures into the player only when it finds the symbol there at build start:

   - Player Settings > Scripting Define Symbols
   - Build Profile > Scripting Defines (Unity 6 or newer)
   - `BuildPlayerOptions.extraScriptingDefines` in the build script
   - `-define:` in `Assets/csc.rsp`

   Defined anywhere else, the assembly compiles but opening a dialog throws for the missing assets.
   In the Editor, `UNITY_INCLUDE_TESTS` compiles both assemblies, so neither symbol is needed.
4. When the title builds IL2CPP players with managed code stripping on a Unity version without the fix for [UUM-132447](https://issuetracker.unity3d.com/issues/ios-stripping-issue-on-xcode-26-when-use-incremental-gc-is-disabled), exclude the VYaml assembly from stripping with a `link.xml` under `Assets/`; Unity ignores a `link.xml` inside a UPM package.

   ```xml
   <linker>
     <assembly fullname="VYaml" preserve="all"/>
   </linker>
   ```

   The fix is included in:

   - Unity 2022.3.76f1 or newer
   - Unity 6000.3.14f1 or newer
   - Unity 6000.4.4f1 or newer
   - Unity 6000.5.0a2 or newer

   Unity 6000.0 and 6000.2 have no backport of it (as of July 2026).

   The bug is in IL2CPP code generation (C++ pointer aliasing), and whether it surfaces depends on the code layout that stripping produces (e.g., with Managed Stripping Level: High).
   So preserve the whole assembly; preserving individual types or members leaves the layout to chance.
   The symptoms in the player are `NullReferenceException` thrown from `VYaml.Emitter.Utf8YamlEmitter` methods during capture, and `await` continuations that never resume.

A build without `ENABLE_CYBERAGENT_UKAI` contains no Ukai code or assets, though the package stays installed.
When the title makes such builds, every call site added in the later steps must compile there too: guard each with `#if ENABLE_CYBERAGENT_UKAI || UNITY_INCLUDE_TESTS`, or put the Ukai-calling code in an assembly definition with that expression as its `defineConstraints`.

After a player build, Ukai's assets can remain in `preloadedAssets` of `ProjectSettings/ProjectSettings.asset`; leave that diff uncommitted, since the next player build removes it.

Done when the package and VYaml are installed, the `link.xml` is in place where item 4 applies, and the project compiles.

### 3. Write the harnesses

A **harness** is the code of the title's own that lets Ukai handle one of the title's own UI component types.
There are two kinds, by what the component is for.

#### Components operated directly

Buttons, toggles, text fields, and other components that an action captures and replays.

Write a harness for each such component type from step 1 that has a property of its own that identifies an instance, or takes input other than the uGUI events.
A component that does neither (e.g., one that derives from `UnityEngine.UI.Button` and adds no identifying property) needs no harness: a built-in action captures it in step 4.

The harness has all four of these:

1. a custom **ReplayableObject** — what identifies the component in the capture data
2. a custom **GameObjectMatcher** — how replay finds the component from those values
3. a custom **Operator** — how replay operates the component
4. a custom **ReplayableAction** — the YAML entry that ties them together, captured in the component's handler

A built-in action finds such a component by name and hierarchy path only, and operates it as generic uGUI.
The harness gives it the same footing as a uGUI `Button`: found by what the player reads on it, and operated the way the component itself takes input.

Read [references/custom-ui-elements.md](references/custom-ui-elements.md) and follow it to the end: it covers the four types, and capturing from the component's handler.

Done when each such component type has its harness, and the component's handler captures the custom action.

#### Pageable components

Scrollers, infinite scrolls, carousels, dialogs with pages: components that hold the targets of actions, some of them out of view.

Write a harness for each such component type from step 1 other than `ScrollRect` and `Scrollbar` themselves; a subclass of `ScrollRect` counts, because Ukai picks by exact type.

The harness is one type:

1. a custom **Paginator** — how replay pages through the component until the target is in view

Without it, an action whose target is out of view at replay fails, whichever action it is: a uGUI `Button` inside the title's own scroller needs the Paginator too.

Read [references/paginators.md](references/paginators.md) and follow it.

Done when each such component type has its Paginator.

### 4. Capture the UI operations

Capture each remaining UI component type from step 1:

| The component is...                                    | Capture with                                                                                                                      |
|--------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------|
| the title's own                                        | [Capture calls](#capture-calls) with a built-in action, in the component's handler                                                |
| uGUI `Toggle`, `InputField`, or `TMP_InputField` as is | [Capture calls](#capture-calls) with `ToggleAction` or `TextInputAction`, in a small component of the title's own added beside it |
| any other uGUI component as is                         | [Easy capture](#easy-capture), which captures clicks and drags only                                                               |

Capturing in the title's own component is the intended use: one edit covers every instance, and each capture can carry `notes` and the other settings.
Easy capture is the fallback for components the title has no code for, and gives no such control, so use it only there.

The rules and settings under [Capture calls](#capture-calls) apply to the custom actions of the harnesses as well.

Done when every UI component type from step 1 is captured, by its harness or by one of the two ways here.

#### Capture calls

Call the capture API in the component's own handler, before the component's own processing.

Reference: `Ukai`.

```csharp
public override void OnPointerClick(PointerEventData eventData)
{
    var captureController = CaptureController.Instance;
    if (captureController.IsCapturing)
    {
        var action = new ClickAction(this); // this: a subclass of UnityEngine.UI.Button
        captureController.CaptureActionAsync(action);
    }

    base.OnPointerClick(eventData);
}
```

Capturing first means a click whose processing crashes the game is already in the capture data.
Awaiting the call, where the handler can, also keeps a click from being lost when the game crashes before the write finishes.
Create a new action instance for each capture, and leave it unmodified afterwards: it is serialized after the preceding captures finish.
The call completes without waiting for its screenshot, so even an awaited capture does not guarantee a screenshot of the frame before the operation.

Call the capture API from the event each action is designed for:

| Action               | Constructor takes                                                              | Event to capture from                                                                 |
|----------------------|--------------------------------------------------------------------------------|---------------------------------------------------------------------------------------|
| `ClickAction`        | `Button`, or `GameObject`                                                      | `OnPointerClick`                                                                      |
| `ClickAndHoldAction` | `Button` or `GameObject`, duration in seconds, duration in frames              | When the hold is judged complete: its `FrameCount`/`UnscaledTime` are the end time    |
| `DragAction`         | `GameObject`, begin position                                                   | `OnBeginDrag` for the start entry, `OnEndDrag` for the end entry                      |
| `SwipeAction`        | `GameObject`, begin and end positions, duration in seconds, duration in frames | When the swipe is judged complete                                                     |
| `TextInputAction`    | `GameObject` holding the input field                                           | `onEndEdit` of `InputField`/`TMP_InputField`; `onValueChanged` captures per character |
| `ToggleAction`       | `Toggle`, or `GameObject` and the changed value                                | When the value has changed (`Toggle.onValueChanged`)                                  |

- Pass a `Button` (or a subclass) to the `Button` constructor: it also records the button's text and sprite name, which replay uses to find the button.
  The `GameObject` constructors record the name and hierarchy path only.
- Capture a toggle with `ToggleAction`, not a click: replay sets the recorded on/off whatever the toggle's state at replay start.
- A drag is a **parallel action**, captured as two entries:

  ```csharp
  public void OnBeginDrag(PointerEventData eventData)
  {
      var captureController = CaptureController.Instance;
      if (captureController.IsCapturing)
      {
          _action = new DragAction(gameObject, eventData.position);
          captureController.CaptureActionAsync(_action, false); // false: no screenshot
      }
  }

  public void OnEndDrag(PointerEventData eventData)
  {
      var captureController = CaptureController.Instance;
      if (captureController.IsCapturing && _action != null)
      {
          captureController.CaptureActionAsync(_action.CreateEndAction(eventData.position));
      }
  }
  ```

  When the drag is canceled (`Esc`, dragged out of the window), capture `_action.CreateCancelAction()` instead; replay then ignores the pair.
  A drop outside the droppable area still ends at a position, so capture the end entry.

Set these at capture time where they apply:

| Situation                                                                  | Setting                                                         |
|----------------------------------------------------------------------------|-----------------------------------------------------------------|
| The click position matters                                                 | `clickPosition` argument, and what it means in `notes`          |
| The button's role changes with the game state (e.g., interaction button)   | The role in `notes`, or a `NoteAction` captured after the click |
| The target may be gone at replay (cut-in skip button, auto-closing dialog) | `new ClickAction(gameObject) { AutoSkippable = true }`          |
| The drag direction matters (on-screen stick)                               | `fixedAspectRatio: true` on `DragAction`/`SwipeAction`          |
| The replay must wait for, or depend on, the game state                     | A custom action — see [Additions](#additions)                   |

`notes` does not affect replay; it tells a human or an LLM reading the YAML what the operation meant.

#### Easy capture

Place the `PointerClickCapturer` and `PointerDragCapturer` components once in a scene; they capture every clicked `IPointerClickHandler` as a `ClickAction` and every dragged `IDragHandler` as a `DragAction`.

- It requires `com.unity.inputsystem` v1.14.0 or newer.
- It captures clicks and drags only, and its actions carry no `Notes`, `AutoSkippable`, or `fixedAspectRatio`.
- It also captures the components that already capture themselves, a second time.
  In a scene that has both kinds, give the uGUI components a small component of the title's own that makes the capture call, in place of easy capture.
- Placing the components in a scene needs no reference; naming them in code (e.g., `AddComponent`) needs `Ukai.EasyCapture`.

#### Text on screen

Verifying text needs no code: during capture, the tester's **Verify** button captures a `VerifyTextAction` for a uGUI `Text` or TextMeshPro text.
It finds the text by name and hierarchy path, so give each `Text` worth verifying a unique path.

While the tester picks a target, Ukai blocks clicks with a full-screen transparent `Image` on its own Canvas.
Clicks still reach a game Canvas whose `sortingOrder` exceeds `Config.CanvasSortingOrder`, and input read outside the EventSystem (Input System actions, `Input.GetMouseButton`).
Entering the mode throws when `EventSystem.current` is `null`.

### 5. Open the dialogs from the debug menu

Add an item per dialog to the debug menu found in step 1.
Build one `Config` in one place and pass it to every call, so that all dialogs share the same settings.

Reference: `Ukai`.

```csharp
using Ukai;

public static class UkaiDebugMenu
{
    internal static Config CreateConfig()
    {
        var config = new Config();
        // Game-title settings go here: the harnesses of step 3, UseTimeScale, CanvasSortingOrder, ...
        return config;
    }

    public static void Capture()
    {
        UiController.Instance.OpenCaptureDialogAsync(CreateConfig());
    }

    public static void Replay()
    {
        UiController.Instance.OpenReplayDialogAsync(CreateConfig());
    }

    public static void Manage()
    {
        UiController.Instance.OpenManageDialogAsync(CreateConfig());
    }
}
```

- Capture and replay see a harness only through this `Config`, so register every harness of step 3 in `CreateConfig`:
  - each custom ReplayableAction and ReplayableObject, in `ReplayableTypes`
  - each custom Paginator, in `PaginatorPool`

  A custom GameObjectMatcher and Operator need no registration: the custom ReplayableAction uses them directly.
- When step 1 found that the game changes `Time.timeScale`, set `config.UseTimeScale = false` in `CreateConfig`.
  Fast replay writes `Time.timeScale`, overwriting the value the game sets; with `false`, Ukai leaves it alone and the replay dialog hides fast replay.
- When the game has no runtime debug menu, ask the user where to put the items.
  For Editor-only use, `[MenuItem]` methods are enough.
- Ukai draws on its own Canvas with `sortingOrder` `10000`.
  When a game Canvas has a larger one, set `config.CanvasSortingOrder` above it.
  The Canvas is created once, so the value must be the same in every `Config`.

Done when each debug menu item opens its dialog in Play Mode, every harness is registered, and `UseTimeScale` is `false` where the game changes `Time.timeScale`.

### 6. Verify

1. Confirm the project compiles in the Editor, and with the symbols of each kind of player build the title makes.
2. In Play Mode, start a capture from the debug menu, operate one of each component type wired in steps 3 and 4, and stop.
3. Read the capture data with the `editing-ukai-capture-data` skill: every operation is one document, in order, with the expected tag.
4. Bring the game back to the capture's start state and replay it from the debug menu, or with the `replaying-ukai-capture-data` skill.

Items 2 and 4 need a running game; when the Editor cannot be driven from here, hand them to the user as a checklist.

Done when the replay reaches the end with every action operating the component it was captured from.

## Additions

Each row is optional and independent, and a title can start without one even where its condition holds.
After the base integration, tell the user which conditions the survey found to hold, and do the rows the user chooses; then repeat step 6 for what was added.

| Condition                                                                                                         | Read                                                         |
|-------------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------|
| A replay must wait for the game state (cutscene end), skip by the game state, or capture a higher-level operation | [references/custom-actions.md](references/custom-actions.md) |
| The tester must verify something other than text                                                                  | [references/custom-actions.md](references/custom-actions.md) |
| The player moves a character on a field                                                                           | [references/field-movement.md](references/field-movement.md) |
| The game state at the start or the end of a capture must be recorded, and restored or verified at replay           | [references/customization.md](references/customization.md)   |
| A background capture is wanted, a replay must run without the dialog, or the replay behavior or icons need changing | [references/customization.md](references/customization.md)   |
| Capture data must be uploaded, and searched and downloaded on another device                                      | [references/backend.md](references/backend.md)               |

The backend needs a Google Cloud project, or the title's own `IBackend` implementation.
