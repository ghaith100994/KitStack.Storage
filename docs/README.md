# KitStack.Storage documentation

KitStack.Storage gives a .NET application one interface, `IFileStorageManager`, for storing files on a local disk,
Amazon S3, Azure Blob Storage, SFTP or FTP. Every provider gets the same upload rules, content-type detection,
checksums, encryption and image variants, because those live in a shared pipeline rather than in the providers.

These pages describe version 0.4, which targets .NET 10 and .NET 11.

The same guide is available as an illustrated PDF in [English](KitStack.Storage-Guide-EN.pdf) and
[Arabic (العربية)](KitStack.Storage-Guide-AR.pdf).

## Contents

| Page | Read it to |
|---|---|
| [Getting started](getting-started.md) | Install the packages and store your first file |
| [Storing and reading files](files.md) | Use the main API: create, read, replace, delete, URLs, image variants |
| [Configuration reference](configuration.md) | Look up a setting, its default and what it does |
| [Providers](providers.md) | Set up Local, S3, Azure, SFTP or FTP, and compare them |
| [Upload rules and encryption](security.md) | Limit uploads, encrypt files at rest and rotate keys |
| [Metadata store](metadata.md) | Record files in EF Core or MongoDB, link them to entities, clean up orphans |
| [Named and runtime instances](instances.md) | Use several storages in one application, or define them in a database |
| [Transfers and versions](transfers-and-versions.md) | Move files between storages and keep file history |
| [Serving files from ASP.NET Core](aspnetcore.md) | Map a protected download endpoint and health checks |
| [Testing](testing.md) | Test without a real storage |
| [Writing a provider](extending.md) | Add a storage backend or replace a built-in service |
| [Troubleshooting](troubleshooting.md) | Look up an exception or a surprising behaviour |

Upgrading from an older version is covered in the [changelog](../CHANGELOG.md).

## Packages

Install the provider you use. Each one brings in `KitStack.Storage.Abstractions`.

| Package | Contents |
|---|---|
| `KitStack.Storage.Abstractions` | Interfaces, models, the shared pipeline, `AddKitStackStorage` |
| `KitStack.Storage.Local` | Local file system |
| `KitStack.Storage.S3` | Amazon S3 and S3-compatible services |
| `KitStack.Storage.Azure` | Azure Blob Storage |
| `KitStack.Storage.Sftp` | SFTP (over SSH) |
| `KitStack.Storage.Ftp` | FTP and FTPS |
| `KitStack.Storage.EntityFrameworkCore` | Metadata store on EF Core |
| `KitStack.Storage.Mongo` | Metadata store on MongoDB |
| `KitStack.Storage.AspNetCore` | Download endpoint |
| `KitStack.Storage.Fakes` | In-memory provider and metadata store for tests |

## Namespaces

The examples leave out `using` lines. These are the ones you need most:

| Namespace | For |
|---|---|
| `KitStack.Storage.Abstractions.DependencyInjection` | `AddKitStackStorage` and the builder |
| `KitStack.Storage.Abstractions.Interfaces` | `IFileStorageManager`, `IFileEntry`, `IFileEntryStore` |
| `KitStack.Storage.Abstractions.Models` | `StorageWriteOptions`, `StoredFileRef`, queries |
| `KitStack.Storage.Abstractions.Extensions` | `ReplaceAsync`, `Unwrap`, methods that take a `StoredFileRef` |
| `KitStack.Storage.Abstractions.Options` | `UploadPolicy`, `StorageOptions` |
| `KitStack.Storage.Abstractions.Instances` | Named and runtime instances |
| `KitStack.Storage.Abstractions.Services` | Transfers, versions, the orphan sweeper |
| `KitStack.Storage.Abstractions.Exceptions` | Exceptions |
| `KitStack.Storage.{Package}.Extensions` | Registration methods, such as `AddLocal` or `AddMongoStore` |
| `KitStack.Storage.EntityFrameworkCore.Configuration` | `ApplyKitStackStorage`, `OwnsStoredFile` |

## Terms

- **Provider**: the code that talks to one kind of storage, such as S3.
- **Storage instance**: one configured storage with a name, for example an S3 bucket called `hrm-docs`. The one you
  register without a name is called `default`.
- **File entry** (`IFileEntry`): the description of a stored file: id, location, content type, size, checksum.
- **Metadata store** (`IFileEntryStore`): an optional database of file entries. Without one, your application must
  save the entry, or at least its location, itself.
- **Link**: a record that an entity in your application uses a file.
- **Orphan**: a stored file that no entity links to.
- **Variant**: a smaller JPEG copy generated from an uploaded image.
