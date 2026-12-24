# Capturing and Replaying Field Movement

Covers the components that capture a character's position on a field and move the character at replay.

Capture records the `Transform.position` of a `GameObject`, so it works in 2D and 3D.
The built-in replayers move with a `NavMeshAgent`: they require a 3D field (XZ plane) with a NavMesh.
For any other field, implement a subclass of `MovementReplayer` (`MoveToAsync`) in the game title.

## Capture: MovementCapturer

Attach `MovementCapturer` to the player character.
While capturing, it records `MoveAction` (a parallel action) pairs:

- a start entry when the character has moved more than `MovedThreshold` (default `0.1`) from the last captured position
- an end entry `CaptureIntervalSeconds` (default `5`) after the start, at the position then
- an end entry when the component is disabled

Replay moves to the end entry's `position` over its `duration`.

Capture the position explicitly at these moments, because the character may have moved since the last entry:

| Moment                                                       | How                                                                                         |
|--------------------------------------------------------------|---------------------------------------------------------------------------------------------|
| Before capturing another operation (interaction, jump button) | `movementCapturer.CapturePosition()` just before that operation's capture call              |
| At capture stop                                              | `CapturePosition()` in `ICaptureStopCallbacks.BeforeStopAsync` — see [customization.md](customization.md) |

For an interaction button whose behavior depends on what is nearby (talk, open a chest), record the behavior in the click's `notes`.

### Camera

Capture the camera angle once, at capture stop, in `ICaptureStopCallbacks.BeforeStopAsync`, so that the last screenshot is taken from the same angle at replay.
To capture each camera operation instead, capture at the on-screen stick's `OnEndDrag` or `OnPointerUp`.
Either way, capture the `Transform` of the `Camera` (or of its parent rig):

```csharp
var controller = CaptureController.Instance;
if (controller.IsCapturing)
{
    controller.CaptureActionAsync(new TransformAction(camera.transform));
}
```

In `BeforeStopAsync`, use the overload taking the callback's `channel` instead, so that only the stopping channel gets the entry:

```csharp
await CaptureController.Instance.CaptureActionAsync(new TransformAction(camera.transform), channel);
```

## Replay: MovementReplayer

Use exactly one `MovementReplayer` per scene.

### NavMeshMovementReplayer

Attach it to the player character; it moves that `GameObject` with the character's own `NavMeshAgent`.
It waits for the `movingObject` of the capture data to appear, but moves the `GameObject` it is attached to.
It uses the agent's parameters, except `speed`, which it overrides during the move and restores afterwards.
When the character does not stop at the destination, enable the agent's `autoBraking` or raise its `stoppingDistance`.

| Parameter                   | Default | Meaning                                                                             |
|-----------------------------|--------:|-------------------------------------------------------------------------------------|
| `StoppingDistanceTolerance` |       0 | Added to the agent's `stoppingDistance` to judge arrival; for small-scale fields    |
| `MaxSpeed`                  |      10 | Upper bound of the speed computed from distance and duration; the lower bound is the agent's own `speed` |

### OnScreenStickMovementReplayer

Attach it to the on-screen stick; it drags the stick to move the character, so replay goes through the game's own input handling.
It is designed for `UnityEngine.InputSystem.OnScreen.OnScreenStick`, and works with any draggable control implementing `IDragHandler`.
It steers toward a `Rabbit`, a hidden `NavMeshAgent` that runs ahead to the destination.

| Parameter                | Default | Meaning                                                                                         |
|--------------------------|--------:|-------------------------------------------------------------------------------------------------|
| `MovementRange`          |      50 | Drag radius; match the stick's own value, above all when drag distance changes the speed        |
| `StoppingDistance`       |     0.5 | Distance from the destination at which the character counts as arrived                          |
| `SlowdownDistance`       |       2 | Distance to the Rabbit under which the drag shortens to slow down                               |
| `RabbitMaxSpeed`         |      10 | Upper bound of the Rabbit's speed                                                               |
| `StuckDetectionInterval` |       1 | Seconds (unscaled) between stuck checks                                                         |
| `StuckDetermineDistance` |     0.1 | Moving less than this within the interval respawns the Rabbit                                   |
| `Camera`                 |         | The camera that decides the drag direction, when it is not `Camera.main`                        |

Settable from code:

- `ReferenceNavMeshAgent`: the agent whose parameters the Rabbit copies; set it when the player character has no `NavMeshAgent`.
  Unset, the Rabbit copies from the player character's agent, or keeps the `NavMeshAgent` defaults when there is none.
  A `Rabbit` already in the scene is used as is, with no copy.
- `GetScreenPoint`: returns the screen position where the drag starts; the stick's pivot by default.
