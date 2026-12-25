# Ukai

A capture and replay framework for games made with Unity.

![](Documentation~/LogoImages/ukai_logo_fix_a_wh.svg#gh-dark-mode-only)
![](Documentation~/LogoImages/ukai_logo_fix_a_bk.svg#gh-light-mode-only)

## Agent Skills

The package bundles the following skills for coding agents.

- `integrating-ukai`: integrates Ukai into a game project
- `editing-ukai-capture-data`: teaches the rules for reading and writing Ukai capture data YAML
- `replaying-ukai-capture-data`: replays capture data with the `ukai replay` command of the Pipeline Commands sample

To add them to your project, select one of the following menu items. It overwrites the files of the same name.

- **Window > Ukai > Add Agent Skills to Project > Claude Code (.claude)**
- **Window > Ukai > Add Agent Skills to Project > Codex and others (.agents)**

## Samples

Import the samples from the Package Manager window. Each sample has a README describing its requirements and usage.

- **Anjin Extensions**: An Agent for [Anjin](https://github.com/DeNA/Anjin) that replays the capture data
- **Pipeline Commands**: The `ukai replay` command for the [com.unity.pipeline](https://docs.unity3d.com/Packages/com.unity.pipeline@latest) package

## Dependencies

### Runtime Environment

- Unity 2023.1 or newer

### Required NuGet Packages

- [VYaml](https://www.nuget.org/packages/VYaml/) v1.3.0 or newer

### Optional NuGet Packages

- [Google.Cloud.BigQuery.V2](https://www.nuget.org/packages/Google.Cloud.BigQuery.V2) v3.11.0 or newer — required for backend feature
- [Google.Cloud.Storage.V1](https://www.nuget.org/packages/Google.Cloud.Storage.V1) v4.14.0 or newer — required for backend feature

## Troubleshooting

See the bundled [agent skills](#agent-skills):

- Player build issues: `integrating-ukai`
- Replay errors and warnings: `editing-ukai-capture-data`

## License

This software is licensed under the [MIT License](LICENSE.txt).

The Ukai logo images in [Documentation~/LogoImages/](Documentation~/LogoImages/) are © 2026 CyberAgent, Inc. and licensed under [CC BY-ND 4.0](https://creativecommons.org/licenses/by-nd/4.0/).
