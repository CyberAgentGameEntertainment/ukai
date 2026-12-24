# Built-in Tags and Keys

Covers the keys of each built-in tag, beyond the common keys listed in [SKILL.md](../SKILL.md#common-keys).

Out of scope:

- Game-title custom actions — see [Tags](../SKILL.md#tags)

`?` marks a key that may be `null`.

## Actions

| Tag                        | Kind        | Keys                                                                                                                                                                               |
|----------------------------|-------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `!InitializeAction`        | single      | `schemaVersion`, `captureDateTime`, `deviceUniqueIdentifier`, `deviceName`, `deviceModel`, `operatingSystem`, `screenWidth`, `screenHeight`, `applicationVersion`, `unityVersion`, `activeSceneName` |
| `!VerifyActiveSceneAction` | single      | `activeSceneName`                                                                                                                                                                  |
| `!ClickAction`             | single      | `clickTarget` (button/object), `clickPosition` (Vector2), `notes?`, `paginator?`                                                                                                   |
| `!ClickAndHoldAction`      | multi-frame | `clickTarget` (button/object), `clickPosition` (Vector2), `notes?`, `paginator?`, `duration`, `durationFrames`                                                                     |
| `!SwipeAction`             | multi-frame | `swipeTarget` (object), `beginPosition`, `endPosition` (Vector2), `notes?`, `duration`, `durationFrames`                                                                           |
| `!DragAction`              | parallel    | `dragTarget` (object), `beginPosition`, `endPosition` (Vector2; `end` entry only, `[0, 0]` in `start`), `notes?`, `actionId`, `actionPhase`, `duration`                            |
| `!MoveAction`              | parallel    | `movingObject` (object), `position` (Vector3, world space), `actionId`, `actionPhase`, `duration`                                                                                  |
| `!TextInputAction`         | single      | `inputTarget` (object), `text`, `paginator?`                                                                                                                                       |
| `!ToggleAction`            | single      | `toggleTarget` (toggle/object), `isOn`, `paginator?`                                                                                                                               |
| `!TransformAction`         | single      | `transformTarget` (object), `position` (Vector3), `rotation` (Quaternion), `scale` (Vector3); all local                                                                            |
| `!NoteAction`              | single      | `notes`; a comment, no operation on replay                                                                                                                                         |
| `!SceneLoadedAction`       | single      | `sceneName`, `scenePath`, `loadSceneMode` (string); log only                                                                                                                       |
| `!SceneActivatedAction`    | single      | `sceneName`, `scenePath`; log only                                                                                                                                                 |

`captureDateTime` is an ISO 8601 date-time with offset, e.g., `2026-01-10T18:49:07.3969940+09:00`.
`loadSceneMode` is `Single` or `Additive`.
`duration` is in seconds, and `durationFrames` in frames.
`notes` on operation actions is free text for humans and is ignored on replay.
`paginator` is the scroll view or carousel the target sits on, used to page until the target appears; see [Target matching](../SKILL.md#target-matching) for when and how to set it.

## Objects

| Tag                 | Keys                                                         | Matched as                     |
|---------------------|--------------------------------------------------------------|--------------------------------|
| `!ReplayableButton` | `name`, `path`, `text?` (child label), `texture?` (sprite name) | `Button` component             |
| `!ReplayableToggle` | `name`, `path`, `text?` (child label)                        | `Toggle` component             |
| `!ReplayableObject` | `name`, `path`                                               | any `GameObject` (by component) |

"button/object" in the action table means `!ReplayableButton` or `!ReplayableObject`.
"toggle/object" means `!ReplayableToggle` or `!ReplayableObject`.
