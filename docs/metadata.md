# Metadata store

A storage provider keeps the bytes. A metadata store (`IFileEntryStore`) keeps a database record of each file: what it
is, where it is, and which entities use it. You need one for:

- looking files up by id or by entity, searching and reporting
- cleaning up files nobody uses
- [file versions](transfers-and-versions.md#versions)
- downloads by id through the [endpoint](aspnetcore.md)

Add the store **after** the providers. From then on, every file created through `IFileStorageManager` is recorded, and
deletes and overwrites update the record. If the record cannot be saved, the new file is deleted again.

| Store | Registration |
|---|---|
| EF Core, in your own `DbContext` | `AddEntityFrameworkCoreStore<TContext>()` |
| EF Core, in a separate database | `AddKitStackStorageDbContext(...)` |
| MongoDB | `AddMongoStore()` |
| In memory, for tests | `AddInMemoryStore()` |

With a store, `IFileStorageManager` becomes a scoped service. A singleton can no longer inject it; use
`IFileStorageManagerProvider` there and call `Get("default")`.

## EF Core

### In your own context

The tables live next to your entities, so links are saved in the same transaction. This is the best choice for most
applications.

```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<LegalDocument> Documents => Set<LegalDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyKitStackStorage(this);
        modelBuilder.Entity<LegalDocument>().OwnsStoredFile(d => d.File);
    }
}
```

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddEntityFrameworkCoreStore<AppDbContext>();

builder.Services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlite(connectionString).AddKitStackFileReferences(sp));
```

Then create a migration:

```bash
dotnet ef migrations add AddFileStorage
```

This adds two tables, `FileEntries` and `FileEntryLinks`. Pass `schema:` to `ApplyKitStackStorage` to put them in a
schema. Always pass the context (`this`), because SQLite needs dates stored differently.

### In a separate database

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddKitStackStorageDbContext(o => o.UseSqlite(connectionString));
```

Create migrations for `KitStackStorageDbContext`. Links are then written just after your own save rather than in the
same transaction, so a crash in between can lose a link.

### File references on entities

`OwnsStoredFile` maps a `StoredFileRef` property to columns on the entity's table. For a list of files, use
`OwnsStoredFiles`, which creates its own table:

```csharp
modelBuilder.Entity<Project>().OwnsStoredFiles(p => p.Attachments, "ProjectAttachments");
```

With `AddKitStackFileReferences` on the context, saving keeps the links correct:

```csharp
var entry = await storage.CreateAsync<LegalDocument>(formFile, "Legal", ct);
document.File = StoredFileRef.From(entry);
await db.SaveChangesAsync(ct);
```

| You do this and save | The library does this |
|---|---|
| Set the reference | Links the file to the entity |
| Change it to another file | Releases the old file and links the new one |
| Clear it, or delete the entity | Releases the file |

A released file is not deleted straight away. It becomes an orphan for the [sweeper](#cleaning-up-orphans).
Links use the entity's class name and its key. Bulk operations such as `ExecuteDelete` bypass this, so release those
links yourself.

## MongoDB

```json
{ "Storage": { "Database": { "ConnectionString": "mongodb://localhost:27017", "DatabaseName": "files" } } }
```

```csharp
builder.Services.AddKitStackStorage(builder.Configuration).AddLocal().AddMongoStore();
```

To reuse a client you already registered:

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddMongoStore(sp => sp.GetRequiredService<IMongoClient>().GetDatabase("files"));
```

Files go to the `fileEntries` collection, and indexes are created on first use. There is no automatic linking, so call
`LinkAsync` and `UnlinkAsync` yourself.

## Links

```csharp
await store.LinkAsync(entry.Id, "Employee", "42", notes: "signed contract", cancellationToken: ct);
var files = await store.ListByEntityAsync("Employee", "42", cancellationToken: ct);
await store.UnlinkAsync(entry.Id, "Employee", "42", ct);
```

Unlinking keeps the link record but marks it unused. Pass `includeUnused: true` to `ListByEntityAsync` to see those.

## Searching and reporting

Search. Every filter is optional, and a page holds at most 1000 entries:

```csharp
var page = await store.QueryAsync(new FileEntryQuery
{
    Category = "Billing",
    ContentTypePrefix = "image/",
    UploadedFrom = DateTimeOffset.UtcNow.AddDays(-30),
    OriginalsOnly = true,
    SortBy = FileEntrySortField.Size,
    Take = 50,
}, ct);
```

`page.TotalCount` is the number of matches on all pages. Results are newest first unless you change the sort. Previous
versions are included unless you set `IncludeSupersededVersions` to `false`.

Space used:

```csharp
var usage = await store.GetUsageAsync(new FileUsageQuery
{
    GroupBy = FileUsageGrouping.StorageName | FileUsageGrouping.Category,
}, ct);
```

Files with identical content:

```csharp
var duplicates = await store.FindDuplicatesAsync(storageName: null, category: "Billing", cancellationToken: ct);
```

## Cleaning up orphans

The sweeper is a background service that deletes files no entity links to.

> **Turn it on only when every file your application keeps has a link.** A file you only remember in a plain text column
> looks like an orphan and **will be deleted**.

Links come from file references (EF Core), `StorageWriteOptions.Link`, `CreateAsync(entity, ...)` or `LinkAsync`.

First check what would be deleted:

```csharp
var orphans = await store.QueryAsync(new FileEntryQuery { IsOrphan = true, UploadedTo = DateTimeOffset.UtcNow.AddDays(-2) }, ct);
```

Then enable it:

```csharp
builder.Services.AddKitStackStorage(builder.Configuration)
    .AddLocal()
    .AddEntityFrameworkCoreStore<AppDbContext>()
    .AddOrphanSweeper(o => o.MinAge = TimeSpan.FromDays(2));
```

| Setting | Default | Meaning |
|---|---|---|
| `Interval` | 1 hour | Time between runs. The first run is at startup. |
| `MinAge` | 24 hours | Newer files are left alone, so an unsaved form does not lose its upload |
| `BatchSize` | 100 | Most files deleted per run |
| `StorageNames` | all | Only sweep these storage instances |

`MinAge` counts from the **upload**, not from when the file was released. An old file whose last link is removed can be
deleted on the next run.

To sweep on your own schedule, skip `AddOrphanSweeper` and call `FileOrphanSweeper.SweepAsync`. Files kept as previous
versions are never treated as orphans.
