# Writing a provider

## A new storage backend

Derive from `FileStorageManagerBase` and implement the basic operations. Upload rules, content types, checksums,
encryption and variants are handled for you. This example keeps files in a dictionary:

```csharp
public class MemoOptions
{
    public string Prefix { get; set; } = "";
    public ImageProcessingOptions? ImageProcessing { get; set; }
}

public class MemoStorageManager(IOptions<MemoOptions> options, IOptions<StorageOptions>? storageOptions = null, IFileContentEncryptor? encryptor = null)
    : FileStorageManagerBase(storageOptions?.Value, encryptor)
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    protected override string StorageProvider => "Memo";

    protected override ImageProcessingOptions? GetImageProcessingOptions() => options.Value.ImageProcessing;

    protected override async Task<string> WriteCoreAsync(StorageWriteRequest request, CancellationToken cancellationToken)
    {
        var location = StoragePaths.Combine(options.Value.Prefix, request.Folder, request.FileName);
        using var buffer = new MemoryStream();
        await request.Content.CopyToAsync(buffer, cancellationToken);
        _files[location] = buffer.ToArray();
        return location;
    }

    protected override Task<Stream?> OpenReadCoreAsync(StorageLocation location, CancellationToken cancellationToken)
        => Task.FromResult<Stream?>(_files.TryGetValue(location.Location, out var bytes) ? new MemoryStream(bytes) : null);

    protected override Task<bool> ExistsCoreAsync(StorageLocation location, CancellationToken cancellationToken)
        => Task.FromResult(_files.ContainsKey(location.Location));

    protected override Task DeleteCoreAsync(StorageLocation location, CancellationToken cancellationToken)
    {
        _files.TryRemove(location.Location, out _);
        return Task.CompletedTask;
    }
}
```

Rules to follow:

- Return the location you want saved in `FileLocation`; you receive the same value back on reads.
- Return `null` from `OpenReadCoreAsync` for a missing file, and do not throw when deleting one.
- `request.Content` may be encrypted. Store it as it is, and do not dispose it.
- Instances are shared between requests, so be thread-safe.

Optional overrides:

| Override | Enables |
|---|---|
| `OverwriteCoreAsync` | `OverwriteAsync`, which otherwise throws `NotSupportedException` |
| `GetUrlCoreAsync` | `GetUrlAsync`; it is not called for encrypted files |
| `GetWriteLocation` | Resuming transfers without copying again |
| `GetStoragePath` | The entry's `StoragePath` |

Return `null` from `GetImageProcessingOptions` to skip variants.

### Registering it

For a single storage, this is enough:

```csharp
var storageBuilder = builder.Services.AddKitStackStorage(builder.Configuration);
builder.Services.Configure<MemoOptions>(builder.Configuration.GetSection("Storage:Memo"));
builder.Services.AddSingleton<IFileStorageManager, MemoStorageManager>();
```

To support [named and runtime instances](instances.md) as well, add a factory:

```csharp
public class MemoProviderFactory : StorageProviderFactory<MemoOptions>
{
    public override string ProviderType => "Memo";

    public override StorageCapabilities Capabilities => StorageCapabilities.None;

    protected override IFileStorageManager Create(StorageProviderContext context, MemoOptions options)
        => new MemoStorageManager(Wrap(options), Wrap(context.StorageOptions));

    protected override Task<HealthCheckResult> ProbeAsync(StorageProviderContext context, MemoOptions options, CancellationToken cancellationToken)
        => Task.FromResult(HealthCheckResult.Healthy());
}

public static class MemoStorageExtensions
{
    public static KitStackStorageBuilder AddMemo(this KitStackStorageBuilder builder, string name, Action<MemoOptions>? configure = null)
        => builder.AddStorageProviderFactory<MemoProviderFactory>()
            .AddNamedStorageInstance(name, "Memo", "Memo", configure);
}
```

Always pass `context.StorageOptions` on: it carries the instance's name, rules and keys. If the options class implements
`IValidatableObject` or uses validation attributes, the factory checks them.

## Replacing built-in services

| Interface | Purpose | How to register |
|---|---|---|
| `IStorageSecretResolver` | Where secrets come from | `AddStorageSecretResolver<T>()` |
| `IStorageInstanceSource` | Where runtime instances come from | `AddStorageInstanceSource<T>()` |
| `IFileContentEncryptor` | Encryption of the `default` instance | `AddSingleton` |
| `IS3ClientFactory` | How S3 clients are created | `AddSingleton` |
| `IFileEntryStore` | A metadata store on another database | `AddSingleton`, then `AddFileEntryTracking()` after the provider |

In a custom `IFileEntryStore`, `QueryAsync`, `GetUsageAsync`, `FindDuplicatesAsync`, `RelocateAsync` and `SupersedeAsync`
throw `NotSupportedException` until you implement them. Transfers need `RelocateAsync` and versions need
`SupersedeAsync`. Leave entries with `SupersededById` set out of `ListOrphansAsync`, or the sweeper will delete
previous versions.
