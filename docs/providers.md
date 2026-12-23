# Providers

Settings for each provider are listed in the [configuration reference](configuration.md).

## Comparison

| | Local | S3 | Azure | SFTP | FTP |
|---|---|---|---|---|---|
| Registration | `AddLocal()` | `AddS3()` | `AddAzureBlob()` | `AddSftp()` | `AddFtp()` |
| `GetUrlAsync` | Public address, if configured | Presigned | SAS | `null` | `null` |
| Variants without configuration | Yes | No | No | No | No |
| Reading | Streams from disk | Streams | Streams | Downloads fully first | Downloads fully first |
| Parallel operations | Yes | Yes | Yes | One at a time | One at a time |
| Health check name | `kitstack_local` | `kitstack_s3` | `kitstack_azure_blob` | `kitstack_sftp` | `kitstack_ftp` |

SFTP and FTP keep one connection and run operations one after another. They suit exchanging files with another system
better than serving many users.

## Local

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddLocal(o => o.Path = "/var/app/files");
```

Use an absolute path in production, because a relative one depends on the directory the process starts in. If you run
several servers, the path must be shared between them. Locations that lead outside the base directory are rejected.

## Amazon S3

```json
{ "Storage": { "S3": { "MainTarget": { "BucketName": "erp-files", "Region": "eu-west-1", "Prefix": "prod" } } } }
```

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddS3();
```

On AWS, leave the keys out and give the machine or container an IAM role.

**S3-compatible services** (MinIO, Cloudflare R2 and others): set `ServiceUrl` to the service's address. Set `Region`
only if the service's documentation asks for it.

**Creating buckets.** Set `EnsureBucketExists` on the targets and call this once at startup. Errors are ignored, so a
bucket that could not be created shows up later as a failed upload:

```csharp
await app.Services.EnsureS3BucketsExistAsync();
```

**Separate buckets for variants.** Set `CompressedTarget` or `ThumbnailTarget`. A target for an *additional* size can
only be set in code, with `S3ImageSizeOption`; it is ignored in configuration files:

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddS3(o =>
{
    o.ImageProcessing ??= new S3ImageProcessingOptions();
    o.ImageProcessing.AdditionalSizes.Add(new S3ImageSizeOption
    {
        SizeName = "medium", MaxWidth = 600, MaxHeight = 600,
        Target = new S3TargetOptions { BucketName = "erp-images", Region = "eu-west-1" },
    });
});
```

**Uploading straight from a browser.** `IS3PresignedUrlGenerator` creates upload URLs. Files uploaded this way skip
the upload rules, checksum, encryption and metadata store:

```csharp
Uri uploadUrl = await presigned.GeneratePreSignedUploadUrlAsync("incoming/video.mp4", TimeSpan.FromMinutes(15), "video/mp4");
```

**Your own client.** Register an `IS3ClientFactory` to control how `IAmazonS3` clients are created.

## Azure Blob Storage

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddAzureBlob();
```

The provider looks for credentials in this order:

1. A `BlobServiceClient` registered in your services. Use this for managed identity.
2. `ConnectionString`.
3. `ServiceUri`.

```csharp
builder.Services.AddSingleton(new BlobServiceClient(new Uri("https://account.blob.core.windows.net"), credential));
```

SAS URLs need either an account key or an identity that may request a user delegation key. The latter lasts seven days
at most. If the client cannot sign, `GetUrlAsync` returns `null`.

**Access tiers.** `AccessTier` sets the tier for new files. To move an existing one:

```csharp
var azure = storage.Unwrap<AzureBlobFileStorageManager>();
if (azure is not null)
    await azure.SetAccessTierAsync(entry, AccessTier.Cool, cancellationToken: ct);
```

A file in the `Archive` tier cannot be read until it is moved to another tier, which can take hours.

## SFTP

```json
{
  "Storage": {
    "Sftp": {
      "Host": "sftp.example.com",
      "Username": "uploader",
      "PrivateKeyPath": "/run/secrets/sftp_key",
      "HostKeyFingerprint": "SHA256:..."
    }
  }
}
```

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddSftp();
```

The host key fingerprint proves you are talking to the right server. This prints the fingerprints a server offers;
confirm the value with the server's owner before trusting it:

```bash
ssh-keyscan sftp.example.com | ssh-keygen -lf -
```

## FTP and FTPS

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddFtp(o => o.UseSsl = true);
```

`UseSsl` turns on explicit FTPS. Implicit FTPS is not offered. If the server supports it, prefer SFTP.

Before version 0.2, the package named `KitStack.Storage.Sftp` was really an FTP provider. If you are coming from it,
use `KitStack.Storage.Ftp` and rename the section to `Storage:Ftp`.

## Reaching the underlying provider

`Unwrap<T>()` finds a provider class behind the library's wrappers, or returns `null` if that provider is not in use.
Use it for features the common interface does not cover, as in the access tier example above.
