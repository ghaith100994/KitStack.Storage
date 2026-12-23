# Configuration reference

All settings live under `Storage`. Every one can also be set in code, for example `AddLocal(o => o.Path = "/data")`.
Code runs after configuration, so it wins.

Keep secrets such as passwords and encryption keys out of `appsettings.json`. Use environment variables
(`Storage__MasterEncryptionKey`), user secrets or a vault.

## Shared settings

`Storage`:

| Setting | Default | Meaning |
|---|---|---|
| `Provider` | none | Only read by `IsProvider(...)` |
| `MasterEncryptionKey` | none | Base64 key. When set, new files are [encrypted](security.md#encryption-at-rest). |
| `PreviousEncryptionKeys` | empty | Old base64 keys, used only for reading |
| `Upload:MaxBytes` | `0` | Largest file in bytes; `0` means no limit |
| `Upload:AllowedContentTypes` | empty | For example `application/pdf` or `image/*`; empty allows all |
| `Upload:AllowedExtensions` | empty | For example `.pdf`; empty allows all |

A bad key or a negative `MaxBytes` stops the application at startup.

## Local

`Storage:Local`:

| Setting | Default | Meaning |
|---|---|---|
| `Path` | `Files` | Base directory. Relative paths start at the current directory. |
| `EnsureBasePathExists` | `true` | Create the directory if it is missing |
| `PublicBaseUrl` | none | Base address for `GetUrlAsync` |
| `ServeAnonymously` | `false` | Lets `UseKitStackStorage` serve files [without a login](aspnetcore.md#anonymous-static-files) |
| `ImageProcessing` | on | See [below](#image-processing) |

## S3

`Storage:S3`:

| Setting | Default | Meaning |
|---|---|---|
| `AccessKeyID`, `SecretAccessKey` | none | Set both or neither. Without them the AWS SDK finds credentials itself. |
| `PresignedUrlExpirationSeconds` | `900` | Default lifetime of URLs |
| `MainTarget` | | Where files go; see the next table |
| `ImageProcessing` | off | Also accepts `CompressedTarget` and `ThumbnailTarget` |

A target (`MainTarget`, `CompressedTarget`, `ThumbnailTarget`):

| Setting | Default | Meaning |
|---|---|---|
| `BucketName` | none | Required |
| `Region` | none | For example `eu-west-1` |
| `ServiceUrl` | none | Address of an S3-compatible service |
| `Prefix` | none | Put in front of every key |
| `EnsureBucketExists` | `false` | Create the bucket when you call `EnsureS3BucketsExistAsync` |
| `UseServerSideEncryption` | off | SSE-S3, or SSE-KMS when `KmsKeyId` is set |
| `KmsKeyId` | none | KMS key |
| `StorageClass` | bucket default | For example `STANDARD_IA` |
| `CannedAcl` | none | For example `private` |
| `AccessKeyID`, `SecretAccessKey` | shared ones | Credentials for this target only |

## Azure

`Storage:Azure`:

| Setting | Default | Meaning |
|---|---|---|
| `ConnectionString` | none | Account connection string |
| `ServiceUri` | none | Service address, optionally with a SAS token |
| `ContainerName` | none | Required; 3–63 lower-case letters, digits or single hyphens |
| `Prefix` | none | Put in front of every blob name |
| `CreateContainerIfNotExists` | `false` | Create a private container on first write |
| `AccessTier` | account default | `Hot`, `Cool`, `Cold` or `Archive` |
| `VariantAccessTier` | `AccessTier` | Tier for image variants |
| `SasUrlExpirationSeconds` | `900` | Default lifetime of URLs |
| `ImageProcessing` | off | See [below](#image-processing) |

## SFTP

`Storage:Sftp`:

| Setting | Default | Meaning |
|---|---|---|
| `Host` | none | Required |
| `Port` | `22` | |
| `Username` | none | Required |
| `Password` | none | Set this or a private key |
| `PrivateKey` | none | Key content; used before `PrivateKeyPath` |
| `PrivateKeyPath` | none | Path to a key file |
| `PrivateKeyPassphrase` | none | |
| `HostKeyFingerprint` | none | Expected server key. Required unless `AcceptAnyHostKey` is on. |
| `AcceptAnyHostKey` | `false` | Skip the server check. For testing only. |
| `RemotePath` | `Files` | Relative to the login directory; start with `/` for an absolute path |
| `EnsureRemotePathExists` | `true` | Create missing directories |
| `ConnectionTimeoutSeconds` | `30` | |
| `ImageProcessing` | off | See [below](#image-processing) |

## FTP

`Storage:Ftp`:

| Setting | Default | Meaning |
|---|---|---|
| `Host` | none | Required |
| `Port` | `21` | |
| `Username`, `Password` | none | Set both, or neither for anonymous FTP |
| `UseSsl` | `false` | Explicit FTPS. Without it, passwords and files are sent unencrypted. |
| `ValidateAnyCertificate` | `false` | Skip the certificate check. For testing only. |
| `RemotePath` | `Files` | Always relative to the login directory; a leading `/` is dropped |
| `EnsureRemotePathExists` | `true` | Create missing directories |
| `ImageProcessing` | off | See [below](#image-processing) |

## Image processing

`ImageProcessing`, inside a provider's section:

| Setting | Default |
|---|---|
| `CreateCompressed` | `true` |
| `CompressedMaxWidth`, `CompressedMaxHeight` | `1200` |
| `CreateThumbnail` | `true` |
| `ThumbnailMaxWidth`, `ThumbnailMaxHeight` | `200` |
| `JpegQuality` | `85` |
| `AdditionalSizes` | empty; a list of `SizeName`, `MaxWidth`, `MaxHeight`, `JpegQuality` (default `80`) |

```json
{
  "Storage": {
    "S3": {
      "MainTarget": { "BucketName": "files", "Region": "eu-west-1" },
      "ImageProcessing": {
        "ThumbnailMaxWidth": 300,
        "ThumbnailMaxHeight": 300,
        "AdditionalSizes": [ { "SizeName": "medium", "MaxWidth": 600, "MaxHeight": 600 } ]
      }
    }
  }
}
```

These settings only matter for [`CreateWithVariantsAsync`](files.md#image-variants).

## Other sections

| Section | Used by |
|---|---|
| `Storage:Database` | [`AddMongoStore`](metadata.md#mongodb): `ConnectionString`, `DatabaseName`, `CollectionName` |
| `Storage:OrphanSweeper` | [`AddOrphanSweeper`](metadata.md#cleaning-up-orphans): `Interval`, `MinAge`, `BatchSize`, `StorageNames` |
| `Storage:Instances:{name}` | [Named instances](instances.md#static-instances) |
| `Storage:Fake` | [In-memory provider](testing.md): `MaxFileSizeBytes`, `OperationDelayMs`, `ImageProcessing` |
| `StorageSecrets` (top level) | [Secret references](instances.md#secrets) of runtime instances |
