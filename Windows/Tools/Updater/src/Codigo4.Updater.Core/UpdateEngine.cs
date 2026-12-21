using System.Diagnostics;
using System.Text.Json;

namespace Codigo4.Updater;

public enum UpdateOutcome
{
    /// <summary>Misma versión (o sin ediciones publicadas). No se tocó el disco.</summary>
    UpToDate,
    /// <summary>Lo publicado es anterior a lo instalado: se conserva lo instalado.</summary>
    NewerInstalledKept,
    Updated,
    /// <summary>Reparación manual que reemplazó archivos dañados o ausentes.</summary>
    Repaired,
    /// <summary>Sin conexión o sin respuesta a tiempo: se puede jugar con lo instalado.</summary>
    OfflineKeptInstalled,
    /// <summary>Esa versión falló antes del menú y no se reintenta sola.</summary>
    SkippedBadVersion,
    /// <summary>La versión nueva todavía no llegó al menú: no se apilan actualizaciones.</summary>
    PendingConfirmation,
    Failed,
}

public enum UpdateFailure
{
    None,
    SignatureInvalid,
    ManifestInvalid,
    ManifestMismatch,
    DownloadFailed,
    DownloadCorrupt,
    NotEnoughSpace,
    FilesInUse,
    Cancelled,
}

public enum UpdatePhase { Checking, Scanning, Downloading, Applying, Done }

public sealed record UpdateProgress(
    UpdatePhase Phase, string? CurrentVersion, string? NewVersion,
    int FilesAnalyzed, int FilesTotal, int FilesToDownload, int FilesDownloaded,
    long BytesDone, long BytesTotal, double BytesPerSecond);

public sealed record UpdateResult
{
    public UpdateOutcome Outcome { get; init; }
    public UpdateFailure Failure { get; init; }
    public string? InstalledVersion { get; init; }
    public string? RemoteVersion { get; init; }
    public int FilesAnalyzed { get; init; }
    public int FilesToReplace { get; init; }
    public int BlobsToDownload { get; init; }
    public int BlobsDownloaded { get; init; }
    public long BytesDownloaded { get; init; }
    public IReadOnlyList<string> Replaced { get; init; } = [];
    public IReadOnlyList<string> RemovedObsolete { get; init; } = [];
    public string Message { get; init; } = "";
}

public sealed class UpdateOptions
{
    public required string InstallRoot { get; init; }
    /// <summary>Clave pública de confianza (SPKI en Base64). Vacía = no se acepta ninguna actualización.</summary>
    public required string TrustedPublicKey { get; init; }
    public TimeSpan CheckTimeout { get; init; } = TimeSpan.FromSeconds(8);
    public int DownloadRetries { get; init; } = 3;
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(400);
    public int LockRetries { get; init; } = 5;
    public long SpaceMarginBytes { get; init; } = 64L * 1024 * 1024;
    /// <summary>Aperturas de la versión nueva sin llegar al menú antes de volver a la anterior.</summary>
    public int MaxUnconfirmedLaunches { get; init; } = 2;
    /// <summary>Espacio libre del volumen de la instalación. Reemplazable para pruebas.</summary>
    public Func<string, long>? FreeSpaceProvider { get; init; }
}

public sealed class RecoveryReport
{
    public bool RolledForward { get; set; }
    public bool InterruptedUpdateRolledBack { get; set; }
    public string? ConfirmedVersion { get; set; }
    public string? RolledBackVersion { get; set; }
}

public sealed class UpdateEngine
{
    private readonly IDistributionSource _source;
    private readonly UpdateOptions _o;
    private readonly IProgress<UpdateProgress>? _progress;
    private readonly string _root;

    public InstallStore Store { get; }

    public UpdateEngine(IDistributionSource source, UpdateOptions options, IProgress<UpdateProgress>? progress = null)
    {
        _source = source;
        _o = options;
        _progress = progress;
        _root = Path.GetFullPath(options.InstallRoot);
        Store = new InstallStore(_root);
    }

    // ───────────────────────── Recuperación al arrancar ─────────────────────────

    /// <summary>
    /// Se llama siempre al abrir, antes de consultar nada: completa o deshace una actualización interrumpida,
    /// confirma una versión que llegó al menú y vuelve a la anterior si la nueva falló antes del menú.
    /// </summary>
    public RecoveryReport RecoverOnStartup()
    {
        var report = new RecoveryReport();
        var state = Store.Load();

        var journal = Store.LoadJournal();
        if (journal is not null)
        {
            if (state.Version == journal.TargetVersion)
            {
                report.RolledForward = true; // el estado ya quedó guardado: solo faltaba borrar el diario
            }
            else
            {
                var backup = Store.BackupDirFor(journal.TargetVersion);
                var plan = Store.LoadPlan(backup);
                if (plan is not null) RestoreFiles(plan, backup);
                DeleteDirQuiet(backup);
                report.InterruptedUpdateRolledBack = true;
            }
            Store.DeleteJournal();
        }

        state = Store.Load();
        if (state.Pending is { } pending)
        {
            if (Store.IsConfirmed(pending.Version))
            {
                DeleteDirQuiet(Store.BackupDirFor(pending.Version));
                Store.DeleteConfirmFlag(pending.Version);
                state.Pending = null;
                Store.Save(state);
                report.ConfirmedVersion = pending.Version;
            }
            else if (pending.Attempts >= _o.MaxUnconfirmedLaunches)
            {
                var backup = Store.BackupDirFor(pending.Version);
                var plan = Store.LoadPlan(backup);
                if (plan is not null)
                {
                    RestoreFiles(plan, backup);
                    state.ManagedFiles = plan.PreviousManagedFiles;
                }
                state.Version = pending.PreviousVersion;
                if (!state.BadVersions.Contains(pending.Version)) state.BadVersions.Add(pending.Version);
                state.Pending = null;
                Store.Save(state);
                DeleteDirQuiet(backup);
                report.RolledBackVersion = pending.Version;
            }
        }

        // Sin versión pendiente, las marcas de confirmación y las carpetas vacías son restos: se limpian.
        if (Store.Load().Pending is null) Store.CleanLeftovers();
        return report;
    }

    /// <summary>El iniciador la llama justo antes de abrir el juego: cuenta la apertura de una versión sin confirmar.</summary>
    public void MarkLaunchAttempt()
    {
        var state = Store.Load();
        if (state.Pending is null) return;
        state.Pending.Attempts++;
        Store.Save(state);
    }

    // ───────────────────────── Flujos públicos ─────────────────────────

    /// <param name="manual">Pedido por el jugador desde Configuración: reintenta aun una versión marcada como fallida.</param>
    public Task<UpdateResult> CheckAndUpdateAsync(bool manual = false, CancellationToken ct = default) =>
        RunAsync(repair: false, manual, ct);

    /// <summary>«Verificar y reparar archivos»: única forma de forzar una revisión completa con versiones iguales.</summary>
    public Task<UpdateResult> RepairAsync(CancellationToken ct = default) =>
        RunAsync(repair: true, manual: true, ct);

    private async Task<UpdateResult> RunAsync(bool repair, bool manual, CancellationToken ct)
    {
        try
        {
            RecoverOnStartup();
            var state = Store.Load();
            if (state.Pending is not null)
                return Make(UpdateOutcome.PendingConfirmation, state.Version, null, null,
                    "La versión nueva todavía no llegó al menú. No se buscan más actualizaciones hasta confirmarla.");

            SemVer? installed = SemVer.TryParse(state.Version, out var iv) ? iv : null;
            Report(UpdatePhase.Checking, state.Version, null, 0, 0, 0, 0, 0, 0, 0);

            ReleaseInfo? latest;
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(_o.CheckTimeout);
                latest = await _source.GetLatestStableWindowsAsync(cts.Token);
            }
            catch (Exception ex) when (IsNetwork(ex, ct))
            {
                return Make(UpdateOutcome.OfflineKeptInstalled, state.Version, null, null,
                    "Sin conexión o sin respuesta del servidor. Podés jugar con la versión instalada.");
            }

            if (latest is null)
                return Make(UpdateOutcome.UpToDate, state.Version, null, null, "No hay ediciones publicadas.");

            if (installed is { } inst)
            {
                var cmp = latest.Version.CompareTo(inst);
                if (cmp < 0)
                    return Make(UpdateOutcome.NewerInstalledKept, state.Version, latest.Version.ToString(), null,
                        "La versión instalada es más nueva que la publicada. No se hace regresión automática.");
                if (cmp == 0 && !repair)
                    return Make(UpdateOutcome.UpToDate, state.Version, latest.Version.ToString(), null, "Ya estás al día.");
                if (cmp > 0 && !manual && !repair && state.BadVersions.Contains(latest.Version.ToString()))
                    return Make(UpdateOutcome.SkippedBadVersion, state.Version, latest.Version.ToString(), null,
                        $"La {latest.Version} falló antes del menú. No se reintenta sola; podés probarla desde Configuración.");
            }

            return await ApplyAsync(latest, state, repair, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Make(UpdateOutcome.Failed, Store.Load().Version, null, null, "Operación cancelada.", UpdateFailure.Cancelled);
        }
    }

    // ───────────────────────── Aplicar una edición ─────────────────────────

    private sealed class Stats
    {
        public int Analyzed, ToReplace, BlobsToDownload, BlobsDownloaded;
        public long BytesDownloaded;
        public readonly List<string> Replaced = new();
        public readonly List<string> Removed = new();
    }

    private async Task<UpdateResult> ApplyAsync(ReleaseInfo release, InstallState state, bool repair, CancellationToken ct)
    {
        var s = new Stats();
        var current = state.Version;
        var remote = release.Version.ToString();
        UpdateResult Fail(UpdateFailure f, string msg) => Make(UpdateOutcome.Failed, current, remote, s, msg, f);

        // 1) Manifiesto firmado de la versión elegida (se salta directo a ella, sin pasar por las intermedias).
        byte[] manifestBytes, sigBytes;
        try
        {
            manifestBytes = await _source.GetAssetBytesAsync(release, ReleaseAssets.Manifest, ct);
            sigBytes = await _source.GetAssetBytesAsync(release, ReleaseAssets.Signature, ct);
        }
        catch (Exception ex) when (IsNetwork(ex, ct))
        {
            return Make(UpdateOutcome.OfflineKeptInstalled, current, remote, s,
                "No se pudo obtener el manifiesto. Podés jugar con la versión instalada.");
        }

        if (!ManifestSigning.Verify(manifestBytes, sigBytes, _o.TrustedPublicKey))
            return Fail(UpdateFailure.SignatureInvalid, "La firma del manifiesto no es válida. No se instaló nada.");

        DistributionManifest manifest;
        try { manifest = Manifest.Parse(manifestBytes); }
        catch (InvalidDataException ex) { return Fail(UpdateFailure.ManifestInvalid, ex.Message); }
        if (manifest.Version != remote)
            return Fail(UpdateFailure.ManifestMismatch, $"El manifiesto es de la {manifest.Version} pero la edición es la {remote}.");

        // 2) Revisar TODOS los archivos administrados del disco contra esa versión.
        var scan = await InstallScanner.ScanAsync(_root, manifest,
            (done, total) => Report(UpdatePhase.Scanning, current, remote, done, total, 0, 0, 0, 0, 0), ct);
        s.Analyzed = scan.Analyzed;
        var problems = scan.Problems.ToList();
        s.ToReplace = problems.Count;

        var newPaths = manifest.Files.Select(f => f.Path).ToList();
        var newSet = new HashSet<string>(newPaths, StringComparer.OrdinalIgnoreCase);
        var obsolete = new List<string>();
        foreach (var p in state.ManagedFiles)
        {
            // Solo lo que figuraba en el inventario anterior validado. Nunca archivos desconocidos.
            if (newSet.Contains(p) || !SafePath.TryNormalize(p, out _)) continue;
            if (File.Exists(SafePath.ResolveInside(_root, p))) obsolete.Add(p);
        }

        var blobs = problems.Select(p => p.File).DistinctBy(f => f.DownloadId).ToList();
        s.BlobsToDownload = blobs.Count;
        var staging = Store.StagingDirFor(remote);

        // 3) Espacio antes de bajar nada.
        var toFetch = blobs.Where(b => !File.Exists(Path.Combine(staging, b.DownloadId))).Sum(b => b.Size);
        if (blobs.Count > 0)
        {
            var needed = toFetch + problems.Sum(p => p.File.Size) + _o.SpaceMarginBytes;
            var free = FreeSpace();
            if (needed > free)
                return Fail(UpdateFailure.NotEnoughSpace,
                    $"Falta espacio en disco: se necesitan {Mb(needed)} MB y hay {Mb(free)} MB libres. No se tocó la instalación.");
        }

        // 4) Descargar a una carpeta temporal y validar cada archivo (tamaño y SHA-256).
        if (blobs.Count > 0)
        {
            Directory.CreateDirectory(staging);
            var totalBytes = blobs.Sum(b => b.Size);
            long doneBytes = 0;
            var watch = Stopwatch.StartNew();

            foreach (var blob in blobs)
            {
                var finalPath = Path.Combine(staging, blob.DownloadId);
                if (await IsValidStagedAsync(finalPath, blob, ct))
                {
                    doneBytes += blob.Size; // ya estaba bajado y verificado (reanudación)
                    ReportDownload(current, remote, s, doneBytes, totalBytes, watch);
                    continue;
                }

                var baseBytes = doneBytes;
                var fail = await DownloadBlobAsync(release, blob, finalPath, received =>
                {
                    ReportDownload(current, remote, s, baseBytes + received, totalBytes, watch);
                }, ct);
                if (fail is not null) return Fail(fail.Value.Failure, fail.Value.Message);

                s.BlobsDownloaded++;
                s.BytesDownloaded += blob.Size;
                doneBytes += blob.Size;
                ReportDownload(current, remote, s, doneBytes, totalBytes, watch);
            }
        }

        // 5) Instalar como un conjunto coherente, con respaldo y diario para poder deshacer.
        Store.DeleteConfirmFlag(remote);
        var backupDir = Store.BackupDirFor(remote);
        DeleteDirQuiet(backupDir);

        var entries = new List<PlanEntry>();
        foreach (var p in problems) entries.Add(new PlanEntry(p.File.Path, p.Problem != FileProblem.Missing));
        foreach (var o in obsolete) entries.Add(new PlanEntry(o, true));

        var plan = new RollbackPlan
        {
            TargetVersion = remote,
            PreviousVersion = state.Version,
            PreviousManagedFiles = state.ManagedFiles.ToList(),
            Entries = entries,
        };

        if (entries.Count > 0)
        {
            Store.SavePlan(backupDir, plan);
            Store.SaveJournal(new Journal(remote));
        }

        try
        {
            Report(UpdatePhase.Applying, current, remote, s.Analyzed, s.Analyzed, blobs.Count, s.BlobsDownloaded, 0, 0, 0);

            foreach (var e in entries)
            {
                var target = SafePath.ResolveInside(_root, e.Path);
                if (File.Exists(target))
                    await MoveWithRetryAsync(target, BackupPath(backupDir, e.Path), ct);
            }

            foreach (var p in problems)
            {
                var target = SafePath.ResolveInside(_root, p.File.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(staging, p.File.DownloadId), target, overwrite: false);
                s.Replaced.Add(p.File.Path);
            }
            s.Removed.AddRange(obsolete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var rollbackNote = "";
            try { RestoreFiles(plan, backupDir); }
            catch (Exception rex) { rollbackNote = $" Además falló la restauración automática ({rex.Message}); se reintentará al abrir."; }
            if (rollbackNote.Length == 0)
            {
                Store.DeleteJournal();
                DeleteDirQuiet(backupDir);
            }
            s.Replaced.Clear();
            s.Removed.Clear();
            return IsDiskFull(ex)
                ? Fail(UpdateFailure.NotEnoughSpace, "Se acabó el espacio en disco al instalar. Se restauró la versión anterior." + rollbackNote)
                : Fail(UpdateFailure.FilesInUse, "Hay archivos en uso (¿el juego está abierto?). Se restauró la versión anterior." + rollbackNote);
        }

        // 6) Punto de confirmación: estado nuevo guardado y recién ahí se borra el diario.
        var changed = entries.Count > 0;
        var sameVersionRepair = repair && state.Version == remote;
        var keepBackup = changed && !sameVersionRepair;

        state.Version = remote;
        state.ManagedFiles = newPaths;
        state.BadVersions.Remove(remote);
        state.Pending = keepBackup ? new PendingState { Version = remote, PreviousVersion = plan.PreviousVersion, Attempts = 0 } : null;
        Store.Save(state);
        Store.DeleteJournal();
        if (!keepBackup) DeleteDirQuiet(backupDir);
        DeleteDirQuiet(staging);

        Report(UpdatePhase.Done, current, remote, s.Analyzed, s.Analyzed, blobs.Count, s.BlobsDownloaded, 0, 0, 0);

        var outcome = sameVersionRepair ? (changed ? UpdateOutcome.Repaired : UpdateOutcome.UpToDate) : UpdateOutcome.Updated;
        var msg = outcome switch
        {
            UpdateOutcome.Repaired => $"Se repararon {s.Replaced.Count} archivos.",
            UpdateOutcome.UpToDate => "Todos los archivos están correctos.",
            _ => $"Actualizado a la {remote}.",
        };
        return Make(outcome, current, remote, s, msg);
    }

    private async Task<(UpdateFailure Failure, string Message)?> DownloadBlobAsync(
        ReleaseInfo release, ManifestFile blob, string finalPath, Action<long> onBytes, CancellationToken ct)
    {
        var part = finalPath + ".part";
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using (var fs = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
                {
                    await _source.DownloadAssetAsync(release, blob.DownloadId, fs, new DirectProgress<long>(onBytes), ct);
                }

                if (new FileInfo(part).Length != blob.Size || await Hashing.Sha256FileAsync(part, ct) != blob.Sha256)
                    throw new InvalidDataException($"El archivo '{blob.Path}' llegó dañado.");

                File.Move(part, finalPath, overwrite: true);
                return null;
            }
            catch (Exception ex) when (IsRetryable(ex, ct))
            {
                TryDelete(part);
                if (IsDiskFull(ex))
                    return (UpdateFailure.NotEnoughSpace, "Se acabó el espacio en disco al descargar. No se tocó la instalación.");
                if (attempt >= _o.DownloadRetries)
                {
                    return ex is InvalidDataException
                        ? (UpdateFailure.DownloadCorrupt, $"El paquete de '{blob.Path}' está dañado (tamaño o SHA-256 no coinciden). No se tocó la instalación.")
                        : (UpdateFailure.DownloadFailed, $"Se interrumpió la descarga de '{blob.Path}'. Lo ya bajado queda guardado y se retoma al reintentar.");
                }
                await Task.Delay(_o.RetryDelay, ct);
            }
        }
    }

    private static async Task<bool> IsValidStagedAsync(string path, ManifestFile blob, CancellationToken ct)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != blob.Size) return false;
        try { return await Hashing.Sha256FileAsync(path, ct) == blob.Sha256; }
        catch (IOException) { return false; }
    }

    // ───────────────────────── Deshacer ─────────────────────────

    private void RestoreFiles(RollbackPlan plan, string backupDir)
    {
        foreach (var e in plan.Entries)
        {
            var target = SafePath.ResolveInside(_root, e.Path);
            var backup = BackupPath(backupDir, e.Path);
            if (File.Exists(backup))
            {
                if (File.Exists(target)) File.Delete(target);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(backup, target);
            }
            else if (!e.HadOriginal && File.Exists(target))
            {
                File.Delete(target); // archivo que creó la actualización y antes no existía
            }
        }
    }

    private async Task MoveWithRetryAsync(string source, string destination, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        for (var i = 0; ; i++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (IOException) when (i < _o.LockRetries)
            {
                await Task.Delay(_o.RetryDelay, ct);
            }
        }
    }

    private static string BackupPath(string backupDir, string relative) =>
        Path.Combine(backupDir, relative.Replace('/', Path.DirectorySeparatorChar));

    // ───────────────────────── Utilidades ─────────────────────────

    private long FreeSpace()
    {
        try
        {
            if (_o.FreeSpaceProvider is not null) return _o.FreeSpaceProvider(_root);
            return new DriveInfo(Path.GetPathRoot(_root)!).AvailableFreeSpace;
        }
        catch (Exception)
        {
            return long.MaxValue; // no se pudo medir (p. ej. ruta de red): se confía en la escritura
        }
    }

    private static bool IsDiskFull(Exception ex) =>
        ex is IOException io && ((io.HResult & 0xFFFF) is 112 or 39);

    private static bool IsNetwork(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or IOException or TimeoutException or JsonException
        || (ex is OperationCanceledException && !ct.IsCancellationRequested);

    private static bool IsRetryable(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or IOException or InvalidDataException or TimeoutException
        || (ex is OperationCanceledException && !ct.IsCancellationRequested);

    private static void DeleteDirQuiet(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (IOException) { /* queda para la próxima limpieza */ }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
    }

    private static long Mb(long bytes) => bytes / (1024 * 1024);

    private void Report(UpdatePhase phase, string? current, string? next, int analyzed, int total,
        int toDownload, int downloaded, long done, long totalBytes, double speed) =>
        _progress?.Report(new UpdateProgress(phase, current, next, analyzed, total, toDownload, downloaded, done, totalBytes, speed));

    private void ReportDownload(string? current, string remote, Stats s, long done, long total, Stopwatch watch)
    {
        var secs = Math.Max(watch.Elapsed.TotalSeconds, 0.001);
        Report(UpdatePhase.Downloading, current, remote, s.Analyzed, s.Analyzed, s.BlobsToDownload, s.BlobsDownloaded, done, total, done / secs);
    }

    private static UpdateResult Make(UpdateOutcome outcome, string? installed, string? remote, Stats? s, string message,
        UpdateFailure failure = UpdateFailure.None) => new()
    {
        Outcome = outcome,
        Failure = failure,
        InstalledVersion = installed,
        RemoteVersion = remote,
        FilesAnalyzed = s?.Analyzed ?? 0,
        FilesToReplace = s?.ToReplace ?? 0,
        BlobsToDownload = s?.BlobsToDownload ?? 0,
        BlobsDownloaded = s?.BlobsDownloaded ?? 0,
        BytesDownloaded = s?.BytesDownloaded ?? 0,
        Replaced = s?.Replaced.ToList() ?? [],
        RemovedObsolete = s?.Removed.ToList() ?? [],
        Message = message,
    };
}
