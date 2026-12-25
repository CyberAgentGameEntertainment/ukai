---
name: editing-ukai-capture-data
description: >-
  Rules for reading and writing Ukai capture data: the YAML file of captured
  actions (`!ClickAction`, `!DragAction`, ...) and its sibling `.meta.yaml`
  metadata file. Use this skill whenever reading, analyzing, creating, or
  editing Ukai capture data or test data YAML,
  including hand-writing a replay scenario, and when diagnosing replay
  errors or warnings. Not for Unity asset YAML.
license: MIT
compatibility: Requires jp.co.cyberagent.ukai v1.0.0 or newer
user-invocable: false
metadata:
  author: CyberAgent, Inc.
  last-updated: "2026-12-24"
---

# Ukai Capture Data YAML

Covers where Ukai capture data lives and its on-disk format: the action YAML file and its metadata file, and the rules a hand-edited file must follow to replay.

Out of scope:

- Game-title custom actions — see [Tags](#tags)
- Unity asset YAML (`.asset`, `.prefab`, `.unity`)

For each built-in tag's keys, read [references/built-in-actions.md](references/built-in-actions.md).
When a replay fails or logs a warning, read [references/troubleshooting.md](references/troubleshooting.md) to find the YAML to fix.
Before hand-writing or editing documents, read [Latitude for hand-written data](#latitude-for-hand-written-data): most recorded values need not be exact.

## Locations

The base directory is `Application.persistentDataPath` + `/Ukai`, or the path given by the command-line argument `-ukaiBaseDirectory`.
`Application.persistentDataPath` is ([Unity Scripting API](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/application/persistentdatapath.md)):

| Platform                  | `Application.persistentDataPath`                                                                                     |
|---------------------------|----------------------------------------------------------------------------------------------------------------------|
| macOS Editor              | `~/Library/Application Support/<CompanyName>/<ProductName>`                                                          |
| macOS Player              | `~/Library/Application Support/unity.<CompanyName>.<ProductName>`, or the Editor path when that directory exists     |
| Windows Editor and Player | `%userprofile%\AppData\LocalLow\<CompanyName>\<ProductName>`                                                         |
| Linux                     | `$XDG_CONFIG_HOME/unity3d/<CompanyName>/<ProductName>` (`$XDG_CONFIG_HOME` defaults to `~/.config`)                  |

```
<base>/
├── MyDevice/                    # captured on this device
│   ├── 20261127191641029.yaml   # capture file, named by capture start time (yyyyMMddHHmmssfff)
│   ├── 20261127191641029.meta.yaml   # metadata file
│   └── 20261127191641029/       # screenshot directory
│       ├── Capture_0001.png
│       └── Capture_0002.png
└── <deviceUniqueIdentifier>/    # downloaded from another device, same layout
```

The replay dialog lists every `*.yaml` file in `MyDevice/` (or in the downloaded directories), ordered by file name descending.
A hand-written file placed there replays like a captured one.
The timestamp file name is a convention, not a requirement.

The screenshot directory shares the capture file's base name, and `screenshot` keys name files inside it.

## File structure

A capture file is a stream of YAML documents, one action per document, in replay order.

```yaml
---
!InitializeAction
frameCount: 3137
unscaledTime: 10.32745
screenshot: null
autoSkippable: false
schemaVersion: 6
activeSceneName: Home
---
!ClickAction
frameCount: 3150
unscaledTime: 10.53745
screenshot: Capture_0001.png
autoSkippable: false
clickTarget: !ReplayableButton
  name: ExecuteButton
  path: /Canvas/ExecuteButton
  text: Execute
  texture: null
clickPosition: [120, 90]
notes: null
paginator: null
```

The reader splits documents itself, byte by byte, before parsing; it recognizes only the exact bytes `---\n` at the start of a line.
So every file obeys these rules:

- Start the file with `---\n`.
  Content before the first separator, such as a `#` comment, is dropped.
- Use LF line endings.
  A CRLF file (`---\r\n`) parses as no documents.
- Put a bare `---` line only as a separator, never inside a multi-line string value.
- Put the action tag on the line after the separator, as the document's root node.

Actions carry no sequence number, so inserting or deleting a whole document needs no renumbering.

## Tags

The tag is `!` plus the class name without namespace, e.g., `!ClickAction` for `Ukai.ReplayableActions.ClickAction`.
A tag resolves only when the game registers its type for replay.
The built-in tags, always registered, are the ones in [references/built-in-actions.md](references/built-in-actions.md).
An unregistered tag throws `Unknown union tag`, and a missing tag throws `Cannot find any tag for union type`.

Any other tag (e.g., `!Precondition`, `!Postcondition`) is a game-title custom action.
Its keys and behavior are documented in the game title's own reference, such as a skill or document the title provides.
Before writing a custom action, read that reference; when none is at hand, ask the user for it, and copy the action from captured data only as-is.

Object-valued keys (`clickTarget`, `dragTarget`, `paginator`, ...) also need a tag: `!ReplayableButton`, `!ReplayableToggle`, or `!ReplayableObject`.
Write `null` for an optional object key such as `paginator`.

## Values

- Keys are lowerCamelCase property names.
  Key order within a document is free.
- A missing key reads as the type's default (`0`, `false`, `null`).
  An unknown key is skipped.
- `Vector2`/`Vector3`/`Quaternion` are flow sequences: `[x, y]`, `[x, y, z]`, `[x, y, z, w]`.
  The legacy quoted form `'[x, y]'` still reads.
- Enums are written lowerCamelCase (`start`) and read case-insensitively (`Start` also reads).
- `screenshot` is a file name relative to the screenshot directory (the YAML's base name), or `null`.

## Common keys

Every action has these keys:

| Key             | Meaning                                                                                  |
|-----------------|------------------------------------------------------------------------------------------|
| `frameCount`    | `Time.frameCount` when the action occurred                                               |
| `unscaledTime`  | `Time.unscaledTime` when the action occurred                                             |
| `screenshot`    | Screenshot file name, or `null`                                                          |
| `autoSkippable` | `true` skips the action instead of erroring when its target is not found or not operable |

For multi-frame actions (`!ClickAndHoldAction`, `!SwipeAction`) and for the `end` entry of a parallel action, `frameCount` and `unscaledTime` are the **end** of the action.

## Latitude for hand-written data

Replay reads few recorded values strictly, so a hand-written or edited file can be rough wherever this section allows.

### Timing values

`frameCount` and `unscaledTime` only pace the replay; they need not match any real frame or time.
With the `NoDelay` replay mode, they are never read, so `0` everywhere is fine.

With `DelayByFrameCount` (or `DelayByTimestamp`), each operation action and each parallel `start` entry waits for the difference between its `frameCount` (or `unscaledTime`) and the previous action's before running.

- Multi-frame actions subtract their own `durationFrames` (or `duration`) from that difference.
- A zero or negative difference means no wait, so equal or out-of-order times never fail.
- `!InitializeAction`, `!VerifyActiveSceneAction`, `!NoteAction`, the scene log actions, and parallel `end`/`cancel` entries run without waiting, yet their times still become the "previous action" for the next one.
- The "previous action" before the first document is `0`, so the first operation action waits its full `frameCount` unless an earlier document (usually `!InitializeAction`) sets a base.

To insert an action while keeping the original pacing, give it times between its neighbors.
To make the gap after an action longer or shorter, change the next action's times.

### Identifiers

A parallel pair's `actionId` is any non-negative integer that the `start` and its `end`/`cancel` share and that no other parallel action in the file uses.
Sequential or ascending numbers are not needed.

### Optional documents and keys

- `!InitializeAction` and `!VerifyActiveSceneAction` are optional.
  Without `!InitializeAction` (or with `screenWidth`/`screenHeight` of `0`), recorded coordinates replay unscaled at 1:1.
- In `!InitializeAction`, only `screenWidth`/`screenHeight` affect replay.
  The device and version keys are informational, and a `schemaVersion` mismatch only logs a warning.
- `screenshot`, `autoSkippable`, `notes`, and `paginator` can be omitted; they read as `null` or `false`.
  A `screenshot` file name need not exist.
  The detail window then shows no image.
- `clickPosition` (on `!ClickAction` and `!ClickAndHoldAction`) can be omitted or `[0, 0]`.
  Replay then clicks the target's on-screen position.
- In an object, `name`, `path`, `text`, and `texture` each constrain the match only when present, so keep just enough to single out the target (see [Target matching](#target-matching)).
- The metadata file is optional (see [Metadata file](#metadata-file)).

### What stays strict

- The document separator and tags ([File structure](#file-structure), [Tags](#tags)).
- `actionPhase` on parallel actions, and a `start` before its `end`/`cancel`.
- `duration` greater than `0` on `!SwipeAction` and on a `!DragAction` `end` entry: replay divides the distance by it to get the speed.
- `duration` on `!ClickAndHoldAction` is the hold time in seconds.
- `beginPosition` and `endPosition` on `!DragAction` and `!SwipeAction` are absolute screen coordinates, with no target-position fallback like `clickPosition`'s: `beginPosition` must lie on the target.
  Take the target's on-screen position from a capture of the same screen (with that capture's `screenWidth`/`screenHeight` in `!InitializeAction`), or ask the user for it, then offset `endPosition` from it.

## Target matching

Replay finds the target `GameObject` with test-helper.ui matchers built from the object's keys:

- `name` matches the `GameObject` name exactly.
- `path` is the scene hierarchy path, and accepts glob wildcards (`?`, `*`, `**`).
- `text` / `texture` constrain the match only when not `null`.

`clickPosition: [0, 0]` clicks the target's on-screen position instead of the recorded coordinates.
Recorded coordinates are scaled by the ratio of the replay screen size to `!InitializeAction`'s `screenWidth`/`screenHeight`.

A target inside a scroll view (its `path` passes through a `ScrollRect`'s `Viewport/Content`, or a `Scrollbar`'s view) needs `paginator`, or replay fails with "not reachable" whenever the target is scrolled out of view.
Set `paginator` to a `!ReplayableObject` naming the `GameObject` that holds the `ScrollRect` or `Scrollbar`; it is matched by `name` and `path` like a target, so `name` alone works when no other loaded `GameObject` shares it:

```yaml
paginator: !ReplayableObject
  name: Scroll View
  path: /Canvas/UguiDemo/Scroll View
```

Other pageable components (e.g., carousels) need a paginator the game title registers in `Config.PaginatorPool`.

## Built-in documents

- `!InitializeAction` comes first in captured data and records the capture conditions.
  For its `schemaVersion`, copy the value from a file captured with the same game build.
- `!VerifyActiveSceneAction` fails the replay when the active scene name differs.
- `!SceneLoadedAction` and `!SceneActivatedAction` are logs only and do nothing on replay.

## Parallel actions

`!DragAction` and `!MoveAction` are parallel actions: each operation is two documents sharing one `actionId`.

- The first has `actionPhase: start`.
  The second has `actionPhase: end`, or `actionPhase: cancel` when the operation was canceled (the pair is then not replayed).
- Other actions may sit between the pair.
  Replay starts the `start` entry's operation without waiting for it, keeps running the following actions, and at the `end` entry waits for that operation to finish.
  Reading the `start` entry also reads ahead to its `end`/`cancel`, so the operation can use end-only values.
- The `end` entry carries values known only at the end (e.g., `endPosition`) and `duration`.
- Write `actionPhase` explicitly.
  A missing key reads as `notInitialized` and throws.
- An entry without its pair is skipped with a warning, so delete or add both entries together.

## Metadata file

Each capture file `X.yaml` has a sibling metadata file `X.meta.yaml`, a Ukai file unrelated to Unity's `.meta`.
Ukai does not read a legacy `X.meta` file.
Replay needs only the capture file.
The metadata file is optional, so a hand-written scenario may omit it.
Without it, the replay dialog shows the file name without extension as the title and treats `actionCount` as `0`.
An empty metadata file reads the same way, and so does a broken one, which also logs an error.

It is a single YAML mapping with no `---` and no root tag, with these keys:

| Key                   | Meaning                                                                                        |
|-----------------------|------------------------------------------------------------------------------------------------|
| `title`               | Title shown in the replay dialog                                                               |
| `description`         | Free-text description                                                                          |
| `tags`                | List of strings for categorizing the capture, or `null`                                        |
| `captureConditions`   | The `!InitializeAction` keys, untagged                                                         |
| `lastActiveSceneName` | Active scene name at the end of the capture                                                    |
| `lastScreenshot`      | File name of the last screenshot, relative to the screenshot directory                         |
| `actionCount`         | Number of documents in the capture file; the replay dialog shows it and uses it for the fast-replay percentage |
| `duration`            | Capture duration in seconds                                                                    |
| `uploaded`            | `true` once the capture has been uploaded to the backend                                       |

Update `actionCount` when adding or deleting documents.
