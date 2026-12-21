using System.Text;
using System.Text.Json;
using Codigo4.Updater;

namespace Codigo4.Updater.Tests;

/// <summary>Pruebas de aceptación del actualizador (sin red: paquetes ficticios y un origen doble).</summary>
public class UpdateEngineTests
{
    // ───────────── 1. Misma versión ─────────────

    [Fact]
    public async Task Misma_version_no_analiza_ni_descarga_nada()
    {
        using var w = new TestWorld();
        var v1 = Data.Small();
        w.Install("1.0.1", v1);
        w.Write("Codigo4DistritoSur_Data/level0", Data.Bytes(99, 800)); // dañado a propósito: si se escaneara, se vería

        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.1", v1, w.PrivateKey));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.UpToDate, r.Outcome);
        Assert.Equal(0, r.FilesAnalyzed);
        Assert.Equal(0, r.BlobsDownloaded);
        Assert.Equal(1, source.LatestCalls);          // solo la consulta mínima de versión
        Assert.Empty(source.ManifestFetches);         // no se bajó el manifiesto completo
        Assert.Empty(source.BlobDownloads);           // ni paquetes
        Assert.False(w.Read("Codigo4DistritoSur_Data/level0").AsSpan().SequenceEqual(v1["Codigo4DistritoSur_Data/level0"])); // nadie lo tocó
    }

    // ───────────── 2. Salto 1.0.1 → 1.0.3 con 100 archivos ─────────────

    [Fact]
    public async Task Salto_1_0_1_a_1_0_3_verifica_100_y_descarga_solo_3()
    {
        using var w = new TestWorld();

        var v1 = new Dictionary<string, byte[]>();
        for (var i = 0; i < 99; i++) v1[$"data/f{i:000}.bin"] = Data.Bytes(i, 200 + i);
        v1["old/legacy.dll"] = Data.Bytes(9000, 150);                    // obsoleto registrado

        var v3 = v1.Where(kv => kv.Key != "old/legacy.dll").ToDictionary(kv => kv.Key, kv => kv.Value);
        v3["data/f000.bin"] = Data.Bytes(7000, 333);                     // 1 modificado
        v3["data/new.bin"] = Data.Bytes(8000, 444);                      // 1 nuevo (ausente en el disco)
        Assert.Equal(100, v3.Count);

        // Disco en 1.0.1: todo igual al v1, salvo f001 dañado (mismo tamaño, bytes distintos).
        w.Install("1.0.1", v1);
        var damaged = (byte[])v1["data/f001.bin"].Clone();
        damaged[10] ^= 0xFF;
        w.Write("data/f001.bin", damaged);
        w.Write("personal/notas.txt", Encoding.UTF8.GetBytes("archivo del jugador"));

        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.2", v1, w.PrivateKey));   // intermedia: no debe instalarse
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, r.Outcome);
        Assert.Equal("1.0.3", r.RemoteVersion);
        Assert.Equal(100, r.FilesAnalyzed);                                    // verificó los 100
        Assert.Equal(3, r.FilesToReplace);
        Assert.Equal(3, r.BlobsDownloaded);                                    // y bajó solo esos tres
        Assert.Equal(3, source.BlobDownloads.Count);
        Assert.Equal(["v1.0.3"], source.ManifestFetches);                      // saltó directo, sin la 1.0.2
        Assert.Equal(["data/f000.bin", "data/f001.bin", "data/new.bin"], r.Replaced.OrderBy(x => x, StringComparer.Ordinal));

        // Los otros 97 ni se reescribieron (la fecha fija sigue intacta).
        var untouched = v3.Keys.Except(["data/f000.bin", "data/f001.bin", "data/new.bin"]).ToList();
        Assert.Equal(97, untouched.Count);
        Assert.All(untouched, p => Assert.Equal(TestWorld.Stamp, w.Stamped(p)));

        Assert.True(w.MatchesExactly(v3));                                     // los 100 coinciden con la 1.0.3
        Assert.False(w.Exists("old/legacy.dll"));                              // el obsoleto registrado se retiró
        Assert.Equal(["old/legacy.dll"], r.RemovedObsolete);
        Assert.True(w.Exists("personal/notas.txt"));                           // el archivo personal quedó
        Assert.True(w.PlayerDataIntact());
    }

    // ───────────── 3. Segunda apertura, reparación manual, 1.0.10 vs 1.0.9 ─────────────

    [Fact]
    public async Task Segunda_apertura_va_directo_al_menu_y_la_reparacion_manual_arregla_un_archivo()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        var v3 = Data.Small(0);
        v3["Codigo4DistritoSur_Data/StreamingAssets/aa/sirena.bundle"] = Data.Bytes(555, 1300);
        w.Install("1.0.1", v1);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));

        var first = await w.Engine(source).CheckAndUpdateAsync();
        Assert.Equal(UpdateOutcome.Updated, first.Outcome);
        Assert.Equal(1, first.BlobsDownloaded);

        // El juego llega al menú y confirma.
        UpdateConfirmation.Confirm(w.Root, "1.0.3");
        var second = new UpdateEngine(source, new UpdateOptions { InstallRoot = w.Root, TrustedPublicKey = w.PublicKey, RetryDelay = TimeSpan.Zero });
        var downloadsBefore = source.BlobDownloads.Count;
        var again = await second.CheckAndUpdateAsync();
        Assert.Equal(UpdateOutcome.UpToDate, again.Outcome);
        Assert.Equal(0, again.FilesAnalyzed);
        Assert.Equal(downloadsBefore, source.BlobDownloads.Count);
        Assert.False(Directory.Exists(second.Store.BackupDirFor("1.0.3")));   // confirmada: se libera el respaldo
        Assert.Null(second.Store.Load().Pending);

        // Reparación manual con versiones iguales: única forma de forzar la revisión completa.
        w.Write("Codigo4DistritoSur_Data/level0", Data.Bytes(77, 800));
        var repair = await second.RepairAsync();
        Assert.Equal(UpdateOutcome.Repaired, repair.Outcome);
        Assert.Equal(4, repair.FilesAnalyzed);
        Assert.Equal(1, repair.BlobsDownloaded);
        Assert.True(w.MatchesExactly(v3));
        Assert.Null(second.Store.Load().Pending);                              // una reparación no deja versión «a confirmar»

        var clean = await second.RepairAsync();                                // sin daños: no reescribe nada
        Assert.Equal(UpdateOutcome.UpToDate, clean.Outcome);
        Assert.Equal(4, clean.FilesAnalyzed);
        Assert.Equal(0, clean.BlobsDownloaded);
    }

    [Fact]
    public async Task La_1_0_10_se_compara_como_posterior_a_la_1_0_9()
    {
        using var w = new TestWorld();
        w.Install("1.0.9", Data.Small(0));
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.9", Data.Small(0), w.PrivateKey));
        source.Releases.Add(FakeRelease.Create("1.0.10", Data.Small(10), w.PrivateKey));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, r.Outcome);
        Assert.Equal("1.0.10", r.RemoteVersion);
        Assert.True(w.MatchesExactly(Data.Small(10)));
    }

    [Fact]
    public async Task Equipo_1_0_3_y_GitHub_1_0_1_conserva_lo_instalado()
    {
        using var w = new TestWorld();
        var v3 = Data.Small(3);
        w.Install("1.0.3", v3);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.1", Data.Small(1), w.PrivateKey));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.NewerInstalledKept, r.Outcome);
        Assert.Empty(source.ManifestFetches);
        Assert.Empty(source.BlobDownloads);
        Assert.True(w.MatchesExactly(v3));
        Assert.Equal("1.0.3", new InstallStore(w.Root).Load().Version);
    }

    // ───────────── 4. Fallos y recuperación ─────────────

    [Fact]
    public async Task Sin_conexion_o_sin_respuesta_a_tiempo_se_puede_jugar_con_lo_instalado()
    {
        using var w = new TestWorld();
        var v1 = Data.Small();
        w.Install("1.0.1", v1);

        var offline = new FakeSource { Offline = true };
        var r1 = await w.Engine(offline).CheckAndUpdateAsync();
        Assert.Equal(UpdateOutcome.OfflineKeptInstalled, r1.Outcome);

        var hang = new FakeSource { Hang = true };                             // el servidor no responde: tiempo de espera corto
        var started = DateTime.UtcNow;
        var r2 = await w.Engine(hang).CheckAndUpdateAsync();
        Assert.Equal(UpdateOutcome.OfflineKeptInstalled, r2.Outcome);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(5));

        Assert.True(w.MatchesExactly(v1));
        Assert.True(w.PlayerDataIntact());
    }

    [Fact]
    public async Task Una_descarga_interrumpida_no_toca_la_instalacion_y_se_retoma_sin_rebajar_lo_ya_verificado()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        var v3 = Data.Small(0);
        v3["Codigo4DistritoSur.exe"] = Data.Bytes(901, 600);
        v3["Codigo4DistritoSur_Data/level0"] = Data.Bytes(902, 850);
        v3["Codigo4DistritoSur_Data/StreamingAssets/aa/sirena.bundle"] = Data.Bytes(903, 1250);
        w.Install("1.0.1", v1);

        var failing = ManifestBuilder.BlobId(Hashing.Sha256Hex(v3["Codigo4DistritoSur_Data/level0"]));
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));
        source.FailBlobs.Add(failing);

        var engine = w.Engine(source);
        var r1 = await engine.CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, r1.Outcome);
        Assert.Equal(UpdateFailure.DownloadFailed, r1.Failure);
        Assert.True(w.MatchesExactly(v1));                                     // la instalación sigue entera
        Assert.Equal("1.0.1", new InstallStore(w.Root).Load().Version);
        Assert.Null(new InstallStore(w.Root).LoadJournal());
        Assert.True(w.PlayerDataIntact());

        source.FailBlobs.Clear();                                              // vuelve la conexión
        var before = source.BlobDownloads.Count(b => b != failing);
        var r2 = await engine.CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, r2.Outcome);
        Assert.True(w.MatchesExactly(v3));
        // Los contenidos ya verificados en el primer intento no se volvieron a bajar.
        Assert.Equal(before, source.BlobDownloads.Count(b => b != failing));
    }

    [Fact]
    public async Task Sin_espacio_no_descarga_ni_modifica_nada()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        w.Install("1.0.1", v1);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", Data.Small(3), w.PrivateKey));

        var r = await w.Engine(source, freeSpace: _ => 100).CheckAndUpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, r.Outcome);
        Assert.Equal(UpdateFailure.NotEnoughSpace, r.Failure);
        Assert.Empty(source.BlobDownloads);
        Assert.True(w.MatchesExactly(v1));
        Assert.Equal("1.0.1", new InstallStore(w.Root).Load().Version);
    }

    [Fact]
    public async Task Firma_incorrecta_se_rechaza_antes_de_bajar_nada()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        w.Install("1.0.1", v1);
        var (attackerPrivate, _) = ManifestSigning.GenerateKeyPair();
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", Data.Small(3), w.PrivateKey, signWithKey: attackerPrivate));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateFailure.SignatureInvalid, r.Failure);
        Assert.Empty(source.BlobDownloads);
        Assert.Equal(0, r.FilesAnalyzed);
        Assert.True(w.MatchesExactly(v1));
    }

    [Fact]
    public async Task Sin_clave_de_confianza_no_se_acepta_ninguna_actualizacion()
    {
        using var w = new TestWorld();
        w.Install("1.0.1", Data.Small(0));
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", Data.Small(3), w.PrivateKey));
        var engine = new UpdateEngine(source, new UpdateOptions { InstallRoot = w.Root, TrustedPublicKey = "" });

        var r = await engine.CheckAndUpdateAsync();

        Assert.Equal(UpdateFailure.SignatureInvalid, r.Failure);
        Assert.Empty(source.BlobDownloads);
    }

    [Fact]
    public async Task Paquete_corrupto_se_detecta_por_hash_y_no_se_instala()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        var v3 = Data.Small(3);
        w.Install("1.0.1", v1);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));

        // Mismo tamaño, contenido distinto: solo el SHA-256 lo delata.
        var id = ManifestBuilder.BlobId(Hashing.Sha256Hex(v3["Codigo4DistritoSur_Data/level0"]));
        var tampered = (byte[])v3["Codigo4DistritoSur_Data/level0"].Clone();
        tampered[0] ^= 1;
        source.TamperedBlobs[id] = tampered;

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateFailure.DownloadCorrupt, r.Failure);
        Assert.True(w.MatchesExactly(v1));
        Assert.Equal("1.0.1", new InstallStore(w.Root).Load().Version);
    }

    [Fact]
    public async Task Un_manifiesto_firmado_con_rutas_peligrosas_se_rechaza_y_no_escribe_fuera_de_la_instalacion()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        w.Install("1.0.1", v1);

        var evil = Data.Bytes(666, 50);
        var sha = Hashing.Sha256Hex(evil);
        var json = JsonSerializer.Serialize(new
        {
            game = Manifest.GameId, version = "1.0.3", platform = Manifest.PlatformWindows, channel = Manifest.ChannelStable,
            date = DateTimeOffset.UtcNow,
            files = new[] { new { path = "../fuera.txt", size = evil.Length, sha256 = sha, downloadId = "blob-" + sha } },
        });
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.From("1.0.3", Encoding.UTF8.GetBytes(json), new() { ["x"] = evil }, w.PrivateKey));

        var r = await w.Engine(source).CheckAndUpdateAsync();

        Assert.Equal(UpdateFailure.ManifestInvalid, r.Failure);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(w.Root)!, "fuera.txt")));
        Assert.True(w.MatchesExactly(v1));
    }

    [Fact]
    public async Task Si_la_version_nueva_falla_antes_del_menu_se_vuelve_a_la_anterior_sin_bucle()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        var v3 = Data.Small(0);
        v3["Codigo4DistritoSur_Data/level0"] = Data.Bytes(321, 810);
        v3["Codigo4DistritoSur_Data/extra.bin"] = Data.Bytes(322, 70);
        w.Install("1.0.1", v1);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));

        var engine = w.Engine(source);
        Assert.Equal(UpdateOutcome.Updated, (await engine.CheckAndUpdateAsync()).Outcome);
        Assert.True(w.MatchesExactly(v3));

        // El juego se abre dos veces y ninguna llega al menú.
        engine.MarkLaunchAttempt();
        Assert.Equal(UpdateOutcome.PendingConfirmation, (await engine.CheckAndUpdateAsync()).Outcome); // no apila actualizaciones
        engine.MarkLaunchAttempt();

        var restarted = w.Engine(source);
        var next = await restarted.CheckAndUpdateAsync();                      // al abrir: recupera y NO reintenta sola

        Assert.Equal(UpdateOutcome.SkippedBadVersion, next.Outcome);
        Assert.True(w.MatchesExactly(v1));                                     // archivos de la versión anterior
        Assert.False(w.Exists("Codigo4DistritoSur_Data/extra.bin"));
        var state = new InstallStore(w.Root).Load();
        Assert.Equal("1.0.1", state.Version);
        Assert.Contains("1.0.3", state.BadVersions);
        Assert.Null(state.Pending);
        Assert.True(w.PlayerDataIntact());

        // A pedido del jugador (Configuración → Buscar actualizaciones) sí se reintenta.
        var manual = await restarted.CheckAndUpdateAsync(manual: true);
        Assert.Equal(UpdateOutcome.Updated, manual.Outcome);
        Assert.True(w.MatchesExactly(v3));
    }

    [Fact]
    public async Task Un_archivo_en_uso_deshace_todo_y_se_puede_reintentar()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        var v3 = Data.Small(0);
        v3["Codigo4DistritoSur.exe"] = Data.Bytes(801, 520);
        v3["Codigo4DistritoSur_Data/level0"] = Data.Bytes(802, 820);
        w.Install("1.0.1", v1);
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", v3, w.PrivateKey));
        var engine = w.Engine(source);

        UpdateResult blocked;
        using (new FileStream(w.Full("Codigo4DistritoSur_Data/level0"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            blocked = await engine.CheckAndUpdateAsync();
        }

        Assert.Equal(UpdateFailure.FilesInUse, blocked.Failure);
        Assert.True(w.MatchesExactly(v1));                                     // todo restaurado, incluso lo que ya se había movido
        var store = new InstallStore(w.Root);
        Assert.Null(store.LoadJournal());
        Assert.Equal("1.0.1", store.Load().Version);
        Assert.Null(store.Load().Pending);

        var retry = await engine.CheckAndUpdateAsync();
        Assert.Equal(UpdateOutcome.Updated, retry.Outcome);
        Assert.True(w.MatchesExactly(v3));
    }

    [Fact]
    public void Una_actualizacion_cortada_a_la_mitad_se_deshace_al_abrir()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        w.Install("1.0.1", v1);
        var store = new InstallStore(w.Root);

        // Se simula el corte: respaldo hecho, archivo nuevo a medio colocar, estado sin actualizar.
        var backup = store.BackupDirFor("1.0.3");
        store.SavePlan(backup, new RollbackPlan
        {
            TargetVersion = "1.0.3",
            PreviousVersion = "1.0.1",
            PreviousManagedFiles = v1.Keys.ToList(),
            Entries = [new PlanEntry("Codigo4DistritoSur_Data/level0", true), new PlanEntry("nuevo.bin", false)],
        });
        store.SaveJournal(new Journal("1.0.3"));
        var level0 = w.Full("Codigo4DistritoSur_Data/level0");
        Directory.CreateDirectory(Path.Combine(backup, "Codigo4DistritoSur_Data"));
        File.Move(level0, Path.Combine(backup, "Codigo4DistritoSur_Data", "level0"));
        File.WriteAllBytes(level0, Data.Bytes(1234, 99));                       // contenido de la versión nueva a medias
        w.Write("nuevo.bin", Data.Bytes(1235, 10));

        var report = w.Engine(new FakeSource()).RecoverOnStartup();

        Assert.True(report.InterruptedUpdateRolledBack);
        Assert.True(w.MatchesExactly(v1));
        Assert.False(w.Exists("nuevo.bin"));
        Assert.Null(store.LoadJournal());
        Assert.False(Directory.Exists(backup));
    }

    [Fact]
    public void Si_el_estado_nuevo_ya_estaba_guardado_el_corte_se_completa_hacia_adelante()
    {
        using var w = new TestWorld();
        var v3 = Data.Small(3);
        w.Install("1.0.3", v3);
        var store = new InstallStore(w.Root);
        store.SaveJournal(new Journal("1.0.3"));

        var report = w.Engine(new FakeSource()).RecoverOnStartup();

        Assert.True(report.RolledForward);
        Assert.Null(store.LoadJournal());
        Assert.True(w.MatchesExactly(v3));
    }

    [Fact]
    public void Sin_version_pendiente_se_limpian_las_marcas_y_las_carpetas_vacias_pero_nada_mas()
    {
        using var w = new TestWorld();
        var v1 = Data.Small(0);
        w.Install("1.0.1", v1);
        var store = new InstallStore(w.Root);
        UpdateConfirmation.Confirm(w.Root, "1.0.1");                     // marca que dejó el juego sin que hiciera falta
        Directory.CreateDirectory(Path.Combine(store.StateDir, "backup"));
        Directory.CreateDirectory(Path.Combine(store.StateDir, "staging"));

        w.Engine(new FakeSource()).RecoverOnStartup();

        Assert.False(store.IsConfirmed("1.0.1"));
        Assert.False(Directory.Exists(Path.Combine(store.StateDir, "backup")));
        Assert.False(Directory.Exists(Path.Combine(store.StateDir, "staging")));
        Assert.True(File.Exists(Path.Combine(store.StateDir, "install.json")));   // el estado se conserva
        Assert.True(w.MatchesExactly(v1));                                          // y los archivos del juego, intactos
    }

    [Fact]
    public async Task La_marca_del_juego_tiene_el_nombre_que_documenta_el_contrato_con_Unity()
    {
        using var w = new TestWorld();
        w.Install("0.1.0", Data.Small(0));
        UpdateConfirmation.Confirm(w.Root, "0.1.0");
        // Codigo4.Distribution.InstallInfo.ConfirmationFlagPath (Unity) escribe .c4/confirmed-<versión>.
        Assert.EndsWith(Path.Combine(".c4", "confirmed-0.1.0"), new InstallStore(w.Root).ConfirmFlagPath("0.1.0"));
        Assert.True(File.Exists(Path.Combine(w.Root, ".c4", "confirmed-0.1.0")));
        await Task.CompletedTask;
    }

    // ───────────── Progreso ─────────────

    [Fact]
    public async Task Informa_version_actual_y_nueva_archivos_analizados_y_megabytes()
    {
        using var w = new TestWorld();
        w.Install("1.0.1", Data.Small(0));
        var source = new FakeSource();
        source.Releases.Add(FakeRelease.Create("1.0.3", Data.Small(3), w.PrivateKey));
        var seen = new List<UpdateProgress>();

        await w.Engine(source, progress: new DirectList(seen)).CheckAndUpdateAsync();

        Assert.Contains(seen, p => p.Phase == UpdatePhase.Scanning && p.FilesAnalyzed == 4 && p.FilesTotal == 4 && p.CurrentVersion == "1.0.1" && p.NewVersion == "1.0.3");
        var last = seen.Last(p => p.Phase == UpdatePhase.Downloading);
        Assert.True(last.BytesTotal > 0 && last.BytesDone == last.BytesTotal);
        Assert.Equal(last.FilesToDownload, last.FilesDownloaded);
    }

    private sealed class DirectList(List<UpdateProgress> into) : IProgress<UpdateProgress>
    {
        public void Report(UpdateProgress value) => into.Add(value);
    }
}
