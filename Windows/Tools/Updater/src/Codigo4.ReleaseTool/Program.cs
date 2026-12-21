using System.Security.Cryptography;
using System.Text;
using Codigo4.Updater;

// Herramienta de publicación. Corre en el equipo de quien publica: la clave privada no sale de ahí.
//
//   keygen  --out <carpeta>                                   Genera el par de claves de firma.
//   package --build <carpeta> --version <x.y.z> --key <archivo> --out <carpeta> [--date <ISO>]
//                                                             Arma manifest.json, manifest.json.sig y los blob-<sha256>.
//   verify  --release <carpeta> --pub <archivo|base64>        Revisa firma, inventario y hashes de un paquete armado.

if (args.Length == 0) return Usage();

return args[0] switch
{
    "keygen" => KeyGen(args),
    "package" => await Package(args),
    "verify" => await Verify(args),
    _ => Usage(),
};

static string? Arg(string[] a, string name)
{
    var i = Array.IndexOf(a, name);
    return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
}

static int Usage()
{
    Console.Error.WriteLine("Uso: Codigo4.ReleaseTool keygen --out <carpeta>");
    Console.Error.WriteLine("     Codigo4.ReleaseTool package --build <carpeta> --version <x.y.z> --key <archivo> --out <carpeta> [--date <ISO>]");
    Console.Error.WriteLine("     Codigo4.ReleaseTool verify --release <carpeta> --pub <archivo|base64>");
    return 1;
}

static int KeyGen(string[] a)
{
    var outDir = Arg(a, "--out");
    if (outDir is null) return Usage();
    Directory.CreateDirectory(outDir);

    var privatePath = Path.Combine(outDir, "signing-key.private.b64");
    var publicPath = Path.Combine(outDir, "signing-key.public.b64");
    if (File.Exists(privatePath)) { Console.Error.WriteLine($"Ya existe {privatePath}. No se sobrescribe."); return 1; }

    var (priv, pub) = ManifestSigning.GenerateKeyPair();
    File.WriteAllText(privatePath, priv);
    File.WriteAllText(publicPath, pub);
    Console.WriteLine($"Clave privada: {privatePath}  (guardala FUERA del repositorio; nunca la subas)");
    Console.WriteLine($"Clave pública: {publicPath}");
    Console.WriteLine("Pegá la pública en src/Codigo4.Launcher/TrustedKey.cs:");
    Console.WriteLine(pub);
    return 0;
}

static async Task<int> Package(string[] a)
{
    var build = Arg(a, "--build");
    var version = Arg(a, "--version");
    var keyFile = Arg(a, "--key");
    var outDir = Arg(a, "--out");
    if (build is null || version is null || keyFile is null || outDir is null) return Usage();

    var date = Arg(a, "--date") is { } d ? DateTimeOffset.Parse(d) : DateTimeOffset.UtcNow;
    var manifest = await ManifestBuilder.BuildAsync(build, version, date, rel =>
        rel.StartsWith(SafePath.InternalDir + "/", StringComparison.OrdinalIgnoreCase) ||
        rel.Contains("_BurstDebugInfo_DoNotShip/", StringComparison.Ordinal) ||
        rel.Contains("_BackUpThisFolder_ButDontShipItWithYourGame/", StringComparison.Ordinal));

    var bytes = Manifest.Serialize(manifest);
    var signature = ManifestSigning.Sign(bytes, File.ReadAllText(keyFile));

    Directory.CreateDirectory(outDir);
    await File.WriteAllBytesAsync(Path.Combine(outDir, ReleaseAssets.Manifest), bytes);
    await File.WriteAllTextAsync(Path.Combine(outDir, ReleaseAssets.Signature), signature, Encoding.ASCII);
    ManifestBuilder.WriteBlobs(manifest, build, outDir);

    var distinct = manifest.Files.DistinctBy(f => f.DownloadId).Count();
    Console.WriteLine($"Versión {manifest.Version}: {manifest.Files.Count} archivos, {distinct} contenidos distintos, {manifest.Files.Sum(f => f.Size) / 1048576.0:F1} MB.");
    Console.WriteLine($"Paquete en {Path.GetFullPath(outDir)}");
    return 0;
}

static async Task<int> Verify(string[] a)
{
    var dir = Arg(a, "--release");
    var pubArg = Arg(a, "--pub");
    if (dir is null || pubArg is null) return Usage();
    var pub = File.Exists(pubArg) ? File.ReadAllText(pubArg) : pubArg;

    var bytes = await File.ReadAllBytesAsync(Path.Combine(dir, ReleaseAssets.Manifest));
    var sig = await File.ReadAllBytesAsync(Path.Combine(dir, ReleaseAssets.Signature));
    if (!ManifestSigning.Verify(bytes, sig, pub)) { Console.Error.WriteLine("FIRMA NO VÁLIDA."); return 2; }

    var manifest = Manifest.Parse(bytes);
    var bad = 0;
    foreach (var f in manifest.Files.DistinctBy(f => f.DownloadId))
    {
        var path = Path.Combine(dir, f.DownloadId);
        if (!File.Exists(path)) { Console.Error.WriteLine($"Falta {f.DownloadId} ({f.Path})"); bad++; continue; }
        if (new FileInfo(path).Length != f.Size || Hashing.Sha256Hex(await File.ReadAllBytesAsync(path)) != f.Sha256)
        { Console.Error.WriteLine($"Contenido distinto en {f.DownloadId} ({f.Path})"); bad++; }
    }
    Console.WriteLine(bad == 0
        ? $"Paquete {manifest.Version} correcto: firma válida y {manifest.Files.DistinctBy(f => f.DownloadId).Count()} contenidos verificados."
        : $"Paquete con {bad} problemas.");
    return bad == 0 ? 0 : 3;
}
