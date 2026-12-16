namespace unplayd.Users;

/// <summary>
/// Stores profile pictures as files. The file name is random and its extension
/// comes from the detected image type, never from the upload's own name.
/// </summary>
public sealed class IconStorage
{
    /// <summary>Public URL prefix. Matches the static file mapping in Program.cs.</summary>
    public const string UrlPrefix = "/uploads/icons/";

    public const int MaxBytes = 2 * 1024 * 1024;

    private readonly string _directory;

    public IconStorage(string uploadsRoot)
    {
        _directory = Path.Combine(uploadsRoot, "icons");
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Returns the extension (with dot) for a PNG, JPEG or WebP file, from its first bytes; otherwise null.</summary>
    public static string? DetectExtension(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 8 && head[..8].SequenceEqual((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return ".png";
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
            return ".jpg";
        if (head.Length >= 12
            && head[..4].SequenceEqual("RIFF"u8) && head.Slice(8, 4).SequenceEqual("WEBP"u8))
            return ".webp";
        return null;
    }

    /// <summary>Writes the file and returns its public URL.</summary>
    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct)
    {
        var name = Guid.NewGuid().ToString("N") + extension;
        await using var file = new FileStream(
            Path.Combine(_directory, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(file, ct);
        return UrlPrefix + name;
    }

    /// <summary>
    /// Deletes the file behind a URL made by <see cref="SaveAsync"/>. Other URLs
    /// (for example links to somewhere else) and missing files are ignored.
    /// </summary>
    public void Delete(string? url)
    {
        if (url is null || !url.StartsWith(UrlPrefix, StringComparison.Ordinal))
            return;
        var name = url[UrlPrefix.Length..];
        if (name.Length == 0 || name != Path.GetFileName(name))
            return; // would leave the icon directory
        try { File.Delete(Path.Combine(_directory, name)); }
        catch (IOException) { /* an orphan file is harmless */ }
    }
}
