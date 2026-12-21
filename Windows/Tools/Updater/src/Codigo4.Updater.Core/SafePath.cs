namespace Codigo4.Updater;

/// <summary>
/// Rutas relativas seguras para el inventario. Solo se aceptan rutas con "/" dentro de la instalación;
/// nunca absolutas, con "..", con unidades, flujos alternativos ni nombres reservados de Windows.
/// </summary>
public static class SafePath
{
    /// <summary>Carpeta interna del iniciador: el manifiesto no puede escribir ahí.</summary>
    public const string InternalDir = ".c4";

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private static readonly char[] Invalid = ['<', '>', '"', '|', '?', '*', ':', '\\'];

    public static bool TryNormalize(string? path, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(path) || path.Length > 240) return false;
        if (path[0] == '/' || path.IndexOfAny(Invalid) >= 0) return false;
        foreach (var ch in path)
            if (ch < 32) return false;

        var parts = path.Split('/');
        foreach (var part in parts)
        {
            if (part.Length == 0 || part == "." || part == "..") return false;
            if (part.EndsWith('.') || part.EndsWith(' ')) return false;
            var stem = part.Split('.')[0].TrimEnd();
            if (Reserved.Contains(stem)) return false;
        }

        if (string.Equals(parts[0], InternalDir, StringComparison.OrdinalIgnoreCase)) return false;
        normalized = path;
        return true;
    }

    /// <summary>Resuelve una ruta relativa dentro de la raíz o lanza <see cref="InvalidDataException"/>.</summary>
    public static string ResolveInside(string root, string relative)
    {
        if (!TryNormalize(relative, out var n))
            throw new InvalidDataException($"Ruta no permitida: '{relative}'.");

        var sep = Path.DirectorySeparatorChar;
        var fullRoot = Path.GetFullPath(root).TrimEnd(sep, Path.AltDirectorySeparatorChar) + sep;
        var full = Path.GetFullPath(Path.Combine(fullRoot, n.Replace('/', sep)));
        if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"La ruta sale de la instalación: '{relative}'.");
        return full;
    }
}
