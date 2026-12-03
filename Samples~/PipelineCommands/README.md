# Pipeline Commands

The `ukai replay` command for the [com.unity.pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) package, which lets a coding agent replay the Ukai capture data.

## Requirements

- com.unity.pipeline v1.0.1 or later

## Usage

1. Enter Play Mode on the Scene where the capture started
2. Pipe the captured YAML to the command:

    ```bash
    unity command ukai replay --delay-mode DelayByFrameCount --find-timeout 10 < captured.yaml
    ```

Options:

- `--delay-mode`: How to wait between actions: `NoDelay` (default), `DelayByFrameCount`, or `DelayByTimestamp`
- `--find-timeout`: Timeout in seconds for finding each target `GameObject` (default: 10)
- `--timeout`: Timeout in seconds for the whole command (default: 600)

The command exits with a non-zero code when it is not in Play Mode, when standard input is empty, or when an action fails.
The YAML is written to a new file under `Application.temporaryCachePath`/Ukai and kept after replay; run with `--log-level info` to see its path.
