# Troubleshooting

## Exceptions

All of these derive from `StorageException`. Errors from a provider's own SDK, such as `AmazonS3Exception`, are usually
passed through unchanged.

| Exception | Meaning | What to do |
|---|---|---|
| `StorageValidationException` | The upload broke a rule, or a name, category or folder is invalid | Show the message to the user; answer 400 |
| `StorageNotFoundException` | The file is not in the storage | Check the location and the instance |
| `StorageConfigurationException` | A setting is wrong, or a key is missing | Fix the configuration |
| `StorageInstanceNotFoundException` | No instance has that name | Check the name, or the runtime source |
| `StorageInstanceValidationException` | An instance's settings are invalid | See its `Errors` |

`OptionsValidationException` at startup means that the settings of an unnamed provider are invalid.

## Common problems

### "Add a storage provider ... before enabling file entry tracking"

Call `AddLocal()` or another provider before `AddEntityFrameworkCoreStore`, `AddMongoStore` or `AddInMemoryStore`.

### "Cannot consume scoped service 'IFileStorageManager' from singleton"

A metadata store makes `IFileStorageManager` scoped. In a singleton, inject `IFileStorageManagerProvider` and call
`Get("default")`.

### "Category is required"

Pass a category that is not empty, or use `StorageWriteOptions` with a `Folder`.

### "Content type 'application/octet-stream' is not allowed"

The bytes do not match the extension, or the format is unknown. See
[content-type detection](security.md#content-type-detection). Do not allow `application/octet-stream` as a fix, because
that lets disguised files through.

### GetUrlAsync returns null

The file is encrypted, the provider has no URLs (SFTP, FTP), `PublicBaseUrl` is not set (Local), or the client cannot
sign URLs (Azure). See [direct URLs](files.md#direct-urls).

### No thumbnails are created

Call `CreateWithVariantsAsync`, not `CreateAsync`. For every provider except Local, also add an
[`ImageProcessing`](configuration.md#image-processing) section.

### "File was encrypted with a key that is not configured"

Add the old key to `PreviousEncryptionKeys`.

### Files disappear after a while

The [orphan sweeper](metadata.md#cleaning-up-orphans) removed files that had no link. Link every file you keep.

### Files are not found after a transfer

A `StoredFileRef` still points to the old place. [Refresh it](transfers-and-versions.md#transfers).

### Edits to a runtime instance have no effect

Make sure that `Version` changes with every edit, and call `Invalidate(name)` to apply one immediately.

### Downloads answer 401 or 404

The endpoint requires a login. With a metadata store, it also answers 404 for files the store does not know, such as
those uploaded before the store was added.

### ListByEntityAsync returns nothing

The entity name must match the one in the link. `CreateAsync(entity, ...)` links under the category; EF Core references
link under the class name.

### Release build of this repository fails with a Six Labors license error

This affects building KitStack.Storage from source, not applications that install the packages. ImageSharp 4 checks for a
license key in Release builds; Debug builds only warn. Get a key from Six Labors and set the environment variable
`SIXLABORS_LICENSE_KEY` before building.

An application that references `SixLabors.ImageSharp` directly gets the same check, and passes its key in the MSBuild
property `SixLaborsLicenseKey`.
