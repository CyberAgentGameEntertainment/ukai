# Pipeline Commands

The `ukai replay` command for the [com.unity.pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) package, which lets a coding agent replay the Ukai capture data.

## Requirements

- [Unity Pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) v1.0.1 or newer - required for **Pipeline Commands** sample

## Usage

Enter Play Mode on the Scene where the capture started, then run the command yourself or let a coding agent run it.

### Run the command

Pipe the captured YAML to the command:

```bash
unity command ukai replay < path/to/scenario.yaml
```

Options of `ukai replay`:

- `--delay-mode`: How to wait between actions: `NoDelay` (default), `DelayByFrameCount`, or `DelayByTimestamp`; `NoDelay` is enough because each action polls for its target `GameObject` to appear
- `--find-timeout`: Seconds to wait for each target `GameObject` (default: `10`)

Option of the pipeline, whose default `ukai replay` raises:

- `--timeout`: Seconds for the whole replay (default: `600`, raised from the pipeline's `60`); raise it when the replay takes longer

The command exits with a non-zero code when it is not in Play Mode, when standard input is empty, or when an action fails.
The YAML is written to a new file under `Application.temporaryCachePath`/Ukai and kept after replay; run with `--log-level info` to see its path.

### Ask a coding agent

Copy the following skill directories to the skills directory of your coding agent, either in the user scope or in the project scope:

- Packages/jp.co.cyberagent.ukai/Skills~/replaying-ukai-capture-data/
- Packages/jp.co.cyberagent.ukai/Skills~/editing-ukai-capture-data/

Then ask the agent with a prompt like:

```
/replaying-ukai-capture-data Do the following in order:
1. Click "uGUI demo"
2. Drag "Draggable" from (652, 268) to (642, 268) on a 1920x1080 screen
3. Click "Button10"
4. Click "Back"
```

```
/replaying-ukai-capture-data Replace "Button10" with "Button30" in path/to/scenario.yaml and run it
```
