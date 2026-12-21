using System.Diagnostics;
using Codigo4.Launcher;
using Codigo4.Updater;

return await LauncherApp.RunAsync(args);

namespace Codigo4.Launcher
{
    /// <summary>
    /// Iniciador liviano: comprueba la versión, actualiza solo lo que cambió y abre el juego.
    /// Opciones: --install-dir &lt;ruta&gt;  --repair  --manual  --check-only  --no-update
    /// Entorno: C4_UPDATE_API, C4_UPDATE_OWNER, C4_UPDATE_REPO, C4_UPDATE_TOKEN (opcional).
    /// C4_TEST_MODE=1 permite además C4_TEST_TRUSTED_KEY (solo para el servicio local de pruebas).
    /// </summary>
    internal static class LauncherApp
    {
        private const string GameExe = "Codigo4DistritoSur.exe";
        private const string GameProcess = "Codigo4DistritoSur";

        public static async Task<int> RunAsync(string[] args)
        {
            var installDir = Path.GetFullPath(ArgValue(args, "--install-dir") ?? AppContext.BaseDirectory);
            var repair = args.Contains("--repair");
            var manual = args.Contains("--manual") || repair;
            var checkOnly = args.Contains("--check-only");
            var noUpdate = args.Contains("--no-update");

            var key = TrustedKey.PublicKeySpkiBase64;
            if (Environment.GetEnvironmentVariable("C4_TEST_MODE") == "1")
                key = Environment.GetEnvironmentVariable("C4_TEST_TRUSTED_KEY") ?? key;

            using var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(8) })
            {
                Timeout = TimeSpan.FromMinutes(10),
            };
            var source = new GitHubReleaseSource(
                http,
                Environment.GetEnvironmentVariable("C4_UPDATE_OWNER") ?? "javieruru",
                Environment.GetEnvironmentVariable("C4_UPDATE_REPO") ?? "Codigo4DistritoSur",
                Environment.GetEnvironmentVariable("C4_UPDATE_API") ?? "https://api.github.com",
                Environment.GetEnvironmentVariable("C4_UPDATE_TOKEN"));

            var engine = new UpdateEngine(source,
                new UpdateOptions { InstallRoot = installDir, TrustedPublicKey = key },
                new DirectConsoleProgress());

            // 1) Siempre primero: completar o deshacer lo que haya quedado a medias.
            var recovery = engine.RecoverOnStartup();
            if (recovery.InterruptedUpdateRolledBack) Console.WriteLine("Se deshizo una actualización interrumpida. Se conservó la versión anterior.");
            if (recovery.RolledBackVersion is not null) Console.WriteLine($"La {recovery.RolledBackVersion} no llegó al menú: se volvió a la versión anterior.");

            // 2) Actualizar, salvo que no corresponda.
            if (noUpdate)
            {
                Console.WriteLine("Actualización omitida (--no-update).");
            }
            else if (IsDevelopmentFolder(installDir))
            {
                Console.WriteLine("Esta carpeta es un proyecto de Unity de desarrollo: el actualizador no la toca.");
            }
            else if (Process.GetProcessesByName(GameProcess).Length > 0)
            {
                Console.WriteLine("El juego ya está abierto: no se interrumpe la partida para actualizar.");
            }
            else if (string.IsNullOrWhiteSpace(key))
            {
                Console.WriteLine("No hay clave de confianza configurada: no se aceptan actualizaciones. Se abre la versión instalada.");
            }
            else
            {
                var result = repair ? await engine.RepairAsync() : await engine.CheckAndUpdateAsync(manual);
                Console.WriteLine();
                PrintResult(result);
            }

            if (checkOnly) return 0;

            // 3) Abrir el juego instalado.
            var exe = Path.Combine(installDir, GameExe);
            if (!File.Exists(exe))
            {
                Console.Error.WriteLine($"No se encontró {GameExe} en {installDir}.");
                return 2;
            }

            engine.MarkLaunchAttempt();
            var startInfo = new ProcessStartInfo(exe) { WorkingDirectory = installDir, UseShellExecute = false };
            // Solo en pruebas (C4_TEST_MODE=1): argumentos para el juego, p. ej. "-batchmode -nographics --c4-autoquit".
            if (Environment.GetEnvironmentVariable("C4_TEST_MODE") == "1")
                startInfo.Arguments = Environment.GetEnvironmentVariable("C4_GAME_ARGS") ?? "";
            using var game = Process.Start(startInfo);
            if (Environment.GetEnvironmentVariable("C4_TEST_MODE") == "1" && game is not null)
            {
                game.WaitForExit(); // en pruebas se espera, para poder comprobar el resultado
                Console.WriteLine($"El juego terminó con código {game.ExitCode}.");
            }
            return 0;
        }

        private static void PrintResult(UpdateResult r)
        {
            var current = r.InstalledVersion ?? "—";
            switch (r.Outcome)
            {
                case UpdateOutcome.Failed:
                    Console.WriteLine($"No se pudo actualizar ({r.Failure}): {r.Message}");
                    Console.WriteLine("Se sigue con la instalación anterior.");
                    break;
                case UpdateOutcome.Updated:
                case UpdateOutcome.Repaired:
                    Console.WriteLine($"{r.Message} Archivos analizados: {r.FilesAnalyzed}. Descargados: {r.BlobsDownloaded} ({r.BytesDownloaded / 1048576.0:F1} MB).");
                    break;
                case UpdateOutcome.UpToDate:
                    // Misma versión: se abre el menú en silencio, sin ventana de «Ya estás actualizado».
                    break;
                default:
                    Console.WriteLine($"{r.Message} (instalada: {current})");
                    break;
            }
        }

        // La carpeta de desarrollo de Unity nunca se actualiza.
        private static bool IsDevelopmentFolder(string dir) =>
            Directory.Exists(Path.Combine(dir, "Assets")) &&
            File.Exists(Path.Combine(dir, "ProjectSettings", "ProjectVersion.txt"));

        private static string? ArgValue(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private sealed class DirectConsoleProgress : IProgress<UpdateProgress>
        {
            private DateTime _last = DateTime.MinValue;

            public void Report(UpdateProgress p)
            {
                if (p.Phase is UpdatePhase.Checking or UpdatePhase.Done) return;
                if (DateTime.UtcNow - _last < TimeSpan.FromMilliseconds(150)) return;
                _last = DateTime.UtcNow;

                var text = p.Phase switch
                {
                    UpdatePhase.Scanning => $"Versión {p.CurrentVersion ?? "—"} → {p.NewVersion}  ·  Analizando {p.FilesAnalyzed}/{p.FilesTotal} archivos",
                    UpdatePhase.Downloading => $"Versión {p.CurrentVersion ?? "—"} → {p.NewVersion}  ·  Descargando {p.FilesDownloaded}/{p.FilesToDownload}  ·  " +
                                               $"{p.BytesDone / 1048576.0:F1}/{p.BytesTotal / 1048576.0:F1} MB  ·  {p.BytesPerSecond / 1048576.0:F1} MB/s",
                    _ => $"Versión {p.CurrentVersion ?? "—"} → {p.NewVersion}  ·  Instalando…",
                };
                Console.Write("\r" + text.PadRight(100));
            }
        }
    }
}
