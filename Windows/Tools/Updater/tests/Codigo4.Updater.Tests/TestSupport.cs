using System.Text;
using Codigo4.Updater;

namespace Codigo4.Updater.Tests;

/// <summary>Instalación de prueba en una carpeta temporal, con una carpeta aparte que hace de «datos del jugador».</summary>
public sealed class TestWorld : IDisposable
{
    public static readonly DateTime Stamp = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _base = Path.Combine(Path.GetTempPath(), "c4test-" + Guid.NewGuid().ToString("N"));
    public string Root => Path.Combine(_base, "install");
    public string Player => Path.Combine(_base, "player");
    public string PrivateKey { get; }
    public string PublicKey { get; }

    public TestWorld()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Player);
        File.WriteAllText(Path.Combine(Player, "partida1.sav"), "progreso del jugador");
        (PrivateKey, PublicKey) = ManifestSigning.GenerateKeyPair();
    }

    public UpdateEngine Engine(IDistributionSource source, Func<string, long>? freeSpace = null, IProgress<UpdateProgress>? progress = null) =>
        new(source, new UpdateOptions
        {
            InstallRoot = Root,
            TrustedPublicKey = PublicKey,
            RetryDelay = TimeSpan.Zero,
            CheckTimeout = TimeSpan.FromMilliseconds(400),
            SpaceMarginBytes = 0,
            FreeSpaceProvider = freeSpace,
        }, progress);

    /// <summary>Deja los archivos en disco con fecha fija y registra la versión en el estado del iniciador.</summary>
    public void Install(string version, Dictionary<string, byte[]> files, IEnumerable<string>? managed = null)
    {
        foreach (var (path, data) in files) Write(path, data);
        new InstallStore(Root).Save(new InstallState { Version = version, ManagedFiles = (managed ?? files.Keys).ToList() });
    }

    public void Write(string rel, byte[] data)
    {
        var full = Full(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, data);
        File.SetLastWriteTimeUtc(full, Stamp);
    }

    public string Full(string rel) => Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar));
    public byte[] Read(string rel) => File.ReadAllBytes(Full(rel));
    public bool Exists(string rel) => File.Exists(Full(rel));
    public DateTime Stamped(string rel) => File.GetLastWriteTimeUtc(Full(rel));
    public bool PlayerDataIntact() => File.ReadAllText(Path.Combine(Player, "partida1.sav")) == "progreso del jugador";

    public bool MatchesExactly(Dictionary<string, byte[]> files) =>
        files.All(kv => Exists(kv.Key) && Read(kv.Key).AsSpan().SequenceEqual(kv.Value));

    public void Dispose()
    {
        try { Directory.Delete(_base, recursive: true); } catch (IOException) { }
    }
}

public static class Data
{
    public static byte[] Bytes(int seed, int length)
    {
        var b = new byte[length];
        new Random(seed).NextBytes(b);
        return b;
    }

    public static Dictionary<string, byte[]> Small(int seedOffset = 0) => new()
    {
        ["Codigo4DistritoSur.exe"] = Bytes(seedOffset + 1, 500),
        ["Codigo4DistritoSur_Data/level0"] = Bytes(seedOffset + 2, 800),
        ["Codigo4DistritoSur_Data/StreamingAssets/aa/sirena.bundle"] = Bytes(seedOffset + 3, 1200),
        ["Codigo4DistritoSur_Data/StreamingAssets/aa/ciudad.bundle"] = Bytes(seedOffset + 4, 2000),
    };
}

public sealed record FakeRelease(string Tag, SemVer Version, byte[] Manifest, byte[] Signature, Dictionary<string, byte[]> Blobs)
{
    public static FakeRelease Create(string version, Dictionary<string, byte[]> files, string privateKey, string? signWithKey = null)
    {
        var manifest = new DistributionManifest
        {
            Game = Codigo4.Updater.Manifest.GameId,
            Version = version,
            Platform = Codigo4.Updater.Manifest.PlatformWindows,
            Channel = Codigo4.Updater.Manifest.ChannelStable,
            Date = DateTimeOffset.Parse("2026-12-21T00:00:00Z"),
            Files = files.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv =>
            {
                var sha = Hashing.Sha256Hex(kv.Value);
                return new ManifestFile(kv.Key, kv.Value.Length, sha, ManifestBuilder.BlobId(sha));
            }).ToList(),
        };
        var bytes = Codigo4.Updater.Manifest.Serialize(manifest);
        return From(version, bytes, files, privateKey, signWithKey);
    }

    /// <summary>Para armar manifiestos que el serializador rechazaría (rutas peligrosas, etc.), firmados igual.</summary>
    public static FakeRelease From(string version, byte[] manifestBytes, Dictionary<string, byte[]> files, string privateKey, string? signWithKey = null)
    {
        var sig = ManifestSigning.Sign(manifestBytes, signWithKey ?? privateKey);
        var blobs = new Dictionary<string, byte[]>();
        foreach (var data in files.Values) blobs[ManifestBuilder.BlobId(Hashing.Sha256Hex(data))] = data;
        var v = SemVer.Parse(version);
        return new FakeRelease(ReleaseNaming.TagFor(v), v, manifestBytes, Encoding.ASCII.GetBytes(sig), blobs);
    }
}

/// <summary>Doble del servicio de ediciones: cuenta todo lo que se le pide y puede fallar a pedido.</summary>
public sealed class FakeSource : IDistributionSource
{
    public List<FakeRelease> Releases { get; } = new();
    public bool Offline { get; set; }
    public bool Hang { get; set; }
    public HashSet<string> FailBlobs { get; } = new();
    public Dictionary<string, byte[]> TamperedBlobs { get; } = new();

    public int LatestCalls { get; private set; }
    public List<string> ManifestFetches { get; } = new();
    public List<string> BlobDownloads { get; } = new();

    public async Task<ReleaseInfo?> GetLatestStableWindowsAsync(CancellationToken ct)
    {
        LatestCalls++;
        if (Offline) throw new HttpRequestException("sin red");
        if (Hang) await Task.Delay(Timeout.Infinite, ct);
        var best = Releases.Count == 0 ? null : Releases.MaxBy(r => r.Version);
        if (best is null) return null;
        var assets = new List<ReleaseAsset>
        {
            new(ReleaseAssets.Manifest, best.Manifest.Length, 1, null),
            new(ReleaseAssets.Signature, best.Signature.Length, 2, null),
        };
        assets.AddRange(best.Blobs.Select((kv, i) => new ReleaseAsset(kv.Key, kv.Value.Length, 10 + i, null)));
        return new ReleaseInfo(best.Tag, best.Version, assets);
    }

    public Task<byte[]> GetAssetBytesAsync(ReleaseInfo release, string assetName, CancellationToken ct)
    {
        if (Offline) throw new HttpRequestException("sin red");
        var r = Releases.First(x => x.Tag == release.Tag);
        if (assetName == ReleaseAssets.Manifest) { ManifestFetches.Add(release.Tag); return Task.FromResult(r.Manifest); }
        if (assetName == ReleaseAssets.Signature) return Task.FromResult(r.Signature);
        throw new InvalidOperationException("Solo manifiesto y firma.");
    }

    public async Task DownloadAssetAsync(ReleaseInfo release, string assetName, Stream destination, IProgress<long>? received, CancellationToken ct)
    {
        if (Offline) throw new HttpRequestException("sin red");
        BlobDownloads.Add(assetName);
        var r = Releases.First(x => x.Tag == release.Tag);
        var data = TamperedBlobs.TryGetValue(assetName, out var bad) ? bad : r.Blobs[assetName];

        if (FailBlobs.Contains(assetName))
        {
            await destination.WriteAsync(data.AsMemory(0, data.Length / 2), ct); // llega la mitad y se corta
            throw new HttpRequestException("conexión interrumpida");
        }
        await destination.WriteAsync(data, ct);
        received?.Report(data.Length);
    }
}
