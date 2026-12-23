# Storing and reading files

Everything here is on `IFileStorageManager`, which you inject. It behaves the same for every provider, except where a
difference is noted. The full comparison is on the [providers](providers.md#comparison) page.

## Creating files

From a form upload:

```csharp
var entry = await storage.CreateAsync<Invoice>(formFile, "Billing", ct);
```

From any stream, for example in a background job. The stream is read to the end and not disposed:

```csharp
var entry = await storage.CreateAsync<Invoice>(pdfStream, "report.pdf", "application/pdf", "Billing", ct);
```

With full control, using `StorageWriteOptions`:

```csharp
var entry = await storage.CreateAsync(new StorageWriteOptions
{
    FileName = "contract.pdf",
    Category = "HRM",
    Folder = "hrm/employees/documents",
    Policy = new UploadPolicy { MaxBytes = 2_000_000 },
    Metadata = new Dictionary<string, string> { ["UploadedBy"] = "import-job" },
    Link = new StorageEntityLink { EntityName = "Employee", EntityId = employeeId.ToString() },
}, stream, ct);
```

| Option | Meaning |
|---|---|
| `FileName` | Required. Its extension is used to detect the content type. |
| `Category` | Module or area. Required unless `Folder` is set. |
| `EntityName` | Second folder level. Required unless `Folder` is set. The generic overloads use the type name. |
| `Folder` | Replaces the generated folder. Must be relative; `.` and `..` are rejected. |
| `DeclaredContentType` | What the uploader claimed. Recorded in metadata, never trusted. |
| `Policy` | Extra upload rules for this call. They can only be stricter than the configured ones. |
| `Metadata` | Your own key/value pairs, copied to the entry. |
| `Link` | Records which entity uses the file. |

### What happens to an upload

1. The name, category and folder are checked and cleaned. Letters (including non-Latin ones), digits, `-`, `_` and `.`
   are kept; anything else becomes `-`.
2. The extension and size are checked against the [upload rules](security.md#upload-rules).
3. The content type is [detected from the bytes](security.md#content-type-detection) and checked too.
4. A SHA-256 checksum is computed, and the content is encrypted if a key is configured.
5. The provider writes the file.

Uploads under 4 MB are buffered in memory and larger ones in a temporary file, so the server needs temp space for
large uploads.

### Where the file goes

Without `Folder`, the location is:

```text
{category}/{entity name}/{Images or Others}/{id}-{file name}{extension}
```

The id makes every name unique, so uploading the same file name twice never overwrites anything.

## The file entry

`CreateAsync` returns an `IFileEntry`. The properties you will use most:

| Property | Meaning |
|---|---|
| `Id` | A time-ordered GUID |
| `FileLocation` | Where the provider stored it. **Save this** if you have no metadata store. |
| `FileName` | Name to show to users |
| `ContentType` | Detected type, or `application/octet-stream` |
| `Size`, `Checksum` | Size in bytes and SHA-256 (lower-case hex) of the original content, before encryption |
| `Encrypted` | Whether the stored bytes are encrypted |
| `StorageName` | Storage instance that holds the file |
| `Metadata` | Your values, plus keys the library writes (see `FileEntryMetadataKeys`) |

### Keeping a reference on your own entity

`StoredFileRef` holds what is needed to find a file again, in one value you can put on an entity:

```csharp
document.File = StoredFileRef.From(entry);

await using var content = await storage.OpenReadAsync(document.File, ct);
```

The [EF Core package](metadata.md#file-references-on-entities) maps it to columns and keeps links up to date.

## Reading files

```csharp
if (await storage.ExistsAsync(entry, ct))
{
    await using var content = await storage.OpenReadAsync(entry, ct);
    await content.CopyToAsync(output, ct);
}
```

- Dispose the stream. On S3 and Azure it holds a network connection.
- Encrypted files are decrypted for you.
- The stream may not support seeking. S3 and Azure streams of unencrypted files do not.
- A missing file throws `StorageNotFoundException`.

## Direct URLs

```csharp
Uri? url = await storage.GetUrlAsync(entry, TimeSpan.FromMinutes(10), ct);
```

S3 returns a presigned URL and Azure a SAS URL, both valid for the given time. Local returns a permanent address under
`PublicBaseUrl` if you set it, and ignores the lifetime.

The result is `null` when no direct URL is possible: for SFTP and FTP, and for **every encrypted
file**, because the URL would return encrypted bytes. Serve those through
[your application](aspnetcore.md) instead. Always handle `null`.

## Replacing files

There are three ways. Choose by what should happen to the old content:

| Method | Location | Old content |
|---|---|---|
| `ReplaceAsync` | New | Deleted, after the new file is stored |
| `OverwriteAsync` | Unchanged | Overwritten |
| `IFileVersionService.ReplaceAsync` | New | Can be kept as a [previous version](transfers-and-versions.md#versions) |

```csharp
var updated = await storage.ReplaceAsync<Invoice>(entry, newStream, "v2.pdf", null, "Billing", ct);
```

```csharp
await storage.OverwriteAsync(entry, restoredStream, ct);
```

`ReplaceAsync` returns a new entry with a new id, so update your references. `OverwriteAsync` updates the size,
checksum and content type on the entry you pass. It checks size and content type again, but does not regenerate
image variants.

## Deleting files

```csharp
await storage.DeleteAsync(entry, ct);
```

This also deletes the image variants listed in the entry's metadata. Deleting a file that is already gone is not an
error. Passing a `StoredFileRef` deletes only the original, because a reference does not know about variants.

## Image variants

`CreateWithVariantsAsync` stores the original and generates smaller JPEG copies. Plain `CreateAsync` never does.

```csharp
var (original, variants) = await storage.CreateWithVariantsAsync<Product>(formFile, "Catalog", ct);
var thumbnail = variants.FirstOrDefault(v => v.VariantType == "thumbnail");
```

| Variant type | Folder | Default limit |
|---|---|---|
| `compressed` | `compressed/` | 1200 × 1200 |
| `thumbnail` | `thumbnails/` | 200 × 200 |
| your size name | `{size name}/` | none; set by you |

- Images are scaled down to fit and keep their proportions. They are never enlarged.
- `.jpg`, `.png`, `.gif`, `.bmp`, `.webp` and `.tiff` are supported. Other files are stored without variants.
- If an image cannot be decoded, the original is still stored and variants are skipped.
- The locations are also saved in the original's metadata as `CompressedPath`, `ThumbnailPath` and `Variants`.

**Variants are on by default for Local only.** For S3, Azure, SFTP and FTP, add an `ImageProcessing` section to the
provider's settings, even an almost empty one. See [image settings](configuration.md#image-processing).

## Attaching to an entity

If an entity implements `IFileAttachable`, this overload also calls its `AddFileAttachment` and links the file:

```csharp
var entry = await storage.CreateAsync(order, formFile, "Sales", ct);
```

The entity needs an `Id` (or `{TypeName}Id`) that is already set. The link's entity name is the **category**
(`Sales` here), not the type name. Use that value when you look files up by entity, or use
`StorageWriteOptions.Link` to choose the name yourself.
