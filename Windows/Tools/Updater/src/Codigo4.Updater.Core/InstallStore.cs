using System.Text.Json;

namespace Codigo4.Updater;

public sealed class PendingState
{
    public string Version { get; set; } = "";
    public string? PreviousVersion { get; set; }
    /// <summary>Veces que el iniciador abrió el juego con esta versión sin que llegara al menú.</summary>
    public int Attempts { get; set; }
}

public sealed class InstallState
{
    /// <summary>Versión instalada (null si todavía no hay ninguna registrada).</summary>
    public string? Version { get; set; }
    /// <summary>Rutas del último inventario validado. Solo estas se pueden retirar como obsoletas.</summary>
    public List<string> ManagedFiles { get; set; } = new();
    public PendingState? Pending { get; set; }
    /// <summary>Versiones que fallaron antes del menú: no se reintentan solas.</summary>
    public List<string> BadVersions { get; set; } = new();
}

public sealed record PlanEntry(string Path, bool HadOriginal);

/// <summary>Lo necesario para deshacer una actualización: qué archivos se tocaron y el estado anterior.</summary>
public sealed class RollbackPlan
{
    public string TargetVersion { get; set; } = "";
    public string? PreviousVersion { get; set; }
    public List<string> PreviousManagedFiles { get; set; } = new();
    public List<PlanEntry> Entries { get; set; } = new();
}

public sealed record Journal(string TargetVersion);

/// <summary>Estado persistente del iniciador en &lt;instalación&gt;/.c4 (nunca en la carpeta de partidas).</summary>
public sealed class InstallStore(string root)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string Root { get; } = Path.GetFullPath(root);
    public string StateDir => Path.Combine(Root, SafePath.InternalDir);
    private string StatePath => Path.Combine(StateDir, "install.json");
    private string JournalPath => Path.Combine(StateDir, "journal.json");

    public string BackupDirFor(string version) => Path.Combine(StateDir, "backup", version);
    public string StagingDirFor(string version) => Path.Combine(StateDir, "staging", version);
    public string ConfirmFlagPath(string version) => Path.Combine(StateDir, "confirmed-" + version);

    public InstallState Load() => Read<InstallState>(StatePath) ?? new InstallState();
    public void Save(InstallState state) => Write(StatePath, state);

    public Journal? LoadJournal() => Read<Journal>(JournalPath);
    public void SaveJournal(Journal journal) => Write(JournalPath, journal);
    public void DeleteJournal() { if (File.Exists(JournalPath)) File.Delete(JournalPath); }

    public RollbackPlan? LoadPlan(string backupDir) => Read<RollbackPlan>(Path.Combine(backupDir, "plan.json"));
    public void SavePlan(string backupDir, RollbackPlan plan) => Write(Path.Combine(backupDir, "plan.json"), plan);

    /// <summary>Borra marcas «confirmed-*» sobrantes y las carpetas vacías de respaldo y descarga. Solo toca .c4.</summary>
    public void CleanLeftovers()
    {
        try
        {
            if (!Directory.Exists(StateDir)) return;
            foreach (var flag in Directory.EnumerateFiles(StateDir, "confirmed-*")) File.Delete(flag);
            foreach (var name in new[] { "backup", "staging" })
            {
                var dir = Path.Combine(StateDir, name);
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
        }
        catch (IOException) { /* se limpia en la próxima apertura */ }
        catch (UnauthorizedAccessException) { }
    }

    public bool IsConfirmed(string version) => File.Exists(ConfirmFlagPath(version));
    public void DeleteConfirmFlag(string version) { if (File.Exists(ConfirmFlagPath(version))) File.Delete(ConfirmFlagPath(version)); }

    private static T? Read<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Json);
        }
        catch (JsonException)
        {
            return null; // estado ilegible: se trata como ausente (se vuelve a verificar todo, sin borrar nada)
        }
    }

    private static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(value, Json));
        File.Move(tmp, path, overwrite: true); // reemplazo atómico en el mismo volumen
    }
}

/// <summary>El juego llama a esto al llegar al menú para dar por buena la versión nueva.</summary>
public static class UpdateConfirmation
{
    public static void Confirm(string installRoot, string version)
    {
        var store = new InstallStore(installRoot);
        Directory.CreateDirectory(store.StateDir);
        File.WriteAllText(store.ConfirmFlagPath(version), DateTimeOffset.UtcNow.ToString("O"));
    }
}
