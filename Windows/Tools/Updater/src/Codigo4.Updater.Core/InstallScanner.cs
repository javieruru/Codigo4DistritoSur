namespace Codigo4.Updater;

public enum FileProblem { None, Missing, SizeMismatch, HashMismatch }

public sealed record ScanEntry(ManifestFile File, FileProblem Problem);

public sealed record ScanResult(int Analyzed, IReadOnlyList<ScanEntry> Entries)
{
    public IEnumerable<ScanEntry> Problems => Entries.Where(e => e.Problem != FileProblem.None);
}

/// <summary>Revisa TODOS los archivos administrados del disco contra un manifiesto, sin escribir nada.</summary>
public static class InstallScanner
{
    public static async Task<ScanResult> ScanAsync(
        string root, DistributionManifest manifest, Action<int, int>? onFile = null, CancellationToken ct = default)
    {
        var entries = new List<ScanEntry>(manifest.Files.Count);
        var analyzed = 0;
        foreach (var f in manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            var path = SafePath.ResolveInside(root, f.Path);
            FileProblem problem;
            if (!File.Exists(path)) problem = FileProblem.Missing;
            else if (new FileInfo(path).Length != f.Size) problem = FileProblem.SizeMismatch;
            else
            {
                try
                {
                    problem = await Hashing.Sha256FileAsync(path, ct) == f.Sha256 ? FileProblem.None : FileProblem.HashMismatch;
                }
                catch (IOException)
                {
                    problem = FileProblem.HashMismatch; // ilegible: se trata como dañado
                }
            }
            entries.Add(new ScanEntry(f, problem));
            analyzed++;
            onFile?.Invoke(analyzed, manifest.Files.Count);
        }
        return new ScanResult(analyzed, entries);
    }
}
