# Named and runtime instances

One application can use several storages at once: a public folder and a private bucket, or one bucket per department.
Each is a **storage instance** with a name, and has its own provider, settings, upload rules and encryption key.

- **Static instances** are known when the application starts.
- **Runtime instances** come from your own source, such as a table that administrators edit.

Names are not case-sensitive and can have up to 100 characters. The instance you register without a name is `default`,
and it is what you get when you inject `IFileStorageManager`.

## Static instances

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddLocal("public-assets", o => o.Path = "wwwroot/assets")
    .AddS3("hrm-docs");
```

Settings come from `Storage:Instances:{name}:{Provider}`. Upload rules and encryption sit next to the provider:

```json
{
  "Storage": {
    "Instances": {
      "hrm-docs": {
        "S3": { "MainTarget": { "BucketName": "erp-private", "Region": "eu-west-1" } },
        "Upload": { "MaxBytes": 10000000 },
        "MasterEncryptionKey": "<base64 key>"
      },
      "public-assets": { "DisableEncryption": true }
    }
  }
}
```

| Setting | If you leave it out |
|---|---|
| `Upload` | The global rules apply. If you set it, it replaces them completely. |
| `MasterEncryptionKey` | The global key is used |
| `PreviousEncryptionKeys` | The global previous keys are still available for reading |
| `DisableEncryption` | Files are encrypted if a key applies |

The same can be set in code with `ConfigureInstance("hrm-docs", o => ...)`.

Unlike the `default` instance, settings of a named instance are not checked at startup but on first use. Use a
[health check](#health-and-capabilities) to find mistakes early.

## Using an instance

Through the provider, which is a singleton:

```csharp
var hrm = instances.Get("hrm-docs");
var entry = await hrm.CreateAsync<Employee>(formFile, "HRM", ct);
```

Or injected by name, for static instances:

```csharp
public class PayslipService([FromKeyedServices("hrm-docs")] IFileStorageManager storage)
{
    public Task<IFileEntry> SaveAsync(Stream pdf, CancellationToken ct)
        => storage.CreateAsync<Employee>(pdf, "payslip.pdf", null, "Payslips", ct);
}
```

Each entry remembers its instance in `StorageName`, so you do not have to:

```csharp
await using var content = await instances.Get(entry).OpenReadAsync(entry, ct);
```

`Get` throws `StorageInstanceNotFoundException` for an unknown name; `TryGet` returns `false`. Prefer `GetAsync` for
runtime instances, because the first use reads your source.

## Runtime instances

Implement `IStorageInstanceSource` over your own table:

```csharp
public class StorageNodeSource(IDbContextFactory<AdminDbContext> factory) : IStorageInstanceSource
{
    public async ValueTask<StorageInstanceDefinition?> FindAsync(string name, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var node = await db.StorageNodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Name == name && n.Enabled, cancellationToken);
        if (node is null)
            return null;

        return new StorageInstanceDefinition(node.Name, "S3")
        {
            Version = node.UpdatedAt.Ticks.ToString(),
            Settings = StorageInstanceDefinition.CreateSettings(new Dictionary<string, string?>
            {
                ["MainTarget:BucketName"] = node.Bucket,
                ["MainTarget:Region"] = node.Region,
            }),
            SecretReferences = new Dictionary<string, string>
            {
                [StorageSecretFields.S3AccessKeyId] = $"{node.Name}-access-key",
                [StorageSecretFields.S3SecretAccessKey] = $"{node.Name}-secret-key",
            },
        };
    }
}
```

Register it, together with each provider type the rows may use:

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddS3Provider()
    .AddStorageInstanceSource<StorageNodeSource>(o => o.RefreshInterval = TimeSpan.FromMinutes(1));
```

- The source is a singleton, so use a context factory as above, not a `DbContext`.
- The provider type is `Local`, `S3`, `Azure`, `Sftp`, `Ftp` or `Fake`.
- `Settings` uses the same keys as the provider's configuration section.
- Your source must match names without regard to case, as the library does. Some databases compare case by default.
- A static instance wins over a runtime one with the same name.

### Picking up changes

A built instance is reused for `RefreshInterval` (30 seconds by default). After that the source is asked again, and the
instance is rebuilt if `Version` changed. **Without a `Version`, edits are not noticed.** To apply an edit at once:

```csharp
instances.Invalidate("hrm-docs");
```

This affects only the current process; other servers follow after `RefreshInterval`. Reads and writes in progress finish
on the old settings.

### Secrets

Do not store passwords in the definition. `SecretReferences` maps a setting to a *name*, which is looked up when the
instance is built. By default it is read from `StorageSecrets:{name}` in configuration, so the environment variable
`StorageSecrets__hrm-docs-access-key` works, as does any configuration-based vault.

To read secrets from somewhere else, implement `IStorageSecretResolver` and register it with
`AddStorageSecretResolver<T>()`. Known secret values are replaced with `***` in the library's error messages.

`StorageSecretFields` lists the common settings, including `MasterEncryptionKey`.

### Testing a connection before saving

```csharp
var result = await validator.TestAsync(definition, ct);
if (!result.Succeeded)
    return Results.BadRequest(new { result.Errors, result.Description });
```

`IStorageInstanceValidator` checks the settings, then connects. For S3 and Local this writes and deletes a small test
file.

## Health and capabilities

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddS3("hrm-docs")
    .AddKitStackStorageHealthChecks("storage");
```

This adds a check named `kitstack_storage_{name}` for each static instance registered before it. For runtime instances,
call `IStorageHealthProbe.CheckAsync(name)`.

To find out what an instance can do:

```csharp
if (instances.GetCapabilities("hrm-docs").HasFlag(StorageCapabilities.SignedUrls))
{
    var url = await instances.Get(entry).GetUrlAsync(entry, cancellationToken: ct);
}
```

Instances that encrypt never report URL support.
