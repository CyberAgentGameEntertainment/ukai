# Writing the Harness of a Custom UI Component

Covers the harness of a game title's own UI component: the four types that make the component capturable and replayable when a built-in action is not enough.
They are a custom ReplayableObject, a custom GameObjectMatcher, a custom Operator, and a custom ReplayableAction.
A built-in action is not enough when the component has a property of its own that identifies an instance (a label, an icon, an ID), or takes input other than the uGUI events.

Out of scope:

- The harness of a pageable component (a Paginator) — see [paginators.md](paginators.md)
- Custom actions unrelated to a UI element — see [custom-actions.md](custom-actions.md)

Write all four for each such component type.
The examples use a custom button `MyButton` with a `Label` property; rename and adapt each to the element.

| Type                     | Example                 | Role                                                                              |
|--------------------------|-------------------------|-----------------------------------------------------------------------------------|
| Custom ReplayableObject  | `ReplayableMyButton`    | Holds what identifies the element; written into the capture data                  |
| Custom GameObjectMatcher | `MyButtonMatcher`       | Finds the element at replay from the ReplayableObject's values                    |
| Custom Operator          | `MyButtonClickOperator` | Operates the found element at replay                                              |
| Custom ReplayableAction  | `MyButtonClickAction`   | The YAML entry: builds the object at capture, runs matcher and operator at replay |

The assembly definition holding these needs the `Ukai`, `UniTask`, and `TestHelper.UI` references; `UniTask` is the return type of the operator interfaces.

## 1. Custom ReplayableObject

A `[YamlObject]` `partial struct` implementing `IReplayableObject`.
Besides `Name` and `Path`, record the properties a player identifies the element by (label, icon name, an ID the title assigns), so that replay still finds it after the hierarchy changes.
Record values that are stable between capture and replay; leave out per-run values such as instance IDs.

```csharp
#nullable enable

using TestHelper.UI.Extensions; // transform.GetPath()
using Ukai.ReplayableActions.Objects;
using VYaml.Annotations;

[YamlObject]
public partial struct ReplayableMyButton : IReplayableObject
{
    public string Name { get; set; }
    public string Path { get; set; }
    public string? Label { get; set; }

    // Used when deserializing from YAML
    [YamlConstructor]
    public ReplayableMyButton(string name, string path, string? label)
    {
        Name = name;
        Path = path;
        Label = label;
    }

    // Used when capturing
    public ReplayableMyButton(MyButton src)
    {
        Name = src.gameObject.name;
        Path = src.transform.GetPath();
        Label = src.Label;
    }
}
```

The YAML tag is `!` plus the type name, and each key is the property name in lowerCamelCase.

## 2. Custom GameObjectMatcher

An `IGameObjectMatcher` of test-helper.ui that matches on the ReplayableObject's values.
A `null` value must not constrain the match, so that hand-written capture data can omit keys.

```csharp
#nullable enable

using System;
using TestHelper.UI.Extensions; // transform.MatchPath()
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;

public class MyButtonMatcher : IGameObjectMatcher
{
    private readonly string? _name;
    private readonly string? _path;
    private readonly string? _label;

    public MyButtonMatcher(string? name = null, string? path = null, string? label = null)
    {
        _name = name;
        _path = path;
        _label = label;
    }

    // The finder collects candidates by this component type before calling IsMatch
    public Type ComponentType => typeof(MyButton);

    public bool IsMatch(GameObject gameObject)
    {
        if (!gameObject.TryGetComponent<MyButton>(out var button))
        {
            return false;
        }

        if (_name != null && gameObject.name != _name)
        {
            return false;
        }

        if (_path != null && !gameObject.transform.MatchPath(_path)) // glob: ?, *, **
        {
            return false;
        }

        return _label == null || button.Label == _label;
    }

    // Shown in the error when no GameObject matches
    public override string ToString() => $"type={ComponentType}, name={_name}, path={_path}, label={_label}";
}
```

When the element has the same structure as a uGUI `Button` (a `Text`/`TMP_Text` in its children, an `Image` with a sprite on itself), the built-in matcher with the element's type serves as the GameObjectMatcher: `new ButtonMatcher(componentType: typeof(MyButton), name: ..., path: ..., text: ..., texture: ...)`.

## 3. Custom Operator

An implementation of the test-helper.ui operator interface for the kind of operation: `IClickOperator`, `IClickAndHoldOperator`, `IToggleOperator`, `ITextInputOperator`, `IDragAndDropOperator`, `ISwipeOperator`, and so on (`TestHelper.UI.Operators`).
`OperateAsync` reproduces the player's input on the element through the same path the real input takes, so that replay exercises the element's own handling.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI;
using TestHelper.UI.Operators;
using TestHelper.UI.Visualizers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Scripting;

public class MyButtonClickOperator : IClickOperator
{
    public ILogger Logger { private get; set; }
    public ScreenshotOptions ScreenshotOptions { private get; set; }
    public IVisualizer Visualizer { private get; set; }

    // The pool creates the instance by reflection; [Preserve] keeps the constructor in a stripped player build.
    // The pool passes the logger, screenshot options, and visualizer of the replay Config.
    [Preserve]
    public MyButtonClickOperator(ILogger logger = null, ScreenshotOptions screenshotOptions = null,
        IVisualizer visualizer = null)
    {
        Logger = logger ?? Debug.unityLogger;
        ScreenshotOptions = screenshotOptions;
        Visualizer = visualizer;
    }

    public bool CanOperate(GameObject gameObject)
    {
        return gameObject != null && gameObject.TryGetComponent<MyButton>(out _);
    }

    public async UniTask OperateAsync(GameObject gameObject, RaycastResult raycastResult = default,
        CancellationToken cancellationToken = default)
    {
        Visualizer?.ShowPointerOperationEffect(raycastResult.screenPosition);
        Logger.Log($"{nameof(MyButtonClickOperator)} operates {gameObject.name}");

        // Reproduce the input the way MyButton receives it.
        // This example sends the uGUI pointer events; replace it when the element takes input another way.
        var eventData = new PointerEventData(EventSystem.current)
        {
            position = raycastResult.screenPosition,
            button = PointerEventData.InputButton.Left,
            pointerCurrentRaycast = raycastResult,
            pointerPressRaycast = raycastResult,
        };
        ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerDownHandler);
        await UniTask.NextFrame(cancellationToken);
        ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerClickHandler);
    }
}
```

- Keep exactly one public constructor whose parameters all have default values; the pool cannot choose between several.
- The replay's pool needs no registration: `controller.OperatorPool.Rent<MyButtonClickOperator>()` creates the instance on first use.
- For a full model of a pointer operator (logging with screenshots, pointer enter/exit), read `UguiClickOperator` in the test-helper.ui package (`Runtime/Operators/`).
- The same operator also serves the title's monkey tests and UI tests built on test-helper.ui.

## 4. Custom ReplayableAction

Derive from the built-in action of the same operation (`ClickAction` here), so that the YAML keeps the built-in keys (`clickTarget`, `clickPosition`, `notes`, `paginator`) and the base constructor records the pageable parent.
The capture constructor replaces `ClickTarget` with the custom ReplayableObject; `ReplayActionAsync` finds the element with the matcher and operates it with the operator.

```csharp
#nullable enable

using System;
using System.Threading;
using Ukai;
using Ukai.Extensions; // FindWithPaginatorAsync()
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;
using VYaml.Annotations;

[YamlObject]
public partial class MyButtonClickAction : ClickAction
{
    [YamlConstructor]
    public MyButtonClickAction()
    {
    }

    public MyButtonClickAction(MyButton button, Vector2 clickPosition = default, string? notes = null)
        : base(button.gameObject, clickPosition, notes)
    {
        ClickTarget = new ReplayableMyButton(button);
    }

    [YamlIgnore]
    public override string? IconText =>
        ClickTarget is ReplayableMyButton button && !string.IsNullOrEmpty(button.Label)
            ? button.Label
            : ClickTarget.Name;

    public override async Awaitable ReplayActionAsync(ReplayController controller,
        CancellationToken cancellationToken = default)
    {
        if (ClickTarget is not ReplayableMyButton target)
        {
            throw new ArgumentException("Not supported type", nameof(ClickTarget));
        }

        var matcher = new MyButtonMatcher(target.Name, target.Path, target.Label);

        // Waits until the element appears, paging through the recorded pageable parent when there is one;
        // throws TimeoutException, which AutoSkippable relies on
        var (result, paginated) = await controller.Config.PaginatorPool.FindWithPaginatorAsync(Paginator,
            controller.Finder, matcher, cancellationToken: cancellationToken);

        // After paging, the recorded ClickPosition no longer points at the element
        var raycastResult = !paginated && ClickPosition != default
            ? new RaycastResult { screenPosition = controller.GetScaledScreenPosition(ClickPosition) }
            : result.RaycastResult;

        var @operator = controller.OperatorPool.Rent<MyButtonClickOperator>();
        try
        {
            await @operator.OperateAsync(result.GameObject, raycastResult, cancellationToken);
        }
        finally
        {
            controller.OperatorPool.Return(@operator);
        }
    }
}
```

Let the finder's `TimeoutException` propagate unwrapped: an action captured with `AutoSkippable = true` is skipped only on that exception type.

For the rules every action follows (constructors, attributes, mutation, error handling), see [custom-actions.md](custom-actions.md).

## 5. Register and capture

Add both serialized types to the one `Config` the debug menu builds; when the debug menu is not written yet, do it then:

```csharp
config.ReplayableTypes.Add(typeof(MyButtonClickAction));
config.ReplayableTypes.Add(typeof(ReplayableMyButton));
```

Replay resolves a YAML tag only to a registered type; an unregistered one throws `Unknown union tag`.
The matcher and the operator are not serialized, so they are not registered.

Capture from the element's own handler, before its own processing:

```csharp
public void OnPointerClick(PointerEventData eventData)
{
    var captureController = CaptureController.Instance;
    if (captureController.IsCapturing)
    {
        captureController.CaptureActionAsync(new MyButtonClickAction(this));
    }

    // MyButton's own click processing
}
```

Easy capture (`PointerClickCapturer`) captures the same click as a built-in `ClickAction`; in a scene that uses it, the click would be captured twice, so keep custom elements out of such scenes or drop easy capture there.

## When the element differs further from uGUI

| The element...                                                                 | Do this                                                                                                   |
|--------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------|
| has its own disabled state, apart from `Selectable.interactable`               | Set `config.FinderIsInteractable` to a function that also reads that state; the finder then waits for it  |
| is hit at a point other than its pivot                                         | Set `config.FinderGetScreenPoint`                                                                         |
| sits in a pageable component other than `ScrollRect`/`Scrollbar` themselves    | Write its Paginator — see [paginators.md](paginators.md)                                                  |

With the default strategy, an element is interactable when it is an enabled `Selectable` with `interactable` on, an `EventTrigger` with a trigger, or a component implementing an `IEventSystemHandler` interface.

An action that does not derive from a built-in one records the pageable parent itself, in its capture constructor, with the pool the built-in actions use:

```csharp
// using Ukai.Extensions;
Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(button.gameObject);
```

Declare the property as `public IReplayableObject? Paginator { get; set; }`, and pass it to `FindWithPaginatorAsync` at replay as above.

## Other element kinds

A harness has the same four types for every kind of element; derive the action from the built-in action of the same operation and implement the operator interface of that operation.

| Element          | Derive the action from | Operator interface      | Capture from                     |
|------------------|------------------------|-------------------------|----------------------------------|
| Button           | `ClickAction`          | `IClickOperator`        | The click handler                |
| Hold button      | `ClickAndHoldAction`   | `IClickAndHoldOperator` | When the hold is judged complete |
| Toggle, checkbox | `ToggleAction`         | `IToggleOperator`       | When the value has changed       |
| Text field       | `TextInputAction`      | `ITextInputOperator`    | When the edit ends               |

For a custom toggle, chain the capture constructor to `ToggleAction(GameObject, bool)`, passing the changed value, then replace `ToggleTarget`.

`TextInputAction(GameObject)` reads the text from an `InputField` or `TMP_InputField` and throws without one.
For a custom text field, chain the capture constructor to the parameterless base constructor and set every property yourself: `InputTarget`, `Text`, `Paginator` (as above), `FrameCount = Time.frameCount`, and `UnscaledTime = Time.unscaledTime`.

When no built-in action fits the operation, derive from `ReplayableAction` and declare the target property as `IReplayableObject` — see [custom-actions.md](custom-actions.md).
