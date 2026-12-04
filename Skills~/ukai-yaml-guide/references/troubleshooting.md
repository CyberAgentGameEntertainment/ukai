# Troubleshooting Replay Errors

Covers the exceptions and warnings a replay raises, and which part of the capture data YAML to inspect for each.

Out of scope:

- Errors in game-title custom actions — see the game title's own reference ([Tags](../SKILL.md#tags))

`Config.Xxx` below names a setting in the game's Ukai configuration, which the game's developers set; when a fix needs one changed, report it to the user.

## Locating the failing action

A failed action logs a warning that carries the action's YAML, re-serialized:

```
Not completed action: <exception message>
<YAML of the action>
```

Parallel actions log `Not completed parallel action:` instead, and `autoSkippable: true` actions log `Auto-skipped action:` or `Auto-skipped parallel action:`.
Find the document in the file by its `frameCount` and target keys.
The re-serialized YAML shows every key with its parsed value, so a key that read as `null` or `0` there was missing or misspelled in the file.

With `Config.ShowActionSequenceWindow` (on by default), the replay pauses on the error:

- A sequential action enters `PausedOnError`, and the window offers retry (run the action again) and skip (go on to the next action).
  An edit to the YAML file takes effect only in a new replay, because the whole file is read into memory when the replay starts.
- A parallel action enters `Paused` instead; it cannot be retried or skipped.

Without it, as in the `ukai replay` pipeline command, any action's error stops the replay.

## Load errors

The reader deserializes documents ahead of replay, so a load error can name a document a few entries past the action currently replaying.
A load error stops the replay.

| Message                                                                                       | Look at                                                                                  |
|-----------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------|
| `Unknown union tag: !Xxx`                                                                      | Tag typo; for a custom action tag spelled right, the game does not register it (`Config.ReplayableTypes`) |
| `Cannot find any tag for union type.`                                                          | A document or an object value (`clickTarget`, ...) without its `!` tag                   |
| `Cannot parse 'xxx' as enum 'ParallelActionPhase'. Valid values: ...`                          | `actionPhase` spelling (`start`, `end`, `cancel`)                                        |
| `Cannot parse '...' as Vector2: expected 2 float elements in '[x, y]' format.` (also Vector3, Quaternion) | Element count of a vector key                                                  |
| `ArgumentOutOfRangeException` naming `ActionPhase`, `Invalid value in ParallelActionPhase enum.` | `actionPhase` missing on a parallel action                                            |
| Other `YamlSerializerException` / parser errors                                               | YAML syntax: indentation, an unquoted value starting with `:` `#` `[` `{` `*` `&` `!`    |

A file that replays nothing without any error usually has CRLF line endings or no leading `---` (see [File structure](../SKILL.md#file-structure)).

## Pairing warnings

| Message                                                    | Look at                                                                       |
|------------------------------------------------------------|-------------------------------------------------------------------------------|
| `End action without matching Start. name: Xxx id: N`        | The `start` entry with `actionId: N` is missing, or comes after this `end`    |
| `Start action without matching End. name: Xxx id: N`        | The `end`/`cancel` entry with `actionId: N` is missing                        |
| `Must be paired with an End entry of type Xxx, but was Yyy.` | Two different parallel action types share `actionId: N`                       |

Unpaired entries are skipped and the replay continues.

## Action errors

| Message                                                    | Action                         | Look at                                                                                     |
|------------------------------------------------------------|--------------------------------|---------------------------------------------------------------------------------------------|
| `Active scene mismatch: expected X, but was Y.`             | `!VerifyActiveSceneAction`     | The preceding actions did not reach scene `X`; or `activeSceneName` is wrong                |
| `Not supported type` (`ArgumentException`)                  | Click, ClickAndHold, Toggle    | Target tag not allowed for the action (e.g., `!ReplayableToggle` in `clickTarget`), or the target is `null` |
| `NullReferenceException`                                    | Drag, Swipe, Move, TextInput, Transform | The target object key is missing or `null`                                           |
| `Xxx does not have a NavMeshAgent component. Cannot replay MoveAction.` | `!MoveAction`      | The game's movement replayer setup, not the YAML; report it to the user                     |
| `Destination request failed. src: ..., dest: ...` / `Path calculation failed. ...` | `!MoveAction` | `position` of the `end` entry is off the NavMesh or unreachable                            |

Schema mismatch (`Schema version mismatch: expected N, but got M.`) is only a warning; look for keys renamed between the two versions if later actions fail.

## Finder errors

Every action locates its target with the test-helper.ui `GameObjectFinder`, which polls for `Config.TimeoutSeconds` (10 by default; `--find-timeout` of `ukai replay`).
The `(...)` in each message lists the matcher conditions, which are the target object's keys from the YAML.

### `TimeoutException`: not found

```
GameObject (type=UnityEngine.UI.Button, name=StartButton, path=/Canvas/StartButton) is not found.
```

No `GameObject` matched every listed condition before the timeout.

- Compare `name` (exact), `path` (glob), `text`, and `texture` with the scene.
  Drop or loosen a key that changes between runs, such as `text` with a count in it, or a `path` segment with `(Clone)`; use `*` or `**` in `path`.
- The target may never appear because an earlier action did not take the game to that screen.
  Check the preceding actions, and add a `!VerifyActiveSceneAction` before the action to confirm the scene.
- A target in a scroll view or carousel needs `paginator` set to that view.
- A target that may legitimately be absent (a dialog that closes on its own) can take `autoSkippable: true`.

### `TimeoutException`: not reachable

```
GameObject (name=CloseButton) is found, but not reachable.
```

The target exists but a raycast from the camera to its pivot does not hit it: it is off-screen or covered by another object.
A partially hidden uGUI target is retried at up to 4 more visible points.

- A target in a scroll view may be scrolled out of view; set `paginator` (see [Target matching](../SKILL.md#target-matching)).
- An earlier action may have left a dialog or overlay open that covers the target.
- The target may still be animating into view; increase the gap before the action (see [Timing values](../SKILL.md#timing-values)) and replay with a delay mode.
- With `Config.Verbose` on, the finder logs why:
  - `Not reachable to CloseButton(-2278), position=(515,-32). Raycast is not hit.` means off-screen.
  - `Not reachable to BehindButton(-2324), position=(320,240). Raycast hit other objects: [BlockScreen, FrontButton]` names the covering objects.

### `TimeoutException`: not interactable

```
GameObject (name=Button) is found, but not interactable.
```

The target exists but its component is inactive or disabled, or its `Selectable.interactable` is off.
An earlier action that should enable it (a toggle, a text input) failed or is missing.

### `MultipleGameObjectsMatchingException`

```
Multiple GameObjects matching the condition (name=Button) were found.
```

The target keys are too loose.
Add `path` (or a more specific glob), `text`, or `texture` until only one object matches.

### Visual debugging

`Config.Visualiser` turns on test-helper.ui's `DefaultDebugVisualizer`: a red eye icon with a slash marks "not reachable", a red hand icon with a slash marks "not interactable", and operations show a ripple at the operated position.
