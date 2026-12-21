using System.Text.RegularExpressions;

namespace Codigo4.Updater;

/// <summary>Versión semántica (SemVer 2.0). 1.0.10 es posterior a 1.0.9.</summary>
public readonly record struct SemVer(int Major, int Minor, int Patch, string Prerelease = "") : IComparable<SemVer>
{
    private const string Ident = @"(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)";
    private static readonly Regex Pattern = new(
        @"^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-(" + Ident + @"(?:\." + Ident + @")*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$",
        RegexOptions.CultureInvariant);

    public bool IsPrerelease => !string.IsNullOrEmpty(Prerelease);

    public static bool TryParse(string? text, out SemVer version)
    {
        version = default;
        if (string.IsNullOrEmpty(text) || text.Length > 64) return false;
        var m = Pattern.Match(text);
        if (!m.Success) return false;
        if (!int.TryParse(m.Groups[1].Value, out var major) ||
            !int.TryParse(m.Groups[2].Value, out var minor) ||
            !int.TryParse(m.Groups[3].Value, out var patch)) return false;
        version = new SemVer(major, minor, patch, m.Groups[4].Success ? m.Groups[4].Value : "");
        return true;
    }

    public static SemVer Parse(string text) =>
        TryParse(text, out var v) ? v : throw new FormatException($"Versión no válida: '{text}'.");

    public int CompareTo(SemVer other)
    {
        var c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;
        return ComparePrerelease(Prerelease ?? "", other.Prerelease ?? "");
    }

    private static int ComparePrerelease(string a, string b)
    {
        var aEmpty = a.Length == 0;
        var bEmpty = b.Length == 0;
        if (aEmpty && bEmpty) return 0;
        if (aEmpty) return 1;   // una versión final es posterior a su prerelease
        if (bEmpty) return -1;

        var pa = a.Split('.');
        var pb = b.Split('.');
        for (var i = 0; i < Math.Min(pa.Length, pb.Length); i++)
        {
            var na = pa[i].All(char.IsAsciiDigit);
            var nb = pb[i].All(char.IsAsciiDigit);
            int c;
            if (na && nb)
                c = pa[i].Length != pb[i].Length ? pa[i].Length.CompareTo(pb[i].Length) : string.CompareOrdinal(pa[i], pb[i]);
            else if (na) c = -1;
            else if (nb) c = 1;
            else c = string.CompareOrdinal(pa[i], pb[i]);
            if (c != 0) return Math.Sign(c);
        }
        return pa.Length.CompareTo(pb.Length);
    }

    public override string ToString() =>
        $"{Major}.{Minor}.{Patch}" + (IsPrerelease ? "-" + Prerelease : "");

    public static bool operator <(SemVer a, SemVer b) => a.CompareTo(b) < 0;
    public static bool operator >(SemVer a, SemVer b) => a.CompareTo(b) > 0;
    public static bool operator <=(SemVer a, SemVer b) => a.CompareTo(b) <= 0;
    public static bool operator >=(SemVer a, SemVer b) => a.CompareTo(b) >= 0;
}
