using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Codigo4.Updater;

/// <summary>
/// Lee GitHub Releases (o un servicio con la misma forma). Solo HTTPS, salvo en la propia máquina (pruebas).
/// El token, si existe, viene del entorno, se usa únicamente contra el host de la API y no se guarda.
/// </summary>
public sealed class GitHubReleaseSource : IDistributionSource
{
    private readonly HttpClient _http;
    private readonly Uri _api;
    private readonly string _owner;
    private readonly string _repo;
    private readonly string? _token;

    public GitHubReleaseSource(HttpClient http, string owner, string repo,
        string apiBase = "https://api.github.com", string? token = null)
    {
        _http = http;
        _owner = owner;
        _repo = repo;
        _api = new Uri(apiBase.TrimEnd('/'));
        _token = string.IsNullOrWhiteSpace(token) ? null : token;
        EnsureSecure(_api);
    }

    public async Task<ReleaseInfo?> GetLatestStableWindowsAsync(CancellationToken ct)
    {
        // 1) /releases/latest: ya excluye borradores y prereleases. Puede ser de otra plataforma.
        using (var resp = await SendAsync(Api($"/repos/{_owner}/{_repo}/releases/latest"), json: true, ct))
        {
            if (resp.StatusCode != HttpStatusCode.NotFound)
            {
                resp.EnsureSuccessStatusCode();
                using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                var info = Parse(doc.RootElement);
                if (info is not null) return info;
            }
        }

        // 2) La última no es de Windows: se recorre la lista y se elige la estable de Windows más nueva.
        using var listResp = await SendAsync(Api($"/repos/{_owner}/{_repo}/releases?per_page=50"), json: true, ct);
        if (listResp.StatusCode == HttpStatusCode.NotFound) return null;
        listResp.EnsureSuccessStatusCode();
        using var list = await JsonDocument.ParseAsync(await listResp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

        ReleaseInfo? best = null;
        foreach (var el in list.RootElement.EnumerateArray())
        {
            var candidate = Parse(el);
            if (candidate is not null && (best is null || candidate.Version > best.Version)) best = candidate;
        }
        return best;
    }

    public async Task<byte[]> GetAssetBytesAsync(ReleaseInfo release, string assetName, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await DownloadAssetAsync(release, assetName, ms, null, ct);
        return ms.ToArray();
    }

    public async Task DownloadAssetAsync(ReleaseInfo release, string assetName, Stream destination,
        IProgress<long>? received, CancellationToken ct)
    {
        var asset = release.Assets.FirstOrDefault(a => a.Name == assetName)
            ?? throw new HttpRequestException($"La edición {release.Tag} no incluye '{assetName}'.");

        var viaApi = _token is not null || asset.DownloadUrl is null;
        var url = viaApi ? Api($"/repos/{_owner}/{_repo}/releases/assets/{asset.Id}") : new Uri(asset.DownloadUrl!);
        EnsureSecure(url);

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Codigo4-Launcher");
        if (viaApi) req.Headers.Accept.ParseAdd("application/octet-stream");
        if (_token is not null && url.Host == _api.Host) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        await using var input = await resp.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[1 << 16];
        long total = 0;
        int n;
        while ((n = await input.ReadAsync(buffer, ct)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, n), ct);
            total += n;
            received?.Report(total);
        }
    }

    /// <summary>Convierte un release en ReleaseInfo si es una edición estable, completa y de Windows. Si no, null.</summary>
    internal static ReleaseInfo? Parse(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (el.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
        if (el.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) return null;
        if (!el.TryGetProperty("tag_name", out var t) || t.ValueKind != JsonValueKind.String) return null;

        var tag = t.GetString();
        if (!ReleaseNaming.TryParseWindowsStableTag(tag, out var version)) return null;

        var assets = new List<ReleaseAsset>();
        if (el.TryGetProperty("assets", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in arr.EnumerateArray())
            {
                var name = a.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (string.IsNullOrEmpty(name)) continue;
                var size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sv) ? sv : 0;
                var id = a.TryGetProperty("id", out var i) && i.TryGetInt64(out var iv) ? iv : 0;
                var url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                assets.Add(new ReleaseAsset(name, size, id, url));
            }
        }

        // Una edición sin manifiesto firmado es una publicación incompleta: no se ofrece.
        if (!assets.Any(a => a.Name == ReleaseAssets.Manifest) || !assets.Any(a => a.Name == ReleaseAssets.Signature)) return null;
        return new ReleaseInfo(tag!, version, assets);
    }

    private Uri Api(string path) => new(_api, path);

    private async Task<HttpResponseMessage> SendAsync(Uri url, bool json, CancellationToken ct)
    {
        EnsureSecure(url);
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Codigo4-Launcher");
        if (json)
        {
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            req.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        }
        if (_token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private static void EnsureSecure(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps && !(url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
            throw new HttpRequestException($"Solo se permite HTTPS (recibido: {url.Scheme}).");
    }
}
