# Transfers and versions

## Transfers

`IFileTransferService` moves a file and its image variants to another [storage instance](instances.md):

```csharp
var result = await transfers.TransferAsync(entry, "archive", new FileTransferOptions { DeleteSource = true }, ct);
if (!result.Succeeded)
{
    var failed = result.Steps.First(s => s.Status == FileTransferStepStatus.Failed);
    logger.LogWarning("Transfer failed at {Step}: {Detail}", failed.Name, failed.Detail);
}
```

What it does, in order:

1. Copies the content, decrypting it and encrypting it again with the target's key.
2. Reads the copy back and compares checksums. A bad copy is deleted.
3. Updates the metadata record. The id and links stay the same.
4. Deletes the source, only if you set `DeleteSource` and everything before it worked.

Most failures are **returned in the result, not thrown**, so always check `Succeeded`. You can run a failed transfer
again: content that was already copied and verified is skipped. If only the last step, `DeleteSource`, failed, the
file has already moved. Running it again does nothing, and the old copy stays until you remove it.

The target's upload rules are not applied to transfers.

> **`StoredFileRef` values are copies and are not updated.** After a transfer they still point to the old place. Refresh
> them:

```csharp
var current = await store.FindAsync(document.File!.FileEntryId, ct);
if (current is not null)
    document.File = StoredFileRef.From(current);
```

Do this before you delete the source, or resolve files by `FileEntryId` whenever you read them.

Without a metadata store, only the entry object you passed is updated. Save its new location yourself.

## Versions

`IFileVersionService` keeps old content when a file is replaced. It needs a [metadata store](metadata.md).

```csharp
var v2 = await versions.ReplaceAsync(entry, new StorageWriteOptions
{
    FileName = "contract.pdf",
    Category = "Legal",
    EntityName = "LegalDocument",
}, newStream, new ReplaceOptions { KeepPreviousVersion = true }, ct);
```

**`KeepPreviousVersion` is off by default**, and without it the old file is deleted.

Each version is a file of its own, with its own id. The new version takes over the links and becomes the current one.
Store `v2.Id`, or a new `StoredFileRef`, on your entity.

| Task | Method |
|---|---|
| List all versions, newest first | `ListVersionsAsync(id)` |
| Bring back an old version | `RestoreVersionAsync(versionId)` |
| Delete older versions | `PurgeVersionsAsync(id, keepLatest: 3)` |

```csharp
var history = await versions.ListVersionsAsync(v2.Id, ct);
var restored = await versions.RestoreVersionAsync(history[^1].Id, ct);
var removed = await versions.PurgeVersionsAsync(restored.Id, keepLatest: 3, ct);
```

- Any id in the history works for listing and purging.
- Restoring copies the old content into a **new** version, so history is never rewritten. Update your reference to it.
- `keepLatest` counts previous versions; the current one is always kept.
- Versions do not get image variants.
- Previous versions take up space until you purge them. The orphan sweeper leaves them alone.
