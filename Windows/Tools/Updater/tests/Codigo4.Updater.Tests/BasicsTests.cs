using System.Text;
using System.Text.Json;
using Codigo4.Updater;

namespace Codigo4.Updater.Tests;

public class SemVerTests
{
    [Fact]
    public void Version_1_0_10_es_posterior_a_1_0_9()
    {
        Assert.True(SemVer.Parse("1.0.10") > SemVer.Parse("1.0.9"));
        Assert.True(SemVer.Parse("1.10.0") > SemVer.Parse("1.9.9"));
        Assert.True(SemVer.Parse("2.0.0") > SemVer.Parse("1.99.99"));
    }

    [Fact]
    public void Una_version_final_es_posterior_a_su_prerelease()
    {
        Assert.True(SemVer.Parse("1.0.0") > SemVer.Parse("1.0.0-rc.1"));
        Assert.True(SemVer.Parse("1.0.0-rc.2") > SemVer.Parse("1.0.0-rc.1"));
        Assert.True(SemVer.Parse("1.0.0-rc.10") > SemVer.Parse("1.0.0-rc.9"));
        Assert.True(SemVer.Parse("1.0.0-beta") > SemVer.Parse("1.0.0-alpha.1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.0")]
    [InlineData("1.0.x")]
    [InlineData("01.0.0")]
    [InlineData("1.0.0.0")]
    [InlineData("v")]
    [InlineData("1.0.99999999999")]
    public void Rechaza_versiones_mal_formadas(string text) => Assert.False(SemVer.TryParse(text, out _));

    [Fact]
    public void Acepta_prefijo_v_y_metadatos_de_compilacion()
    {
        Assert.True(SemVer.TryParse("v1.2.3", out var v));
        Assert.Equal(new SemVer(1, 2, 3), v);
        Assert.True(SemVer.TryParse("1.2.3+build.5", out var w));
        Assert.Equal(0, v.CompareTo(w));
    }

    [Theory]
    [InlineData("v1.0.3", true)]
    [InlineData("v1.0.10", true)]
    [InlineData("android-v1.0.3", false)]
    [InlineData("v1.0.3-beta.1", false)]
    [InlineData("1.0.3", false)]
    [InlineData("windows-v1.0.3", false)]
    public void Solo_las_etiquetas_vX_Y_Z_son_ediciones_estables_de_Windows(string tag, bool esperado) =>
        Assert.Equal(esperado, ReleaseNaming.TryParseWindowsStableTag(tag, out _));
}

public class SafePathTests
{
    [Theory]
    [InlineData("Codigo4DistritoSur.exe")]
    [InlineData("Codigo4DistritoSur_Data/StreamingAssets/aa/ciudad.bundle")]
    [InlineData("a/b/c.d.e")]
    public void Acepta_rutas_relativas_normales(string path) => Assert.True(SafePath.TryNormalize(path, out _));

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("a/../../evil.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/system32/x.dll")]
    [InlineData("C:\\Windows\\x.dll")]
    [InlineData("a\\b.txt")]
    [InlineData("a//b.txt")]
    [InlineData("./a.txt")]
    [InlineData("a/./b.txt")]
    [InlineData("file.txt:stream")]
    [InlineData("NUL")]
    [InlineData("dir/con.txt")]
    [InlineData("LPT1.log")]
    [InlineData("trailing.")]
    [InlineData("trailing /x")]
    [InlineData(".c4/install.json")]
    [InlineData(".C4/journal.json")]
    [InlineData("")]
    public void Rechaza_rutas_peligrosas(string path) => Assert.False(SafePath.TryNormalize(path, out _));

    [Fact]
    public void ResolveInside_nunca_sale_de_la_instalacion()
    {
        var root = Path.Combine(Path.GetTempPath(), "c4-root");
        Assert.StartsWith(Path.GetFullPath(root), SafePath.ResolveInside(root, "a/b.txt"), StringComparison.OrdinalIgnoreCase);
        Assert.Throws<InvalidDataException>(() => SafePath.ResolveInside(root, "../x"));
    }
}

public class ManifestTests
{
    private static DistributionManifest Valid(params ManifestFile[] files) => new()
    {
        Game = Manifest.GameId, Version = "1.0.3", Platform = Manifest.PlatformWindows, Channel = Manifest.ChannelStable,
        Date = DateTimeOffset.UtcNow, Files = files.Length > 0 ? files.ToList() : new() { File("a.bin", 1) },
    };

    private static ManifestFile File(string path, int seed)
    {
        var data = Data.Bytes(seed, 10);
        var sha = Hashing.Sha256Hex(data);
        return new ManifestFile(path, data.Length, sha, ManifestBuilder.BlobId(sha));
    }

    [Fact]
    public void Ida_y_vuelta_conserva_el_inventario()
    {
        var m = Valid(File("a.bin", 1), File("dir/b.bin", 2));
        var back = Manifest.Parse(Manifest.Serialize(m));
        Assert.Equal(m.Files, back.Files);
        Assert.Equal("1.0.3", back.Version);
    }

    [Fact]
    public void Rechaza_otro_juego_otra_plataforma_otro_canal_y_prereleases()
    {
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(new DistributionManifest { Game = "OtroJuego", Version = "1.0.3", Platform = Manifest.PlatformWindows, Channel = Manifest.ChannelStable, Files = { File("a", 1) } }));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(new DistributionManifest { Game = Manifest.GameId, Version = "1.0.3", Platform = "android-arm64", Channel = Manifest.ChannelStable, Files = { File("a", 1) } }));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(new DistributionManifest { Game = Manifest.GameId, Version = "1.0.3", Platform = Manifest.PlatformWindows, Channel = "beta", Files = { File("a", 1) } }));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(new DistributionManifest { Game = Manifest.GameId, Version = "1.0.3-rc.1", Platform = Manifest.PlatformWindows, Channel = Manifest.ChannelStable, Files = { File("a", 1) } }));
    }

    [Fact]
    public void Rechaza_rutas_repetidas_sin_importar_mayusculas_y_archivo_que_es_carpeta()
    {
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(File("A.bin", 1), File("a.BIN", 2))));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(File("lib", 1), File("lib/x.dll", 2))));
    }

    [Fact]
    public void Rechaza_hash_tamano_y_descarga_invalidos_o_contradictorios()
    {
        var f = File("a.bin", 1);
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(f with { Sha256 = "XYZ" })));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(f with { Size = -1 })));
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(f with { DownloadId = "../x" })));
        // el mismo identificador no puede apuntar a dos contenidos distintos
        Assert.Throws<InvalidDataException>(() => Manifest.Validate(Valid(f, File("b.bin", 2) with { DownloadId = f.DownloadId })));
    }
}

public class SigningTests
{
    [Fact]
    public void La_firma_valida_solo_con_la_clave_correcta_y_el_contenido_exacto()
    {
        var (priv, pub) = ManifestSigning.GenerateKeyPair();
        var (_, otherPub) = ManifestSigning.GenerateKeyPair();
        var data = Encoding.UTF8.GetBytes("{\"version\":\"1.0.3\"}");
        var sig = ManifestSigning.Sign(data, priv);

        Assert.True(ManifestSigning.Verify(data, sig, pub));
        Assert.False(ManifestSigning.Verify(data, sig, otherPub));

        var tampered = (byte[])data.Clone();
        tampered[5] ^= 1;
        Assert.False(ManifestSigning.Verify(tampered, sig, pub));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("no-es-base64", "tampoco")]
    public void Entradas_basura_dan_falso_sin_excepciones(string sig, string key) =>
        Assert.False(ManifestSigning.Verify(new byte[] { 1, 2, 3 }, sig, key));
}
