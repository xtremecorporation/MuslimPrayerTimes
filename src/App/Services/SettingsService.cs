using System.Text.Json;
using System.Text.Json.Serialization;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// Local JSON settings with a backup copy:
///   %LocalAppData%\PrayerTimes\settings.json       (live)
///   %LocalAppData%\PrayerTimes\settings.json.bak   (previous good copy)
/// Load order: live file -> backup file -> factory defaults. A corrupt file therefore
/// never stops the app from starting (plan: fallback behaviour). Saves are atomic
/// (write temp file, then replace) and refresh the backup from the previous live file.
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _gate = new();

    public string UserDataDirectory { get; }
    public string SettingsPath { get; }
    public string BackupPath { get; }

    /// <summary>The live settings object. Mutate it, then call <see cref="Save"/>.</summary>
    public AppSettings Current { get; private set; } = new();

    /// <summary>Raised after every successful save (UI + scheduler refresh from this).</summary>
    public event EventHandler? SettingsChanged;

    public SettingsService()
    {
        UserDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppInfo.UserDataFolderName);
        Directory.CreateDirectory(UserDataDirectory);
        SettingsPath = Path.Combine(UserDataDirectory, "settings.json");
        BackupPath = SettingsPath + ".bak";
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            Current = TryRead(SettingsPath) ?? TryRead(BackupPath) ?? new AppSettings();
            Current.Normalize();
            return Current;
        }
    }

    /// <summary>Replaces all settings (backup import) and persists them.</summary>
    public void ReplaceCurrent(AppSettings settings)
    {
        lock (_gate)
        {
            Current = settings;
            Current.Normalize();
        }
        Save();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Save()
    {
        lock (_gate)
        {
            try
            {
                Current.Normalize();
                var json = JsonSerializer.Serialize(Current, JsonOptions);
                var tempPath = SettingsPath + ".tmp";
                File.WriteAllText(tempPath, json);

                // Keep the previous good file as the backup before replacing it.
                if (File.Exists(SettingsPath))
                {
                    try { File.Copy(SettingsPath, BackupPath, overwrite: true); }
                    catch { /* backup is best-effort; the save itself must still happen */ }
                }
                File.Move(tempPath, SettingsPath, overwrite: true);
            }
            catch
            {
                // Settings could not be written (disk full / permissions). The app keeps
                // running with the in-memory values; the next change retries the save.
            }
        }
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sub-folder of the user data directory, created on demand.</summary>
    public string SubDirectory(string name)
    {
        var path = Path.Combine(UserDataDirectory, name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static AppSettings? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
        }
        catch
        {
            return null; // corrupt file -> caller falls back to backup/defaults
        }
    }
}
