# Upload rules and encryption

## Upload rules

```json
{
  "Storage": {
    "Upload": {
      "MaxBytes": 26214400,
      "AllowedContentTypes": [ "image/*", "application/pdf" ],
      "AllowedExtensions": [ ".jpg", ".png", ".pdf" ]
    }
  }
}
```

A file must pass every rule you set. An empty list allows everything. A file that breaks a rule throws
`StorageValidationException` before anything is written to the storage.

For stricter limits on one endpoint, set `StorageWriteOptions.Policy`. A file must then satisfy both sets of rules, and
the smaller size limit wins, so a call can never loosen the configured rules. Limits per storage are covered under
[named instances](instances.md#static-instances).

ASP.NET Core and your web server have their own request size limits. Raise those too if you accept large files.

## Content-type detection

The content type an uploader sends is easy to fake, so the library ignores it and looks at the file's first bytes:

- If they match a known format, that format is used, whatever the extension says.
- If the extension belongs to a format with a signature, such as `.jpg` or `.pdf`, but the bytes do not match, the type is
  `application/octet-stream`. HTML renamed to `photo.jpg` is therefore not treated as an image.
- Text formats such as `.csv`, `.json` or `.html` have no signature. They are recognised by extension, provided the
  first bytes look like text.
- Unknown extensions become `application/octet-stream`.

The declared type is kept in `Metadata["DeclaredContentType"]` for reference.

This recognises formats; it does not find malware. Office files are identified as ZIP plus extension, and only the
start of a file is examined. Use a virus scanner if you need one.

## Encryption at rest

Generate a key and store it in a secret store:

```bash
openssl rand -base64 32
```

Provide it as `Storage:MasterEncryptionKey`, for example through the environment variable
`Storage__MasterEncryptionKey`. From then on, every new file and variant is encrypted with AES-256-GCM before it leaves
your application, using a separate derived key per file. Reading decrypts it and detects tampering.

> **If you lose the key, the files cannot be recovered.** Back it up separately from the files.

What to expect:

- Files stored before you added the key stay unencrypted and readable. To encrypt one,
  [rewrite it](#rewriting-a-file-with-the-current-key).
- `GetUrlAsync` returns `null` for encrypted files. Serve them through [the endpoint](aspnetcore.md).
- An encrypted file is fully decrypted, in memory or in a temporary file, before you receive the stream. That
  temporary file holds the original content, so protect the server's temp directory.
- File names, sizes, locations and metadata are not encrypted.

This is independent of S3 or Azure server-side encryption, where the cloud provider can read the files.

### Rotating the key

1. Generate a new key.
2. Move the current key to `PreviousEncryptionKeys` and set the new one as `MasterEncryptionKey`.
3. Restart. New files use the new key; older files are still read with the old one.

```json
{
  "Storage": {
    "MasterEncryptionKey": "<new key>",
    "PreviousEncryptionKeys": [ "<old key>" ]
  }
}
```

Existing files are not re-encrypted. Before you remove an old key, rewrite each file that uses it, as shown next.

### Rewriting a file with the current key

Read the whole file and close it before you overwrite it. The Local provider cannot overwrite a file that is still open:

```csharp
using var copy = new MemoryStream();
await using (var content = await storage.OpenReadAsync(entry, ct))
    await content.CopyToAsync(copy, ct);

copy.Position = 0;
await storage.OverwriteAsync(entry, copy, ct);
```

Use a temporary file instead of a `MemoryStream` for large files. Image variants are separate entries, so rewrite them
as well. Without a metadata store, save the entry again, because its `Encrypted` value may have changed.

### Turning encryption off

Move the key to `PreviousEncryptionKeys` and leave `MasterEncryptionKey` empty. New files are stored unencrypted and
existing ones stay readable.

### Using your own encryption

Register an `IFileContentEncryptor` as a singleton to replace the built-in one. It applies to the `default` instance
only; [named and runtime instances](instances.md) always use the built-in encryption with their configured key.

## Checklist for user uploads

- Set `MaxBytes` and `AllowedContentTypes`.
- Serve files with `MapKitStackStorageFiles` and an `Authorize` rule, not as static files.
- Leave `ServeAnonymously`, `AcceptAnyHostKey` and `ValidateAnyCertificate` off.
- Keep keys and passwords out of source control.
