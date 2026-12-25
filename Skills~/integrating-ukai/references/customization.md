# Customizing Capture and Replay

Covers the `Config` settings and extension points a game title uses beyond the defaults: capture callbacks, background capture, replay without the dialog, replay behavior, and icons.

Out of scope:

- Custom actions — see [custom-actions.md](custom-actions.md)
- The backend — see [backend.md](backend.md)

Set everything on the one `Config` the debug menu builds, so that every dialog gets the same settings.

## Dialog defaults and custom properties

```csharp
config.ScreenshotScalePercent = 50;
config.HideCapturingWindowInScreenshot = false;
```

A value the tester saved in a dialog earlier takes precedence over these.

`CustomProperties` adds a game-title item to the replay dialog; the types are `bool` and `string`:

```csharp
config.CustomProperties.Add("Custom bool prop", (typeof(bool), false)); // label, (type, default value)
```

The dialog writes the tester's input back at replay start; an action reads it from `controller.Config.CustomProperties`.

## Capture start/stop callbacks

The callbacks are hooks that run the title's code right after a capture starts and right before it stops.
Recording is one use; the callback is ordinary code, so it can also change the game at capture time.

| Callback                                 | Called                                         |
|------------------------------------------|------------------------------------------------|
| `ICaptureStartCallbacks.AfterStartAsync` | Right after the capture conditions are written |
| `ICaptureStopCallbacks.BeforeStopAsync`  | Right before the capture stops                 |

A callback reaches the replay through a custom action that it captures.
The action lands at the start or the end of the capture data, and replay runs its `ReplayActionAsync` at that same point.
So one pair, a callback and its action, gives the title code that runs at both capture and replay:

| Point             | At capture: the callback                                                  | At replay: `ReplayActionAsync` of the captured action                         |
|-------------------|---------------------------------------------------------------------------|-------------------------------------------------------------------------------|
| Start of the data | Record the pre-state, or bring the game into a known state and record it  | Restore the recorded state, or verify that the game is in it before going on  |
| End of the data   | Record the post-state; align the camera for the last screenshot           | Verify that the game reached the recorded state; align the camera likewise    |

- **Restore** makes a replay start from the state the capture started from, e.g., set the seed of the pseudo-random number generator, place the player character, grant the items.
- **Verify** makes a replay judge itself: compare the recorded value with the game's at replay and throw on a difference.
  The replay then pauses on the error, or stops when it runs without the action sequence window, as an automated test does.
  A pre-state verified this way tells early that the replay was started from the wrong state; a post-state verified this way is the expected result of a use case test.
- A callback that captures nothing still runs at capture, with no counterpart at replay.

The built-in `VerifyActiveSceneAction` is the model: the class is both the start callback and the action; the callback captures an instance holding the active scene name, and at replay the action throws when the active scene differs.

Implement the interface, and register the instance once, e.g., where the debug menu is set up:

```csharp
CaptureController.Instance.RegisterStartCallbacks(new MyPreconditionCallbacks());
CaptureController.Instance.RegisterStopCallbacks(new MyPostconditionCallbacks());
```

- Callbacks run in ascending `CallbackOrder`, then in registration order; `VerifyActiveSceneAction` is `10000`.
- Each is called per channel with the channel number.
  Capture inside a callback with the overload taking it: `CaptureActionAsync(action, channel, takeScreenshot, cancellationToken)`.
- Add the captured action's type to `config.ReplayableTypes`; for writing the action, see [custom-actions.md](custom-actions.md).

What the state consists of depends on the game; typical candidates:

- player character position and rotation, status (HP, level, status effects)
- enemy positions and status
- items, equipment, money
- quest and story progress flags
- user ID, when the bug depends on specific user data
- in-game time, when day/night or weather depends on it
- the seed of the game's pseudo-random number generator

Ask the user which of these the title's bugs depend on, and for each whether replay restores it or verifies it, rather than handling all.

## Background capture (multiple channels)

`CaptureController` can capture on several channels at once, each to its own file.
A channel that runs from game start keeps the operations up to a crash, since each action is written as it is captured:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
public static void StartBackgroundCapture()
{
    var config = UkaiDebugMenu.CreateConfig(); // The Config the debug menu builds
    config.FilePath = Path.Join(Application.temporaryCachePath, "background.yaml");
    config.TakeScreenshot = false;
    config.ShowCapturingWindow = false; // Also hides the stop button
    config.Channel = 1;                 // The dialogs use channel 0
    CaptureController.Instance.StartCaptureAsync(config);
}
```

Build every channel's `Config` with the method that builds the debug menu's, so that all channels have the same `ReplayableTypes` and `PaginatorPool` registrations:

- Each captured action is written to every capturing channel, and a channel whose `ReplayableTypes` lacks the type throws, which can lose the action on the other channels too.
- All channels use the pool of the lowest-numbered capturing channel.

Stop the channel with `await CaptureController.Instance.StopCaptureAsync(1)` before a replay: `StartReplayAsync` throws while any channel is capturing.

## Replay without the dialog

For automated tests:

```csharp
var config = new Config
{
    FilePath = Path.GetFullPath("Assets/Tests/Yaml/Test1.yaml"),
    ShowActionSequenceWindow = false, // A failed action then stops the replay instead of pausing for retry/skip
};
await ReplayController.Instance.StartReplayAsync(config, cancellationToken);
```

## Replay behavior

| Need                                                              | Setting                                                                                   |
|-------------------------------------------------------------------|-------------------------------------------------------------------------------------------|
| The game changes `Time.timeScale` (pause, hit stop, slow motion)  | `UseTimeScale = false`: Ukai leaves `Time.timeScale` alone; fast replay is disabled       |
| Send replay logs elsewhere                                        | `Logger` (default `Debug.unityLogger`); used by actions, the finder, and operators        |
| Decide where on a `GameObject` to raycast                         | `FinderGetScreenPoint`                                                                    |
| Decide whether a component is interactable                        | `FinderIsInteractable`                                                                    |
| Find targets in a custom pageable component                       | A custom Paginator — see [paginators.md](paginators.md)                                   |
| Take screenshots at each operator's operation                     | `ScreenshotOptions`                                                                       |
| Replace the debug visualizers                                     | `UguiVisualizer`, `MovementVisualizer`; shown only with the dialog's Visualizer on        |
| Wait longer for targets to appear                                 | `TimeoutSeconds` (default `10`)                                                           |

With `UseTimeScale = false`, the `DelayByTimestamp` mode waits the captured gaps in unscaled time.

## Custom action icons

`Config.GetCustomIcon` returns the icon shown for an action during replay:

```csharp
config.GetCustomIcon = (actionClassName, iconText) =>
    actionClassName == nameof(MyButtonClickAction) ? Object.Instantiate(myIconPrefab) : null;
```

- The first key is the action's class name; the second is the action's `IconText` (usually the target's name), `null` when empty.
- Return an instantiated `GameObject`, a new one per call, or `null` for the default icon.
- Return the same kind of result (an icon, or `null`) for the same pair of keys every time: instances are pooled per pair, and a `null` is remembered.
