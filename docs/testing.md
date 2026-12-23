# Testing

`KitStack.Storage.Fakes` keeps files in memory. It runs the same pipeline as the real providers, so upload rules,
content types, checksums, encryption and variants behave as they do in production.

```csharp
var services = new ServiceCollection();
services.AddLogging();
services.AddKitStackStorage(o => o.Upload.MaxBytes = 1000).AddFake().AddInMemoryStore();
await using var root = services.BuildServiceProvider();
await using var scope = root.CreateAsyncScope();

var files = scope.ServiceProvider.GetRequiredService<IFileStorageManager>();
var saved = await files.CreateAsync<Invoice>(new MemoryStream("hello"u8.ToArray()), "note.txt", null, "Tests");

var fake = root.GetRequiredService<IFakeFileStore>();
if (fake.ListFiles().Count != 1 || saved.ContentType != "text/plain")
    throw new InvalidOperationException("Unexpected result.");
```

`IFakeFileStore` lets a test look inside: `ListFiles()`, `TryGetFile(location, out var file)` and `Clear()`.

`AddInMemoryStore()` is a complete metadata store, so links, searches, versions, transfers and the sweeper can all be
tested. Leave it out if you do not need them.

## In integration tests

Register the fake instead of the real provider. The simplest way is to choose from configuration, as shown in
[Getting started](getting-started.md#choosing-the-provider-from-configuration):

```csharp
var storageBuilder = builder.Services.AddKitStackStorage(builder.Configuration);
if (storageBuilder.IsProvider("Fake")) storageBuilder.AddFake();
else storageBuilder.AddS3();
```

## Several storages

Each named fake is separate:

```csharp
var services = new ServiceCollection();
services.AddLogging();
services.AddKitStackStorage().AddFake().AddFake("archive").AddInMemoryStore();
await using var root = services.BuildServiceProvider();
var archive = root.GetRequiredKeyedService<IFakeFileStore>("archive");
```

For [runtime instances](instances.md#runtime-instances), call `AddFakeProvider()` and return definitions with the
provider type `Fake`.

## Options

| Option | Use |
|---|---|
| `MaxFileSizeBytes` | A smaller size limit, to test rejected uploads |
| `OperationDelayMs` | Slow operations down, to test timeouts |
| `ImageProcessing` | Variant settings; on by default |

`PreserveInMemory` exists but currently has no effect.

`GetUrlAsync` returns a made-up `fake://` address, or `null` for encrypted files. The fake cannot show you network errors, permissions or provider limits, so test
those against the real service.
