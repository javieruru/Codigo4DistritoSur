using System.Text.RegularExpressions;

namespace Codigo4.Updater;

public sealed record ReleaseAsset(string Name, long Size, long Id, string? DownloadUrl);

/// <summary>Metadatos mínimos de una edición publicada.</summary>
public sealed record ReleaseInfo(string Tag, SemVer Version, IReadOnlyList<ReleaseAsset> Assets);

/// <summary>Nombres fijos de los archivos de una edición de Windows.</summary>
public static class ReleaseAssets
{
    public const string Manifest = "manifest.json";
    public const string Signature = "manifest.json.sig";
}

public static class ReleaseNaming
{
    // Las ediciones de Windows usan "vX.Y.Z". Otras plataformas llevan prefijo propio (p. ej. "android-v1.0.3")
    // y no coinciden con este patrón. Las prereleases ("v1.0.3-beta.1") tampoco.
    private static readonly Regex WindowsStableTag = new(@"^v(\d+\.\d+\.\d+)$", RegexOptions.CultureInvariant);

    public static bool TryParseWindowsStableTag(string? tag, out SemVer version)
    {
        version = default;
        if (tag is null) return false;
        var m = WindowsStableTag.Match(tag);
        return m.Success && SemVer.TryParse(m.Groups[1].Value, out version);
    }

    public static string TagFor(SemVer version) => "v" + version;
}

/// <summary>Origen de las ediciones: GitHub Releases real o un servicio/doble de prueba.</summary>
public interface IDistributionSource
{
    /// <summary>La última edición estable de Windows x64, o null si no hay ninguna. Ignora borradores, pruebas y otras plataformas.</summary>
    Task<ReleaseInfo?> GetLatestStableWindowsAsync(CancellationToken ct);

    /// <summary>Descarga un archivo pequeño de la edición (manifiesto o firma).</summary>
    Task<byte[]> GetAssetBytesAsync(ReleaseInfo release, string assetName, CancellationToken ct);

    /// <summary>Descarga un recurso de la edición al flujo indicado, informando bytes recibidos.</summary>
    Task DownloadAssetAsync(ReleaseInfo release, string assetName, Stream destination, IProgress<long>? received, CancellationToken ct);
}
