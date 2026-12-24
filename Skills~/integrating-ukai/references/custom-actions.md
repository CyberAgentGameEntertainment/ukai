# Implementing a Custom Action

Covers defining a game-title action: the rules every `ReplayableAction` follows, choosing the base class, error handling, actions that follow the game state at replay, and custom verify actions.

Out of scope:

- The harness of a custom UI component — see [custom-ui-elements.md](custom-ui-elements.md)

An **action** is the unit recorded in the YAML and replayed: a class derived from `ReplayableAction` whose properties are the saved data and whose `ReplayActionAsync` is the replay.
The built-in actions (`Runtime/ReplayableActions/` in the package) are the models to copy from.

## Rules for every action

- Put `[YamlObject]` on the class and declare it `partial`.
- Provide a parameterless constructor with `[YamlConstructor]`.
- In the capture constructor, set `FrameCount = Time.frameCount` and `UnscaledTime = Time.unscaledTime`.
- Override `DelayType`, `IgnoreClipping`, and `ReplayActionAsync`; put `[YamlIgnore]` on `DelayType` and `IgnoreClipping`.
- Add the type to `config.ReplayableTypes`.
- Leave the instance unmodified after passing it to `CaptureActionAsync`: it is serialized after the preceding captures finish.
  Unless the call is awaited, create a new instance per capture.
- Keep `ReplayActionAsync` free of writes to the action's own properties: they survive into a retry.

The YAML tag is `!` plus the class name, and each key is the property name in lowerCamelCase.

`DelayType` chooses what the replay does before the action in the `DelayByFrameCount`/`DelayByTimestamp` modes:

| Value               | Meaning                                              | Use for                                      |
|---------------------|------------------------------------------------------|----------------------------------------------|
| `DelayBeforeAction` | Waits the captured gap from the previous action      | Operations                                   |
| `NoDelay`           | Runs at once                                         | Conditions, notes, waits on the game state   |

Optional overrides, each with `[YamlIgnore]` as well:

- `IconText`: the label of the action's icon during replay; the class name when `null`.
- `AlwaysFullSizeScreenshot => true`: saves this action's screenshot at full size whatever `Config.ScreenshotScalePercent` is, e.g., for visual regression testing.
  No screenshot is taken where screenshots are turned off (`takeScreenshot: false`, `Config.TakeScreenshot` off, or a scale of `0` or less).

## Level of abstraction

A custom action can capture at a higher level than a click.
In a tactics game, the two clicks "unit at (x1, y1)" and "cell at (x2, y2)" can become one action "move unit A to cell (X, Y)", which survives layout and camera changes.
The cost: a bug that depends on the low-level operations (e.g., combined with a camera operation) is no longer reproduced.
Choose by which bugs the title wants to reproduce, and ask the user when the answer is not evident.

For the opposite, capture and replay at the device level, use `InputEventTrace` and `InputEventTrace.ReplayController` of the Input System package instead of Ukai; such a replay drifts between machines.

## Choosing the base class

| Base class                   | For                                                        | Built-in examples                   |
|------------------------------|------------------------------------------------------------|-------------------------------------|
| `ReplayableAction`           | An action done within about one frame                      | `ClickAction`, `ToggleAction`       |
| `MultiFrameReplayableAction` | An action over several frames, with nothing else during it | `ClickAndHoldAction`, `SwipeAction` |
| `ParallelReplayableAction`   | An action over several frames, with others during it       | `DragAction`, `MoveAction`          |

`MultiFrameReplayableAction` adds `Duration` and `DurationFrames`; set `FrameCount` and `UnscaledTime` to the **end** of the operation.

`ParallelReplayableAction` is captured as a `Start` entry and an `End` entry:

- The base constructor numbers `ActionId`; the capture constructor sets `ActionPhase` to `Start`.
- Create the `End` entry with `CreateEndAction()` and a `Cancel` entry with `CreateCancelAction()`, never by modifying the `Start` instance.
- When the `End` entry needs its own values, add an overload taking them (as `DragAction.CreateEndAction(Vector2)` does), and override `CreateEndAction()` to throw `InvalidOperationException`.
- Replay calls `ReplayActionAsync` on the `Start` entry; read the `End` values by casting `PairedAction` to the action's own type.

## Finder and operators

`ReplayActionAsync` receives the `ReplayController`, which carries instances already configured from the replay `Config`:

- `controller.Finder` (`GameObjectFinder`): finds the target, waiting until it appears; use the instance as is.
- `controller.OperatorPool`: `Rent` an operator, and `Return` it in a `finally`.
- `controller.Logger`, `controller.Config`, `controller.GetScaledScreenPosition(capturedPosition)`.

```csharp
var clickOperator = controller.OperatorPool.Rent<UguiClickOperator>();
try
{
    await clickOperator.OperateAsync(result.GameObject, raycastResult, cancellationToken);
}
finally
{
    controller.OperatorPool.Return(clickOperator);
}
```

## Error handling

| Base class                                       | On error                                              | What the tester gets                         |
|--------------------------------------------------|-------------------------------------------------------|----------------------------------------------|
| `ReplayableAction`, `MultiFrameReplayableAction` | Throw an exception                                    | Replay pauses on the error; retry or skip    |
| `ParallelReplayableAction`                       | Call `controller.OnError(exception, this)`, not throw | Replay pauses; no retry or skip              |

- An exception thrown from a `ParallelReplayableAction` surfaces at its `End` entry, with the same pause and no retry or skip.
- With `Config.ShowActionSequenceWindow` off (automated runs), the replay stops instead of pausing.
- Pass the finder's `TimeoutException` on unwrapped (thrown, or given to `OnError`): an action captured with `AutoSkippable = true` is skipped only on that exception type.

## Actions that follow the game state at replay

The moment the game state changes differs between capture and replay (e.g., how long a cutscene runs).
A custom action reads the title's own state in `ReplayActionAsync`.

### Wait until the game state changes

The replay runs the next action only after `ReplayActionAsync` completes (parallel actions excepted).
Capture the state change itself as an action whose replay waits for the same change:

```csharp
[YamlObject]
public partial class CutSceneEndedAction : ReplayableAction
{
    public string CutSceneName { get; set; }

    [YamlIgnore]
    public override DelayType DelayType => DelayType.NoDelay; // Wait for the condition only, not for the captured gap

    [YamlIgnore]
    public override bool IgnoreClipping => false;

    [YamlConstructor]
    public CutSceneEndedAction()
    {
    }

    public CutSceneEndedAction(string cutSceneName)
    {
        CutSceneName = cutSceneName;
        FrameCount = Time.frameCount;
        UnscaledTime = Time.unscaledTime;
    }

    public override async Awaitable ReplayActionAsync(ReplayController controller,
        CancellationToken cancellationToken = default)
    {
        // CutScenePlayer is the game title's class
        await UniTask.WaitUntil(() => CutScenePlayer.IsFinished(CutSceneName), cancellationToken: cancellationToken)
            .Timeout(TimeSpan.FromSeconds(60));
    }
}
```

Capture it where the cutscene ends:

```csharp
var captureController = CaptureController.Instance;
if (captureController.IsCapturing)
{
    captureController.CaptureActionAsync(new CutSceneEndedAction(cutSceneName));
}
```

- Choose a condition that is false before the change.
  This action replays right after the action that started the cutscene, so "no cutscene is playing" would already hold before the cutscene starts.
- Bound the wait and throw when it runs out.
  `UniTask.Timeout` throws `TimeoutException`, so capturing with `AutoSkippable = true` skips the action when the bound runs out.
- In the `DelayByFrameCount`/`DelayByTimestamp` modes, the wait before the next action counts from this action's capture, so the gap between the cutscene end and the next operation replays as captured.

### Skip the operation by the game state

When the target exists but must not be operated in some state, derive from the built-in action and return without calling the base:

```csharp
[YamlObject]
public partial class EnableAutoBattleClickAction : ClickAction
{
    [YamlConstructor]
    public EnableAutoBattleClickAction()
    {
    }

    public EnableAutoBattleClickAction(Button button) : base(button)
    {
    }

    public override async Awaitable ReplayActionAsync(ReplayController controller,
        CancellationToken cancellationToken = default)
    {
        if (BattleSettings.IsAutoBattle) // BattleSettings is the game title's class
        {
            controller.Logger.LogWarning(nameof(EnableAutoBattleClickAction),
                "Not clicked because the auto battle is already enabled.");
            return;
        }

        await base.ReplayActionAsync(controller, cancellationToken);
    }
}
```

The base class's properties are saved in the derived class's YAML too.
Log the skip to `controller.Logger`, so that the replay log explains the missing click.

## Custom verify actions

During capture, the tester's **Verify** button enters a mode where a click lists the verify candidates under the pointer.
Text is built in (`VerifyTextStrategy`); add an `IVerifyStrategy` for anything else:

- `FindCandidates(Vector2 screenPosition)` returns the candidates at the clicked position, or an empty list.
  A `VerifyCandidate` holds only `Path` (shown in the expected-value dialog) and `Value` (the dialog's initial text); the candidate list shows it as `"Value" in Path`.
- `CaptureAsync(VerifyCandidate candidate, string expected, ...)` captures the verify action for the chosen candidate with the tester's `expected`.
  Create the action here, so that its timestamps are the moment the tester confirmed, not the moment of the click.

The strategy keeps the candidate-to-target mapping itself.
The game keeps running while the tester types, so the target can be destroyed by then: warn and capture nothing.

```csharp
using System.Runtime.CompilerServices; // ConditionalWeakTable
using TestHelper.UI.Extensions;        // transform.GetPath()

public class YourVerifyStrategy : IVerifyStrategy
{
    // Holds each target only while its candidate is alive
    private readonly ConditionalWeakTable<VerifyCandidate, GameObject> _targets = new();

    public IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
    {
        var candidates = new List<VerifyCandidate>();
        foreach (var target in FindTargetsAt(screenPosition)) // The game title's own search
        {
            var candidate = new VerifyCandidate(target.transform.GetPath(), ReadValue(target));
            _targets.Add(candidate, target);
            candidates.Add(candidate);
        }

        return candidates;
    }

    public async Awaitable CaptureAsync(VerifyCandidate candidate, string expected,
        CancellationToken cancellationToken = default)
    {
        if (!_targets.TryGetValue(candidate, out var target))
        {
            throw new ArgumentException("Not a candidate of this strategy.", nameof(candidate));
        }

        if (target == null)
        {
            Debug.LogWarning($"GameObject ({candidate.Path}) is destroyed.");
            return;
        }

        await CaptureController.Instance.CaptureActionAsync(new YourVerifyAction(target, expected),
            cancellationToken: cancellationToken);
    }
}
```

Register the strategy and its action:

```csharp
config.VerifyStrategies.Add(new YourVerifyStrategy());
config.ReplayableTypes.Add(typeof(YourVerifyAction));
```

`YourVerifyAction` is an ordinary custom action whose `ReplayActionAsync` finds the target and throws when the value differs from the expected one.

The candidate list shows the candidates of every registered strategy; a single candidate in total skips the list and opens the expected-value dialog.
When several channels capture at once, the `Config.VerifyStrategies` of the channel showing the `CapturingWindow` is used.

## Validation

The package's Edit Mode test `ReplayableActionTest` finds every concrete `[YamlObject]` type derived from `ReplayableAction` and checks that each serialized property round-trips through YAML.
To run it over the title's custom actions, add `jp.co.cyberagent.ukai` to `testables` in `Packages/manifest.json`.
A property of a type the test cannot make a value for fails the test with the type name.
