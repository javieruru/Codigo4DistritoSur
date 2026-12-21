namespace Codigo4.Updater;

/// <summary>Arma el manifiesto a partir de una carpeta de compilación ya generada. Lo usa la herramienta de release.</summary>
public static class ManifestBuilder
{
    public static string BlobId(string sha256) => "blob-" + sha256;

    public static async Task<DistributionManifest> BuildAsync(
        string buildDir, string version, DateTimeOffset date,
        Func<string, bool>? exclude = null, CancellationToken ct = default)
    {
        var root = Path.GetFullPath(buildDir);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"No existe la carpeta de compilación: {root}");

        var files = new List<ManifestFile>();
        var all = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(p => (Full: p, Rel: Path.GetRelativePath(root, p).Replace('\\', '/')))
            .OrderBy(x => x.Rel, StringComparer.Ordinal);

        foreach (var (full, rel) in all)
        {
            if (exclude is not null && exclude(rel)) continue;
            var sha = await Hashing.Sha256FileAsync(full, ct);
            files.Add(new ManifestFile(rel, new FileInfo(full).Length, sha, BlobId(sha)));
        }

        var manifest = new DistributionManifest
        {
            Game = Manifest.GameId,
            Version = version,
            Platform = Manifest.PlatformWindows,
            Channel = Manifest.ChannelStable,
            Date = date,
            Files = files,
        };
        Manifest.Validate(manifest);
        return manifest;
    }

    /// <summary>Copia cada contenido distinto una sola vez, con el nombre de su identificador de descarga.</summary>
    public static void WriteBlobs(DistributionManifest manifest, string buildDir, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var root = Path.GetFullPath(buildDir);
        foreach (var f in manifest.Files.DistinctBy(f => f.DownloadId))
        {
            var dest = Path.Combine(outputDir, f.DownloadId);
            if (!File.Exists(dest))
                File.Copy(SafePath.ResolveInside(root, f.Path), dest);
        }
    }
}
