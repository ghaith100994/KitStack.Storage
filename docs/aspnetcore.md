# Serving files from ASP.NET Core

`KitStack.Storage.AspNetCore` maps a download endpoint that works with every provider and decrypts encrypted files.

```csharp
app.UseAuthentication();
app.UseAuthorization();

app.MapKitStackStorageFiles("/files", o =>
{
    o.Authorize = (http, file) => ValueTask.FromResult(http.User.IsInRole("Archive"));
});
```

| Address | Serves |
|---|---|
| `GET /files/{id}` | A file by id. Needs a [metadata store](metadata.md). |
| `GET /files/{location}` | A file by its `FileLocation` |
| `GET /files/{location}?storage={name}` | The same, from a [named instance](instances.md) |

Map it once per application. The routes have fixed names, and duplicates cause an error.

## Who can download

By default any signed-in user can download any file. Narrow that down with:

- **A policy for the whole endpoint**: `app.MapKitStackStorageFiles("/files").RequireAuthorization("CanReadFiles")`.
- **A rule per file**: the `Authorize` callback. Return `false` to answer 403.

With a metadata store, only recorded files that are not deleted are served, and the callback receives the full entry
with its category and links. Without a store, the callback only knows the location and name, and **any file in the
storage can be requested by location**. That includes every named instance, through `?storage=`.

`.AllowAnonymous()` turns off the login requirement.

## What is sent

- Images, audio, video, PDF and plain text open in the browser. Everything else, including HTML and SVG, is sent as a
  download, so an uploaded page cannot run scripts on your site.
- `X-Content-Type-Options: nosniff` and a sandboxing `Content-Security-Policy` are always set.
- `Cache-Control` is `private, max-age=300`. Change it with `o.CacheControl`.
- `ETag` is sent when the checksum is known, which requires a metadata store.
- Range requests (seeking in a video, resuming a download) work when the content is seekable. That is the case for Local,
  SFTP, FTP and encrypted files. Unencrypted files on S3 and Azure are always sent whole; for large media,
  redirect to `GetUrlAsync` instead.
- Missing files and invalid locations answer 404.

## In your own endpoints

```csharp
app.MapGet("/contracts/{id:guid}", async (Guid id, IFileEntryStore store, IFileStorageManagerProvider instances, CancellationToken ct) =>
{
    var entry = await store.FindAsync(id, ct);
    if (entry is null || entry.IsDeleted)
        return Results.NotFound();

    if (await instances.Get(entry).GetUrlAsync(entry, TimeSpan.FromMinutes(5), ct) is { } url)
        return Results.Redirect(url.ToString());

    return Results.File(await instances.Get(entry).OpenReadAsync(entry, ct), entry.ContentType, entry.FileName);
}).RequireAuthorization();
```

Your own endpoints do not get the headers above, so set `nosniff` yourself, and pass a file name to force a download for
types you do not trust. Handle `StorageValidationException` on uploads as a 400 response.

## Health checks

Each unnamed provider registers its own check, such as `kitstack_s3`. The names are in the
[provider comparison](providers.md#comparison).

```csharp
app.MapHealthChecks("/health");
```

The Local and S3 checks write and delete a small file, so S3 credentials need permission for both. The Azure check
fails if the container does not exist yet, even with `CreateContainerIfNotExists` on.

## Anonymous static files

`app.UseKitStackStorage(configuration)` serves the Local directory as plain static files. It works only when
`Storage:Provider` is `Local` and `Storage:Local:ServeAnonymously` is `true`. Anyone who knows a path can then download
the file, and encrypted files come out as unreadable bytes. Prefer the endpoint.
