# Ukai

A capture and replay framework for games made with Unity.

![](Documentation~/Images/ukai_logo_fix_a_wh.svg#gh-dark-mode-only)
![](Documentation~/Images/ukai_logo_fix_a_bk.svg#gh-light-mode-only)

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

#### Code stripping with the backend feature

When you build a player with managed code stripping (e.g., IL2CPP) and the backend
feature enabled, put a `link.xml` under your `Assets/` folder — Unity ignores
`link.xml` files inside UPM packages — to keep the types that the Google SDK
populates via reflection:

```xml
<linker>
    <!-- Required: REST request/response DTOs (Google.Apis.Bigquery.v2.Data.*) are
         populated by Newtonsoft.Json via reflection; their members are not statically
         referenced anywhere, so stripping would remove them. -->
    <assembly fullname="Google.Apis.Bigquery.v2" preserve="all" ignoreIfMissing="1"/>
    <!-- Required: OAuth2 token/credential DTOs (TokenResponse, JsonCredentialParameters,
         etc.) are also deserialized via reflection. -->
    <assembly fullname="Google.Apis.Auth" preserve="all" ignoreIfMissing="1"/>
    <!-- Insurance: these assemblies are reached by static references from
         Ukai.Backends.BigQuery and the entries above, so stripping should keep what is
         actually used. They have not been verified against an IL2CPP build; trim them
         only after testing your own build. -->
    <assembly fullname="Google.Cloud.BigQuery.V2" preserve="all" ignoreIfMissing="1"/>
    <assembly fullname="Google.Apis" preserve="all" ignoreIfMissing="1"/>
    <assembly fullname="Google.Apis.Core" preserve="all" ignoreIfMissing="1"/>
    <assembly fullname="Google.Api.Gax" preserve="all" ignoreIfMissing="1"/>
    <assembly fullname="Google.Api.Gax.Rest" preserve="all" ignoreIfMissing="1"/>
    <assembly fullname="Newtonsoft.Json" preserve="all" ignoreIfMissing="1"/>
</linker>
```

## Compatibility

Legacy YamlDotNet-format capture files are readable for backward compatibility.

## Known Issues

### Runtime errors in IL2CPP player builds with managed code stripping

Unity versions without the fix for [UUM-132447](https://issuetracker.unity3d.com/issues/ios-stripping-issue-on-xcode-26-when-use-incremental-gc-is-disabled)
(an IL2CPP code generation bug caused by C++ pointer aliasing) are affected by runtime
misbehavior in IL2CPP player builds, depending on the code layout that managed code
stripping produces (e.g., with Managed Stripping Level: High). Observed symptoms include
`NullReferenceException` thrown from `VYaml.Emitter.Utf8YamlEmitter` methods during
capture, and `await` continuations that never resume.

The fix is included in:

- Unity 2022.3.76f1 or newer
- Unity 6000.3.14f1 or newer
- Unity 6000.4.4f1 or newer
- Unity 6000.5.0a2 or newer

> [!WARNING]\
> The fix has not been backported to Unity 6000.0 and 6000.2 (as of July 2026).

When using an affected Unity version, put a `link.xml` file under your `Assets/` folder
to exclude the VYaml assembly from stripping:

```xml
<linker>
  <assembly fullname="VYaml" preserve="all"/>
</linker>
```

> [!IMPORTANT]\
> Place the `link.xml` under `Assets/`; Unity ignores `link.xml` files inside UPM packages.\
> Preserving individual types or members is not sufficient because the failure depends on
> code layout, not on which members are removed.

## License

MIT License
