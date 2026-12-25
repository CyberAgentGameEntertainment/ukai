# Ukai

A capture and replay framework for games made with Unity.

![](Documentation~/LogoImages/ukai_logo_fix_a_wh.svg#gh-dark-mode-only)
![](Documentation~/LogoImages/ukai_logo_fix_a_bk.svg#gh-light-mode-only)

## Overview

**Ukai** (the Japanese name for traditional cormorant fishing) is a capture and replay framework for games made with Unity.
Built into the game runtime, it captures the operations on the game at the action layer, saves and shares them, and reproduces them on another device.

Its main purpose is to make sharing bug reproduction steps and confirming fixes smooth, reducing the communication cost of debugging.
The capture data can also be used for automated tests and for analysis and editing by AI.

> [!IMPORTANT]
> Ukai fits poorly where exact timing decides the outcome, such as fighting games, racing games, and timing-dependent bugs, because it replays actions at a high level of abstraction, not device input.

## Dependencies

Required:

- Unity 2023.1 or newer
- [UI Test Helper](https://github.com/nowsprinting/test-helper.ui) package v1.5.3 or newer
- [VYaml](https://www.nuget.org/packages/VYaml/) package v1.3.0 or newer

Optional:

- [Input System](https://docs.unity3d.com/Packages/com.unity.inputsystem@latest) package v1.14.0 or newer — required for easy capture setup
- [Google.Cloud.BigQuery.V2](https://www.nuget.org/packages/Google.Cloud.BigQuery.V2) v3.11.0 or newer — required for backend feature
- [Unity Pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) v1.0.1 or newer — required for **Pipeline Commands** sample

## Features

### Capture and replay

Ukai captures tester operations at a high level of abstraction, not low-level ones such as device input, as **actions** in a YAML document file.
For example: click the "START" button, drag and drop "Card1" onto "Enemy3", or move to the front of "Treasure Chest 1".

The replay reproduces the captured actions through the `EventSystem`, the way a tester operates the game.
When the target `GameObject` takes time to appear, the replay polls and waits for it.
It also waits while another element blocks the operation or while `Interactable` is disabled, and operates the target once a tester could.
For an element in a scrollable or paginated area, it scrolls or turns the page and operates the element while it is visible on the screen.

During the replay, the action sequence is shown as icons on the right side of the screen.
Clicking an icon pauses the replay and shows the details of that action.
While the replay is paused, you can stop, resume, or step it.
When an action results in an error, the replay pauses, and you can retry or skip that action.

### Capture data format

The capture data uses YAML documents because they are easy for both humans and AI to read and write.
Because the data is meant to be edited, actions have no sequence numbers, and the order of their timestamps does not matter.

### Verify action

During a capture, you can insert a verify action, which verifies the state of the game on replay.
Verifying displayed text is supported as a built-in action.

While capturing, switch to the verify target picking mode with the **Verify** button and select a GameObject that has a text component; edit the text if necessary and capture it as the expected value.
On replay, the text component is found by its name and hierarchy path, its text is compared as the actual value, and the action results in an error if they do not match.

This feature makes the capture data usable as an automated test, beyond automating the operations.

### Callbacks

You can register capture callbacks that are called right after a capture starts and right before it stops.

The callback right after the start can, for example, write the game state into the capture data so that the replay reproduces it.

The callback right before the stop can, for example, write the camera properties at the end of the operations and take a high-resolution screenshot, so that the replay can compare it with a screenshot taken at the same angle of view.

### Custom component support

The built-in actions support click, long press, drag, swipe, toggle, text input, and field movement.
Field movement is captured on both 2D and 3D fields.
Its built-in replay requires a 3D field (XZ plane) with a NavMesh.
Any other field needs a movement replayer written for your game title.
The design is extensible, e.g., by defining custom actions specific to your game title.

On replay, the target object is searched for by name and hierarchy path, and for a button component also by text and texture.
This search is also extensible to components specific to your game title.

### Replay options

You can specify the following options for a replay.

- **Delay Mode**: Selects how the replay waits between actions: no delay (polls and waits for the GameObject to appear), delay by frame count, or delay by timestamp.
- **Fast-replay**: Replays the actions from the start of the replay up to the specified percentage at the specified speed multiplier.
  It uses `Time.timeScale`, so turn it off in the settings when your game title uses `Time.timeScale` for effects and the like.
- **Finder Timeout**: Sets the maximum time in seconds to wait for the target object.
  An action results in an error when its target object is not found within this time.
- **Log Exception**: Logs the exception, including the stack trace, when an action results in an error.
- **Verbose Log**: Outputs detailed logs during the replay.
- **Visualizer**: Shows indicators that make the operations visible during the replay: an indicator for a target that is unreachable (including the object blocking it) or not interactable, the position of pointer operations, and the destination and route of field movement.

### Backend integration (optional)

You can upload capture data to a backend, then search for it, download it, and replay it on another device.
The built-in implementation uses BigQuery.

### Pipeline command integration (optional)

By writing a thin wrapper, Ukai can receive capture data from a coding agent and replay it.

A wrapper implementation for the Unity Pipeline package is provided as a [sample](#samples).

## Installation and integration into your game project

You can leave the whole process to a coding agent, from installing Ukai and its dependencies to analyzing the code of your game title and integrating Ukai into it.

1. Install the agent skill:

```bash
gh skill install CyberAgentGameEntertainment/ukai Skills~/integrating-ukai/SKILL.md
```

2. Then run the prompt in your coding agent:

```bash
/integrating-ukai
```

> [!NOTE]
> To install and integrate Ukai by hand, see the [`integrating-ukai` skill](Skills~/integrating-ukai/SKILL.md).

## Agent Skills

The package bundles the following skills for coding agents.

- `editing-ukai-capture-data`: teaches the rules for reading and writing Ukai capture data YAML
- `integrating-ukai`: integrates Ukai into a game project
- `replaying-ukai-capture-data`: replays capture data with the `ukai replay` command of the Pipeline Commands sample

To add them to your project, select one of the following menu items.
It overwrites the files of the same name.

- **Window > Ukai > Add Agent Skills to Project > Claude Code (.claude)**
- **Window > Ukai > Add Agent Skills to Project > Codex and others (.agents)**

## Samples

Import the samples from the Package Manager window.
Each sample has a README describing its requirements and usage.

- **Anjin Extensions**: An Agent for [Anjin](https://github.com/DeNA/Anjin) that replays the capture data
- **Pipeline Commands**: The `ukai replay` command for the [com.unity.pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) package

## Troubleshooting

See the bundled [agent skills](#agent-skills):

- Player build issues: [`integrating-ukai`](Skills~/integrating-ukai/SKILL.md#2-install)
- Replay errors and warnings: [`editing-ukai-capture-data`](Skills~/editing-ukai-capture-data/references/troubleshooting.md)

## License

This software is licensed under the [MIT License](LICENSE.txt).

The Ukai logo images in [Documentation~/LogoImages/](Documentation~/LogoImages/) are © 2026 CyberAgent, Inc. and licensed under [CC BY-ND 4.0](https://creativecommons.org/licenses/by-nd/4.0/).
