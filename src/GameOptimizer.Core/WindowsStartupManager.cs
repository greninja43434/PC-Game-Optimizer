using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Win32;

namespace GameOptimizer.Core;

/// <summary>
/// Lists apps that start with Windows (registry Run keys and Startup folders) and turns them off or on.
/// A backup copy is stored in %APPDATA%\GameOptimizer so every change can be undone from the app.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStartupManager : IStartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _backupFolder;
    private readonly string _backupFile;

    public WindowsStartupManager(string appDataFolder)
    {
        _backupFolder = Path.Combine(appDataFolder, "startup-backup");
        _backupFile = Path.Combine(appDataFolder, "startup-backup.json");
    }

    public IReadOnlyList<StartupEntry> GetEnabled()
    {
        var list = new List<StartupEntry>();
        if (!OperatingSystem.IsWindows())
        {
            return list;
        }

        ReadRun(list, RegistryHive.CurrentUser, RegistryView.Default, "hkcu-run", "Registry (current user)");
        ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry64, "hklm-run", "Registry (all users)");
        ReadFolder(list, Environment.SpecialFolder.Startup, "startup-user", "Startup folder (current user)");
        ReadFolder(list, Environment.SpecialFolder.CommonStartup, "startup-common", "Startup folder (all users)");
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    public IReadOnlyList<StartupEntry> GetDisabled()
    {
        return LoadBackup();
    }

    public bool TryDisable(StartupEntry entry, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var backup = LoadBackup();
            if (!backup.Any(e => string.Equals(e.Id, entry.Id, StringComparison.Ordinal)))
            {
                backup.Add(entry);
                if (!SaveBackup(backup, out error))
                {
                    return false;
                }
            }

            if (IsFolderKind(entry.Kind))
            {
                var folder = GetFolderPath(entry.Kind);
                var source = Path.Combine(folder, entry.Name);
                if (!File.Exists(source))
                {
                    RemoveFromBackup(entry.Id);
                    error = "The startup file no longer exists.";
                    return false;
                }

                var targetDir = Path.Combine(_backupFolder, entry.Kind);
                Directory.CreateDirectory(targetDir);
                File.Move(source, Path.Combine(targetDir, entry.Name), overwrite: true);
                return true;
            }

            if (!TryDeleteRunValue(entry, out error))
            {
                RemoveFromBackup(entry.Id);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryEnable(StartupEntry entry, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var backup = LoadBackup();
            var stored = backup.FirstOrDefault(e => string.Equals(e.Id, entry.Id, StringComparison.Ordinal)) ?? entry;

            if (IsFolderKind(stored.Kind))
            {
                var folder = GetFolderPath(stored.Kind);
                var backupPath = Path.Combine(_backupFolder, stored.Kind, stored.Name);
                if (!File.Exists(backupPath))
                {
                    RemoveFromBackup(stored.Id);
                    error = "The backup copy of this startup file is missing.";
                    return false;
                }

                Directory.CreateDirectory(folder);
                File.Move(backupPath, Path.Combine(folder, stored.Name), overwrite: true);
            }
            else if (!TryWriteRunValue(stored, out error))
            {
                return false;
            }

            backup.RemoveAll(e => string.Equals(e.Id, stored.Id, StringComparison.Ordinal));
            SaveBackup(backup, out _);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool IsFolderKind(string kind)
    {
        return kind.StartsWith("startup-", StringComparison.Ordinal);
    }

    private static string GetFolderPath(string kind)
    {
        return kind == "startup-common"
            ? Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
            : Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    }

    private static void ReadRun(List<StartupEntry> list, RegistryHive hive, RegistryView view, string kind, string location)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(RunKey);
            if (key == null)
            {
                return;
            }

            foreach (var name in key.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var command = key.GetValue(name) as string ?? string.Empty;
                list.Add(new StartupEntry
                {
                    Id = kind + "|" + name,
                    Name = name,
                    Command = command,
                    Location = location,
                    Kind = kind,
                });
            }
        }
        catch
        {
            // A key that cannot be read (for example on a locked-down PC) is skipped.
        }
    }

    private static void ReadFolder(List<StartupEntry> list, Environment.SpecialFolder specialFolder, string kind, string location)
    {
        try
        {
            var folder = Environment.GetFolderPath(specialFolder);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(folder))
            {
                var fileName = Path.GetFileName(file);
                if (string.Equals(fileName, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                list.Add(new StartupEntry
                {
                    Id = kind + "|" + fileName,
                    Name = fileName,
                    Command = file,
                    Location = location,
                    Kind = kind,
                });
            }
        }
        catch
        {
            // A folder that cannot be read is skipped.
        }
    }

    private bool TryDeleteRunValue(StartupEntry entry, out string? error)
    {
        error = null;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(
                entry.Kind == "hklm-run" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                entry.Kind == "hklm-run" ? RegistryView.Registry64 : RegistryView.Default);
            using var key = baseKey.OpenSubKey(RunKey, writable: true);
            if (key == null)
            {
                error = "The startup registry key is missing.";
                return false;
            }

            key.DeleteValue(entry.Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private bool TryWriteRunValue(StartupEntry entry, out string? error)
    {
        error = null;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(
                entry.Kind == "hklm-run" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                entry.Kind == "hklm-run" ? RegistryView.Registry64 : RegistryView.Default);
            using var key = baseKey.CreateSubKey(RunKey, writable: true);
            if (key == null)
            {
                error = "The startup registry key could not be opened.";
                return false;
            }

            key.SetValue(entry.Name, entry.Command, RegistryValueKind.String);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private List<StartupEntry> LoadBackup()
    {
        try
        {
            if (!File.Exists(_backupFile))
            {
                return new List<StartupEntry>();
            }

            var json = File.ReadAllText(_backupFile);
            var list = JsonSerializer.Deserialize<List<StartupEntry>>(json, JsonDefaults.Options);
            return list?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Id)).ToList() ?? new List<StartupEntry>();
        }
        catch
        {
            return new List<StartupEntry>();
        }
    }

    private bool SaveBackup(List<StartupEntry> entries, out string? error)
    {
        error = null;
        try
        {
            AtomicFile.WriteAllText(_backupFile, JsonSerializer.Serialize(entries, JsonDefaults.Options));
            return true;
        }
        catch (Exception ex)
        {
            error = "Could not save the startup backup: " + ex.Message;
            return false;
        }
    }

    private void RemoveFromBackup(string id)
    {
        var backup = LoadBackup();
        if (backup.RemoveAll(e => string.Equals(e.Id, id, StringComparison.Ordinal)) > 0)
        {
            SaveBackup(backup, out _);
        }
    }
}
