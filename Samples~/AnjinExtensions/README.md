# Anjin Extensions

Reference implementation of an Agent that playback the Ukai capture data on Anjin.

## Requirements

- Anjin v1.9.0 or later

## Usage

1. From the context menu, select **Create > Anjin > Ukai Playback Agent**, then name it to create an Agent asset
2. Select the created Agent asset, and in the Inspector window, set **Captured Yaml** to the YAML data captured with Ukai (the file must be placed under Assets)
3. Set **timeoutSeconds** if needed. Note that this is the timeout (in seconds) for waiting for a `GameObject` to appear, not the lifespan of the Agent
4. Set the Agent asset in Anjin's AutopilotSettings
   - For captures per Scene (recommended): set it in **Scene Agent Mapping**, paired with the corresponding Scene
   - For a single capture from game launch: set it in **Scene Crossing Agents**

> [!NOTE]
> Specifying a file under Assets in **Captured Yaml** is a provisional specification; the data will eventually be fetched from a backend.
> Currently, it depends on `AssetDatabase`, so it cannot run in a player build.
