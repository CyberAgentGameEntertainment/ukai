---
name: replaying-ukai-capture-data
description: >-
  Replays Ukai capture data in the running Unity Editor or Player with the
  `ukai replay` pipeline command. Use this skill whenever replaying a capture data YAML or a
  hand-written replay scenario to reproduce or verify game behavior, and when
  a `ukai replay` run fails.
license: MIT
compatibility: Requires jp.co.cyberagent.ukai v1.0.0 or newer with PipelineCommands sample, and com.unity.pipeline v1.0.1 or newer
metadata:
  author: CyberAgent, Inc.
  last-updated: "2026-12-24"
---

# Replaying Ukai Capture Data

Pipes a capture data YAML into `unity command ukai replay`, which replays it in the running game (Editor in Play Mode, or Player) as it stands and exits when the replay ends.

## Prerequisites

1. Load the `editing-ukai-capture-data` skill: every YAML you read, write, or fix here follows its rules.
   When it is not installed, tell the user to install the `editing-ukai-capture-data` skill shipped with the Ukai package, and stop.
2. Load the `unity-pipeline` skill, and confirm the Editor or Player answers with `unity status --until-ready`.
3. Run `unity command ukai`, and confirm it lists `replay`.
   When it does not, tell the user to import the **Pipeline Commands** sample of the Ukai package from the Package Manager window, and stop.

## Steps

1. **Prepare the YAML file.**
   Use the capture data file the user gives, or write the scenario to a file in the scratchpad directory.
   Done when the file exists and satisfies `editing-ukai-capture-data`.
2. **Replay.**

   ```bash
   unity command ukai replay < path/to/scenario.yaml
   ```

   Options of `ukai replay`:

   - `--delay-mode`: `NoDelay` (default). Pass `DelayByFrameCount` or `DelayByTimestamp` only when the user asks for one; `NoDelay` is enough because each action polls for its target `GameObject` to appear.
   - `--find-timeout`: seconds to wait for each target `GameObject` (default `10`, minimum `0.01`).

   Option of the pipeline, whose default `ukai replay` raises:

   - `--timeout`: seconds for the whole replay (default `600`, raised from the pipeline's `60`); raise it when the replay takes longer.

   Done when the command exits.
3. **Read the exit code.**

   | Exit | Meaning | What to do |
   |------|---------|------------|
   | `0` | Every action replayed. | Report success. |
   | `2` | Bad arguments or empty standard input; nothing replayed. | Fix the command line or the input redirection, and retry. |
   | `6` | Not in Play Mode, or an action failed. | For "Not in Play Mode", tell the user. Otherwise follow the error with `editing-ukai-capture-data`'s troubleshooting, fix the YAML, and ask the user to bring the game back to the start state before redoing step 2. |
   | `14` | `--timeout` ran out mid-replay. | Raise `--timeout`, and ask the user to bring the game back to the start state before redoing step 2. |
   | other | The CLI or the connection to the Editor or Player failed. | Follow the `unity-pipeline` skill. |

   Done when the exit code is `0`, or the user has the error and the action that failed.
