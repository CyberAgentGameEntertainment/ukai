# Connecting the Backend

Covers enabling upload, search, and download of capture data: injecting an `IBackend`, setting up the bundled `BigQueryBackend`, and implementing a custom backend.

The backend lets a tester upload capture data and another device download it, so that a bug's reproduction steps are shared without passing files by hand.

## Injecting

Set `Config.Backend` on the one `Config` the debug menu builds, and add the two backend dialogs to the debug menu:

```csharp
config.Backend = backend;

UiController.Instance.OpenDownloadDialogAsync(config);
UiController.Instance.OpenDeviceNameDialogAsync(config);
```

With `Backend` left `null`, capture and replay work as usual and the backend UI is hidden or disabled.

## BigQueryBackend

1. Ask the user to install the **Google.Cloud.BigQuery.V2** NuGet package (verified with 3.11.0) with NuGetForUnity; its dependencies resolve automatically.
2. Define the scripting symbol `ENABLE_CYBERAGENT_UKAI_BIGQUERY`.
   Without it the `Ukai.Backends.BigQuery` assembly is not compiled, so the project builds without the SDK.
   With `csc.rsp`, use the one directly under `Assets/`: one inside an assembly definition folder replaces it for that assembly.
   When the assembly stays uncompiled after the symbol is toggled in `csc.rsp` with the Editor open, re-save `Ukai.Backends.BigQuery.asmdef`: Unity re-evaluates `defineConstraints` only when that file changes.
3. Add the `Ukai.Backends.BigQuery` reference to the assembly definition that creates the backend.
   Guard the creating code with `#if ENABLE_CYBERAGENT_UKAI_BIGQUERY`, keeping the method signature outside the `#if`, so that callers compile either way.
4. Create the tables — see [Tables](#tables).
5. Create the backend with one of the credentials below and set it to `Config.Backend`.
6. For a player build with managed code stripping (e.g., IL2CPP), preserve the Google SDK assemblies — see [Code stripping](#code-stripping).

### Credentials

BigQuery needs an OAuth2 access token; an API key does not work.
Which credential to use is the user's decision, so ask.

> [!WARNING]\
> A service account JSON key embedded in a build can be extracted.
> Embed one only in QA builds distributed inside the company, never in a store build, and never commit it.
> Give the service account the minimum roles below.

| Way                     | Fits                                         | Code                                                                    |
|-------------------------|----------------------------------------------|-------------------------------------------------------------------------|
| Access token provider   | Mobile QA builds (recommended)               | `new BigQueryBackend(projectId: "...", accessTokenProvider: async ct => await GetTokenAsync(ct))` |
| `GoogleCredential`      | Service account key, fixed token, or Application Default Credentials in the Editor | `new BigQueryBackend("my-gcp-project", credential)`  |
| Built `BigQueryClient`  | Custom endpoint, emulator, own `ICredential` | `new BigQueryBackend(client, datasetId: "ukai")`                        |

- The token provider is called on every request; cache and refresh the token inside it.
  The scope is `https://www.googleapis.com/auth/bigquery`.
- `GoogleCredential` sources: `GoogleCredential.FromJson(json)`, `FromAccessToken(token)` (no refresh), `GetApplicationDefault()` (after `gcloud auth application-default login`).
  `FromJson(string)` is deprecated in the Google SDK (`CS0618`); its replacement `CredentialFactory.FromJson<T>` needs the credential type fixed before the call.

The principal needs `roles/bigquery.dataEditor` on the dataset and `roles/bigquery.jobUser` on the project.

### Tables

Create these three tables in the dataset (default name `ukai`).

```sql
CREATE TABLE `ukai.capture_data`
(
    device_unique_identifier STRING    NOT NULL,
    capture_date_time        TIMESTAMP NOT NULL,
    title                    STRING,
    description              STRING,
    device_model             STRING,
    operating_system         STRING,
    application_version      STRING,
    last_active_scene_name   STRING,
    action_count             INT64,
    duration                 FLOAT64,
    tags                     ARRAY<STRING>,
    capture_raw_yaml         STRING,
    screenshots_archive_uri  STRING,
    last_screenshot_uri      STRING,
    metadata_raw_yaml        STRING    NOT NULL,
    uploaded_at              TIMESTAMP NOT NULL
)
    PARTITION BY DATE(capture_date_time);

CREATE TABLE `ukai.device_names`
(
    device_unique_identifier STRING    NOT NULL,
    device_name              STRING    NOT NULL,
    updated_at               TIMESTAMP NOT NULL
);

CREATE TABLE `ukai.tag_candidates`
(
    tag           STRING    NOT NULL,
    registered_at TIMESTAMP NOT NULL
);
```

- Capture data is identified by `(device_unique_identifier, capture_date_time)`; an upload of the same pair overwrites.
- Screenshots are not uploaded; the two `*_uri` columns stay `NULL`.
- Ukai cannot delete tag candidates; delete rows of `ukai.tag_candidates` in the BigQuery console.

### Code stripping

Managed code stripping removes the types that the Google SDK populates via reflection.
Keep them with these entries in a `link.xml` under `Assets/`; Unity ignores a `link.xml` inside a UPM package.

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

## Custom backend

To use another service, implement `Ukai.Backends.IBackend`; its XML documentation comments state each method's contract.

`IBackend` is a pure transfer port: Ukai itself decides when to upload, sets the uploaded flag, rewrites the local metadata file, lays out downloaded files, and normalizes tags.
The implementation owns only authentication, retries, and the transport, under these rules:

- Make `UploadCaptureDataAsync` idempotent: uploading the same capture data again overwrites.
  A `null` `captureRawYaml` means "update the metadata only".
- Take the identifier from `metadata.CaptureConditions` (`DeviceUniqueIdentifier` and `CaptureDateTime`).
- In `SearchAsync`, evaluate the `SearchQuery` conditions with AND, and restore each `Metadata` from the stored metadata YAML with `Ukai.Datastore.MetadataYamlSerializer`.
- In `RegisterDeviceNameAsync`, attach `SystemInfo.deviceUniqueIdentifier` yourself.
