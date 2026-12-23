using KitStack.Storage.Abstractions.Interfaces;
using KitStack.Storage.Abstractions.Models;

namespace KitStack.Storage.Abstractions.Services;

/// <summary>Reads where a file and its image variants are stored from an entry's location and metadata.</summary>
internal static class StoredFileLayout
{
    public const string CompressedVariant = "compressed";
    public const string ThumbnailVariant = "thumbnail";

    /// <summary><paramref name="variantType"/>, or <c>original</c> when it is not set.</summary>
    public static string VariantOrOriginal(string? variantType)
        => string.IsNullOrWhiteSpace(variantType) ? FileStorageManagerBase.OriginalVariant : variantType;

    /// <summary>
    /// The logical folder of an entry: recorded in its metadata since 0.3, otherwise the directory of its location.
    /// <c>null</c> when the file is stored at the root.
    /// </summary>
    public static string? FolderOf(IFileEntry entry)
    {
        if (entry.Metadata is { } metadata && TryGetPath(metadata, FileEntryMetadataKeys.Folder, out var folder))
            return folder;
        var directory = Path.GetDirectoryName(entry.FileLocation.Replace('\\', '/'))?.Replace('\\', '/').Trim('/');
        return string.IsNullOrWhiteSpace(directory) ? null : directory;
    }

    /// <summary>Name of the folder that directly contains <paramref name="location"/>, or an empty string.</summary>
    public static string ParentFolderName(string location)
        => Path.GetFileName(Path.GetDirectoryName(location.Replace('\\', '/')) ?? string.Empty);

    /// <summary>The variants recorded in an original's metadata, with the metadata key each one was found under.</summary>
    public static IEnumerable<(string Location, string VariantType, string MetadataKey)> VariantsOf(IDictionary<string, string> metadata)
    {
        if (TryGetPath(metadata, FileEntryMetadataKeys.CompressedPath, out var compressed))
            yield return (compressed, CompressedVariant, FileEntryMetadataKeys.CompressedPath);
        if (TryGetPath(metadata, FileEntryMetadataKeys.ThumbnailPath, out var thumbnail))
            yield return (thumbnail, ThumbnailVariant, FileEntryMetadataKeys.ThumbnailPath);
        if (TryGetPath(metadata, FileEntryMetadataKeys.Variants, out var sizes))
        {
            // Additional sizes live in a folder named after the size: ".../{sizeName}/{id}.jpg".
            foreach (var path in sizes.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                yield return (path, VariantOrOriginal(ParentFolderName(path)), FileEntryMetadataKeys.Variants);
        }
    }

    private static bool TryGetPath(IDictionary<string, string> metadata, string key, out string value)
    {
        value = metadata.TryGetValue(key, out var found) ? found : string.Empty;
        return !string.IsNullOrWhiteSpace(value);
    }
}
