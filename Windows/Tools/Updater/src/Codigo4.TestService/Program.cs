using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Codigo4.Updater;

// Servicio LOCAL de pruebas: imita lo mínimo de GitHub Releases (releases/latest, releases y descarga de assets)
// sirviendo carpetas armadas por Codigo4.ReleaseTool. NO es GitHub: sirve para probar el iniciador sin red ni credenciales.
//
// Variables de entorno:
//   C4_TEST_ROOT   Carpeta con una subcarpeta por edición (v0.1.0, v0.1.1…), cada una con manifest.json, .sig y blobs. (obligatoria)
//   C4_TEST_PORT   Puerto en 127.0.0.1 (por defecto 5199)
//   C4_TEST_OWNER / C4_TEST_REPO   Dueño y repositorio simulados (por defecto javieruru / Codigo4DistritoSur)
//   C4_TEST_TOKEN  Si se define, exige "Authorization: Bearer <token>" (simula un repositorio privado)
//
// El iniciador se apunta acá con C4_UPDATE_API=http://127.0.0.1:<puerto> y, solo para pruebas, C4_TEST_MODE=1 + C4_TEST_TRUSTED_KEY.

var root = Environment.GetEnvironmentVariable("C4_TEST_ROOT");
if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
{
    Console.Error.WriteLine("Falta C4_TEST_ROOT (carpeta con las ediciones de prueba).");
    return 1;
}
root = Path.GetFullPath(root);
var port = int.TryParse(Environment.GetEnvironmentVariable("C4_TEST_PORT"), out var p) ? p : 5199;
var owner = Environment.GetEnvironmentVariable("C4_TEST_OWNER") ?? "javieruru";
var repo = Environment.GetEnvironmentVariable("C4_TEST_REPO") ?? "Codigo4DistritoSur";
var token = Environment.GetEnvironmentVariable("C4_TEST_TOKEN");
var baseUrl = $"http://127.0.0.1:{port}";

var listener = new HttpListener();
listener.Prefixes.Add(baseUrl + "/");
listener.Start();
Console.WriteLine($"Servicio local de pruebas en {baseUrl}/ sirviendo {root}");
Console.Out.Flush();

var tagPattern = new Regex(@"^v\d+\.\d+\.\d+$");
var assetPattern = new Regex(@"^[A-Za-z0-9._-]{1,128}$");

while (listener.IsListening)
{
    HttpListenerContext ctx;
    try { ctx = await listener.GetContextAsync(); }
    catch (Exception) { break; }

    var path = ctx.Request.Url!.AbsolutePath;
    var query = ctx.Request.Url.Query;
    Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} GET {path}{query}");
    Console.Out.Flush();

    try
    {
        if (token is not null && ctx.Request.Headers["Authorization"] != $"Bearer {token}")
        {
            Reply(ctx, 401, "{\"message\":\"Bad credentials\"}");
            continue;
        }

        var releases = Releases();
        if (path == $"/repos/{owner}/{repo}/releases/latest")
        {
            if (releases.Count == 0) Reply(ctx, 404, "{\"message\":\"Not Found\"}");
            else Reply(ctx, 200, JsonSerializer.Serialize(ToJson(releases.OrderByDescending(r => SemVer.Parse(r.Tag)).First())));
        }
        else if (path == $"/repos/{owner}/{repo}/releases")
        {
            Reply(ctx, 200, JsonSerializer.Serialize(releases.OrderByDescending(r => SemVer.Parse(r.Tag)).Select(ToJson)));
        }
        else if (path.StartsWith("/dl/", StringComparison.Ordinal))
        {
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 3 && tagPattern.IsMatch(parts[1]) && assetPattern.IsMatch(parts[2]) && File.Exists(Path.Combine(root, parts[1], parts[2])))
            {
                var bytes = await File.ReadAllBytesAsync(Path.Combine(root, parts[1], parts[2]));
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/octet-stream";
                ctx.Response.ContentLength64 = bytes.Length;
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            }
            else Reply(ctx, 404, "{\"message\":\"Not Found\"}");
        }
        else Reply(ctx, 404, "{\"message\":\"Not Found\"}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine("Error atendiendo la solicitud: " + ex.Message);
        try { ctx.Response.Abort(); } catch (Exception) { }
    }
}
return 0;

// ── ayudantes ──

List<(string Tag, string Dir)> Releases()
{
    var list = new List<(string, string)>();
    foreach (var dir in Directory.EnumerateDirectories(root))
    {
        var tag = Path.GetFileName(dir);
        if (tagPattern.IsMatch(tag)) list.Add((tag, dir));
    }
    return list;
}

object ToJson((string Tag, string Dir) r)
{
    var assets = Directory.EnumerateFiles(r.Dir).Select((f, i) => new
    {
        id = i + 1,
        name = Path.GetFileName(f),
        size = new FileInfo(f).Length,
        browser_download_url = $"{baseUrl}/dl/{r.Tag}/{Path.GetFileName(f)}",
    }).ToArray();
    return new { tag_name = r.Tag, draft = false, prerelease = false, assets };
}

static void Reply(HttpListenerContext ctx, int status, string json)
{
    var bytes = Encoding.UTF8.GetBytes(json);
    ctx.Response.StatusCode = status;
    ctx.Response.ContentType = "application/json";
    ctx.Response.ContentLength64 = bytes.Length;
    ctx.Response.OutputStream.Write(bytes);
    ctx.Response.Close();
}
