# Getting started

This page stores a file on the local disk and serves it back from an ASP.NET Core application.

## 1. Install

```bash
dotnet add package KitStack.Storage.Local
```

```bash
dotnet add package KitStack.Storage.AspNetCore
```

The packages depend on SixLabors.ImageSharp 4 for image variants. It has its own license, so check that its terms fit
your project.

## 2. Configure

`appsettings.json`:

```json
{
  "Storage": {
    "Upload": {
      "MaxBytes": 10485760,
      "AllowedContentTypes": [ "image/*", "application/pdf" ]
    },
    "Local": { "Path": "Files" }
  }
}
```

## 3. Register

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddLocal();
builder.Services.AddAuthorization();
```

`AddKitStackStorage` reads the `Storage` section and returns a builder. `AddLocal` registers the provider. To use
another provider, install its package and call `AddS3()`, `AddAzureBlob()`, `AddSftp()` or `AddFtp()` instead.

## 4. Store and serve

```csharp
app.UseAuthorization();
app.MapKitStackStorageFiles("/files");

app.MapPost("/invoices", async (IFormFile file, IFileStorageManager storage, CancellationToken ct) =>
{
    var entry = await storage.CreateAsync<Invoice>(file, "Billing", ct);
    return Results.Ok(new { entry.Id, entry.FileLocation, entry.ContentType, entry.Size });
});
```

The file is written to `Files/Billing/Invoice/Others/{id}-{name}.pdf`. `entry.FileLocation` is the part after `Files/`.
Save it, or use a [metadata store](metadata.md) to have every entry saved for you.

`GET /files/{FileLocation}` downloads the file. It needs a signed-in user, so your application must have
authentication configured. A minimal-API form upload like this one also needs antiforgery set up; the
[sample application](../samples/KitStack.Storage.Samples.Web) turns both off so that you can try it without a login.

## Choosing the provider from configuration

To use different providers per environment, set `Storage:Provider` and branch on it:

```csharp
var storageBuilder = builder.Services.AddKitStackStorage(builder.Configuration);
if (storageBuilder.IsProvider("S3")) storageBuilder.AddS3();
else if (storageBuilder.IsProvider("Azure")) storageBuilder.AddAzureBlob();
else storageBuilder.AddLocal();
```

`Storage:Provider` does nothing by itself: a provider is only used when its `Add...` method is called.

## Next steps

- [Storing and reading files](files.md) for the rest of the API.
- [Metadata store](metadata.md) if entities in your database own files. Most business applications want this.
- [Upload rules and encryption](security.md) before you accept files from users.
