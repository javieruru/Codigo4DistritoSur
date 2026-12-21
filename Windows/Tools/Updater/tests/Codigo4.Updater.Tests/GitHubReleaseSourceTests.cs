using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Codigo4.Updater;

namespace Codigo4.Updater.Tests;

/// <summary>Servidor HTTP local con la forma de la API de GitHub Releases. No sale a internet.</summary>
internal sealed class FakeGitHubServer : IDisposable
{
    private readonly HttpListener _listener = new();
    public string Base { get; }
    public Dictionary<string, (int Status, byte[] Body)> Routes { get; } = new();
    public List<string> Hits { get; } = new();

    public FakeGitHubServer()
    {
        var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        var port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();
        Base = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add(Base + "/");
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); }
                catch (Exception) { break; }
                var path = ctx.Request.Url!.PathAndQuery;
                lock (Hits) Hits.Add(path);
                var (status, body) = Routes.TryGetValue(path, out var r) ? r : (404, Encoding.UTF8.GetBytes("{}"));
                ctx.Response.StatusCode = status;
                await ctx.Response.OutputStream.WriteAsync(body);
                ctx.Response.Close();
            }
        });
    }

    public void Json(string path, string json, int status = 200) => Routes[path] = (status, Encoding.UTF8.GetBytes(json));
    public void Bytes(string path, byte[] data) => Routes[path] = (200, data);

    public string Release(string tag, bool draft = false, bool prerelease = false, bool withSignature = true)
    {
        var assets = new List<object>
        {
            new { id = 1, name = ReleaseAssets.Manifest, size = 8, browser_download_url = $"{Base}/dl/{tag}/{ReleaseAssets.Manifest}" },
        };
        if (withSignature)
            assets.Add(new { id = 2, name = ReleaseAssets.Signature, size = 3, browser_download_url = $"{Base}/dl/{tag}/{ReleaseAssets.Signature}" });
        return JsonSerializer.Serialize(new { tag_name = tag, draft, prerelease, assets });
    }

    public void Dispose() => _listener.Close();
}

public class GitHubReleaseSourceTests
{
    private static GitHubReleaseSource Source(FakeGitHubServer s) => new(new HttpClient(), "o", "r", s.Base);

    [Fact]
    public async Task Si_la_ultima_no_es_de_Windows_elige_la_estable_correcta_de_la_lista()
    {
        using var s = new FakeGitHubServer();
        s.Json("/repos/o/r/releases/latest", s.Release("android-v2.0.0"));
        s.Json("/repos/o/r/releases?per_page=50", "[" + string.Join(",",
            s.Release("android-v2.0.0"),                       // otra plataforma
            s.Release("v1.0.12", draft: true),                 // borrador
            s.Release("v1.0.11-beta.1", prerelease: true),     // versión de prueba
            s.Release("v1.0.11", withSignature: false),        // publicación incompleta
            s.Release("v1.0.9"),
            s.Release("v1.0.10"),                              // ← la correcta (1.0.10 > 1.0.9)
            s.Release("v1.0.3")) + "]");

        var release = await Source(s).GetLatestStableWindowsAsync(CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal("v1.0.10", release.Tag);
        Assert.Equal(SemVer.Parse("1.0.10"), release.Version);
    }

    [Fact]
    public async Task Si_la_ultima_ya_es_de_Windows_no_pide_la_lista()
    {
        using var s = new FakeGitHubServer();
        s.Json("/repos/o/r/releases/latest", s.Release("v1.0.3"));

        var release = await Source(s).GetLatestStableWindowsAsync(CancellationToken.None);

        Assert.Equal("v1.0.3", release!.Tag);
        Assert.Single(s.Hits);
    }

    [Fact]
    public async Task Sin_ediciones_publicadas_devuelve_null()
    {
        using var s = new FakeGitHubServer();   // todo da 404
        Assert.Null(await Source(s).GetLatestStableWindowsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Descarga_manifiesto_y_firma_de_la_edicion()
    {
        using var s = new FakeGitHubServer();
        s.Json("/repos/o/r/releases/latest", s.Release("v1.0.3"));
        s.Bytes("/dl/v1.0.3/manifest.json", Encoding.UTF8.GetBytes("MANIFEST"));
        s.Bytes("/dl/v1.0.3/manifest.json.sig", Encoding.UTF8.GetBytes("SIG"));
        var src = Source(s);

        var release = (await src.GetLatestStableWindowsAsync(CancellationToken.None))!;

        Assert.Equal("MANIFEST", Encoding.UTF8.GetString(await src.GetAssetBytesAsync(release, ReleaseAssets.Manifest, CancellationToken.None)));
        Assert.Equal("SIG", Encoding.UTF8.GetString(await src.GetAssetBytesAsync(release, ReleaseAssets.Signature, CancellationToken.None)));
        await Assert.ThrowsAsync<HttpRequestException>(() => src.GetAssetBytesAsync(release, "blob-inexistente", CancellationToken.None));
    }

    [Fact]
    public void Solo_acepta_HTTPS_salvo_en_la_propia_maquina()
    {
        Assert.Throws<HttpRequestException>(() => new GitHubReleaseSource(new HttpClient(), "o", "r", "http://ejemplo.com"));
        _ = new GitHubReleaseSource(new HttpClient(), "o", "r", "https://api.github.com");
        _ = new GitHubReleaseSource(new HttpClient(), "o", "r", "http://127.0.0.1:5000");
    }

    [Fact]
    public async Task Un_error_del_servidor_se_trata_como_falla_de_red_y_no_como_version()
    {
        using var s = new FakeGitHubServer();
        s.Json("/repos/o/r/releases/latest", "{}", status: 500);
        await Assert.ThrowsAsync<HttpRequestException>(() => Source(s).GetLatestStableWindowsAsync(CancellationToken.None));
    }
}
