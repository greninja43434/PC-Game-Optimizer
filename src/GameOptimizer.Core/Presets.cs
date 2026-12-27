namespace GameOptimizer.Core;

/// <summary>A named group of common background apps that hurt frame pacing or use RAM.</summary>
public sealed record PresetGroup(string Id, string Title, string Description, IReadOnlyList<string> Apps);

/// <summary>Preset groups for browsers, chat, overlays, recorders and RGB controllers.</summary>
public static class OverlayCatalog
{
    public static readonly IReadOnlyList<PresetGroup> Groups = new[]
    {
        new PresetGroup(
            "browsers",
            "Browsers and web apps",
            "Chrome, Edge, WebView2, Firefox, Opera, Brave, Vivaldi",
            new[]
            {
                "chrome.exe", "msedge.exe", "msedgewebview2.exe", "firefox.exe",
                "opera.exe", "operagx.exe", "brave.exe", "vivaldi.exe",
            }),
        new PresetGroup(
            "chat",
            "Chat, voice and overlay apps",
            "Discord, Teams, Slack, Skype, Telegram, WhatsApp, Zoom",
            new[]
            {
                "discord.exe", "discordptb.exe", "discordcanary.exe", "teams.exe", "ms-teams.exe",
                "slack.exe", "skype.exe", "telegram.exe", "whatsapp.exe", "zoom.exe",
            }),
        new PresetGroup(
            "recorders",
            "Recorders, overlays and desktop extras",
            "OBS, Medal, Overwolf, Xbox Game Bar, Wallpaper Engine",
            new[]
            {
                "obs64.exe", "obs32.exe", "medal.exe", "overwolf.exe", "overwolfbrowser.exe",
                "gamebar.exe", "gamebarftserver.exe", "wallpaper32.exe", "wallpaper64.exe",
            }),
        new PresetGroup(
            "rgb",
            "RGB and hardware controllers",
            "iCUE, Armoury Crate, Logitech G HUB, OpenRGB, SignalRGB, MSI Afterburner",
            new[]
            {
                "icue.exe", "lightingservice.exe", "armourycrate.exe", "armourycrateusersession.exe",
                "lghub.exe", "lghub_agent.exe", "openrgb.exe", "signalrgb.exe", "msiafterburner.exe",
            }),
    };

    /// <summary>Every preset app name, normalized and without duplicates.</summary>
    public static IReadOnlyList<string> AllApps { get; } =
        SettingsStore.NormalizeList(Groups.SelectMany(g => g.Apps));
}

/// <summary>CPU affinity masks built from the number of logical cores. Zero means all cores.</summary>
public static class CpuMasks
{
    public static long AllExceptCoreZero(int coreCount)
    {
        var cores = Math.Clamp(coreCount, 1, 64);
        return All(cores) & ~1L;
    }

    /// <summary>The lowest half of the cores, for example cores 0-3 on an 8-core CPU.</summary>
    public static long FirstHalf(int coreCount)
    {
        var cores = Math.Clamp(coreCount, 1, 64);
        var half = Math.Max(1, cores / 2);
        return Mask(0, half);
    }

    /// <summary>The highest half of the cores, for example cores 4-7 on an 8-core CPU.</summary>
    public static long LastHalf(int coreCount)
    {
        var cores = Math.Clamp(coreCount, 1, 64);
        var half = Math.Max(1, cores / 2);
        return Mask(cores - half, half);
    }

    private static long All(int cores)
    {
        return cores >= 64 ? -1L : (1L << cores) - 1L;
    }

    private static long Mask(int start, int count)
    {
        long mask = 0;
        for (var i = start; i < Math.Min(64, start + count); i++)
        {
            mask |= 1L << i;
        }

        return mask;
    }
}

/// <summary>One-click profiles: Competitive / Max FPS and Chill / Keep Discord and Browser.</summary>
public static class ProfilePresets
{
    public const string Custom = "Custom";
    public const string Competitive = "Competitive";
    public const string Chill = "Chill";

    private static readonly string[] ProtectedLaunchers = { "steam.exe", "epicgameslauncher.exe" };

    /// <summary>Strips the PC down: closes browsers, chat, overlays, RGB apps and hidden helpers, and keeps low-priority apps off core 0.</summary>
    public static void ApplyCompetitive(AppSettings settings)
    {
        var games = GameSet(settings);
        var close = new HashSet<string>(SettingsStore.NormalizeList(settings.CloseApps), StringComparer.Ordinal);
        close.UnionWith(AppSettings.DefaultCloseApps);
        close.UnionWith(OverlayCatalog.AllApps);
        settings.CloseApps = close
            .Where(n => !games.Contains(n) && !WhitelistPolicy.IsHardcodedProtected(n))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        settings.CloseHelpers = HelperCatalog.Defaults.ToList();
        settings.LowerPriorityApps = AppSettings.DefaultLowerPriorityApps.Where(n => !games.Contains(n)).ToList();
        SetWhitelist(settings, protect: ProtectedLaunchers, unprotect: new[] { "discord.exe" });
        ApplyCommonBoost(settings);
        settings.UseAboveNormalForGames = false;
        settings.KeepBackgroundOffCoreZero = true;
        settings.GameCoreMask = 0;
        settings.Profile = Competitive;
    }

    /// <summary>Casual play: keeps browsers, chat, voice and overlays open. Discord, Steam and Epic stay protected.</summary>
    public static void ApplyChill(AppSettings settings)
    {
        var games = GameSet(settings);
        var close = new HashSet<string>(SettingsStore.NormalizeList(settings.CloseApps), StringComparer.Ordinal);
        close.UnionWith(AppSettings.DefaultCloseApps);
        foreach (var group in OverlayCatalog.Groups)
        {
            close.ExceptWith(group.Apps);
        }

        settings.CloseApps = close
            .Where(n => !games.Contains(n) && !WhitelistPolicy.IsHardcodedProtected(n))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        settings.CloseHelpers = HelperCatalog.Defaults.ToList();
        settings.LowerPriorityApps = AppSettings.DefaultLowerPriorityApps.Where(n => !games.Contains(n)).ToList();
        SetWhitelist(settings, protect: ProtectedLaunchers.Concat(new[] { "discord.exe" }), unprotect: Array.Empty<string>());
        ApplyCommonBoost(settings);
        settings.UseAboveNormalForGames = false;
        settings.KeepBackgroundOffCoreZero = false;
        settings.GameCoreMask = 0;
        settings.Profile = Chill;
    }

    private static void ApplyCommonBoost(AppSettings settings)
    {
        settings.PauseCloudSync = true;
        settings.BoostGameProcess = true;
        settings.MouseTweaks = true;
        settings.PauseDefenderScans = true;
        settings.PauseTelemetryTasks = true;
        settings.ApplyGameGraphics = true;
        settings.NetworkPriority = true;
        settings.AutoCleanEnabled = true;
    }

    private static HashSet<string> GameSet(AppSettings settings)
    {
        return new HashSet<string>(
            SettingsStore.NormalizeList(settings.MonitoredGames), StringComparer.Ordinal);
    }

    private static void SetWhitelist(AppSettings settings, IEnumerable<string> protect, IEnumerable<string> unprotect)
    {
        var protectSet = new HashSet<string>(protect, StringComparer.Ordinal);
        var unprotectSet = new HashSet<string>(unprotect, StringComparer.Ordinal);
        foreach (var name in protectSet)
        {
            var entry = settings.Whitelist.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                settings.Whitelist.Add(new WhitelistEntry { Name = name, Enabled = true });
            }
            else
            {
                entry.Enabled = true;
            }
        }

        foreach (var entry in settings.Whitelist)
        {
            if (unprotectSet.Contains(entry.Name))
            {
                entry.Enabled = false;
            }
        }
    }
}
