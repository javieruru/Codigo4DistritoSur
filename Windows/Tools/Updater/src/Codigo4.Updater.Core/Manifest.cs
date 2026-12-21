using System.Text.Json;
using System.Text.RegularExpressions;

namespace Codigo4.Updater;

/// <summary>Una entrada del inventario: ruta relativa, tamaño, SHA-256 e identificador de descarga.</summary>
public sealed record ManifestFile(string Path, long Size, string Sha256, string DownloadId);

/// <summary>
/// Manifiesto de distribución (no confundir con Packages/manifest.json de Unity).
/// Lista completa de la salida de Windows: ejecutable, bibliotecas, datos, catálogos y bundles.
/// </summary>
public sealed class DistributionManifest
{
    public string Game { get; init; } = "";
    public string Version { get; init; } = "";
    public string Platform { get; init; } = "";
    public string Channel { get; init; } = "";
    public DateTimeOffset Date { get; init; }
    public List<ManifestFile> Files { get; init; } = new();
}

public static class Manifest
{
    public const string GameId = "Codigo4DistritoSur";
    public const string PlatformWindows = "windows-x64";
    public const string ChannelStable = "stable";

    private static readonly Regex Hex64 = new("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
    private static readonly Regex DownloadIdPattern = new("^[A-Za-z0-9._-]{1,128}$", RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public static byte[] Serialize(DistributionManifest manifest)
    {
        Validate(manifest);
        return JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);
    }

    /// <summary>Lee y valida. Lanza <see cref="InvalidDataException"/> si algo no cierra.</summary>
    public static DistributionManifest Parse(byte[] utf8Json)
    {
        DistributionManifest? m;
        try
        {
            m = JsonSerializer.Deserialize<DistributionManifest>(utf8Json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El manifiesto no es un JSON válido.", ex);
        }
        if (m is null) throw new InvalidDataException("El manifiesto está vacío.");
        Validate(m);
        return m;
    }

    public static void Validate(DistributionManifest m)
    {
        if (m.Game != GameId) throw new InvalidDataException($"Juego inesperado en el manifiesto: '{m.Game}'.");
        if (m.Platform != PlatformWindows) throw new InvalidDataException($"Plataforma inesperada: '{m.Platform}'.");
        if (m.Channel != ChannelStable) throw new InvalidDataException($"Canal inesperado: '{m.Channel}'.");
        if (!SemVer.TryParse(m.Version, out var v) || v.IsPrerelease || v.ToString() != m.Version)
            throw new InvalidDataException($"Versión no válida para una edición estable: '{m.Version}'.");
        if (m.Files is null || m.Files.Count == 0) throw new InvalidDataException("El manifiesto no tiene archivos.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var blobs = new Dictionary<string, (long Size, string Sha)>(StringComparer.Ordinal);

        foreach (var f in m.Files)
        {
            if (!SafePath.TryNormalize(f.Path, out _)) throw new InvalidDataException($"Ruta no permitida: '{f.Path}'.");
            if (f.Size < 0) throw new InvalidDataException($"Tamaño negativo en '{f.Path}'.");
            if (f.Sha256 is null || !Hex64.IsMatch(f.Sha256)) throw new InvalidDataException($"SHA-256 no válido en '{f.Path}'.");
            if (f.DownloadId is null || !DownloadIdPattern.IsMatch(f.DownloadId)) throw new InvalidDataException($"Identificador de descarga no válido en '{f.Path}'.");
            if (!seen.Add(f.Path)) throw new InvalidDataException($"Ruta repetida: '{f.Path}'.");

            if (blobs.TryGetValue(f.DownloadId, out var prev))
            {
                if (prev.Size != f.Size || prev.Sha != f.Sha256)
                    throw new InvalidDataException($"El identificador '{f.DownloadId}' apunta a contenidos distintos.");
            }
            else blobs[f.DownloadId] = (f.Size, f.Sha256);

            var idx = f.Path.IndexOf('/');
            while (idx >= 0)
            {
                folders.Add(f.Path[..idx]);
                idx = f.Path.IndexOf('/', idx + 1);
            }
        }

        foreach (var f in m.Files)
            if (folders.Contains(f.Path))
                throw new InvalidDataException($"'{f.Path}' figura como archivo y como carpeta.");
    }
}
