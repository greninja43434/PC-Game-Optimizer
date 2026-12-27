namespace GameOptimizer.Core;

public enum ProtectionKind
{
    None,
    Self,
    SystemCritical,
    AntiCheat,
    GpuDriver,
    UserWhitelist,
    Game,
}

public sealed record ProtectionInfo(ProtectionKind Kind, string Label)
{
    public bool IsProtected => Kind != ProtectionKind.None;

    public static readonly ProtectionInfo NotProtected = new(ProtectionKind.None, "Not protected");
}

/// <summary>A named group of permanently protected executables.</summary>
public sealed record WhitelistGroup(string Title, string Description, ProtectionKind Kind, string ProtectionLabel, IReadOnlyList<string> Names);

/// <summary>
/// Protection rules. Hardcoded entries (Windows core, anti-cheat, GPU/audio drivers, this app)
/// can never be closed. Steam, Epic and Discord are protected by the user-editable list by default,
/// and can be unprotected by unchecking them. Games in the auto-detect list are always protected.
/// </summary>
public static class WhitelistPolicy
{
    public static readonly IReadOnlyList<WhitelistGroup> HardcodedGroups = new[]
    {
        new WhitelistGroup(
            "Windows core",
            "Required for Windows to run, show the desktop, play audio and stay secure.",
            ProtectionKind.SystemCritical,
            "Protected \u2014 System critical",
            new[]
            {
                "system", "system idle process", "idle", "registry", "memory compression", "secure system",
                "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "lsm.exe",
                "svchost.exe", "dwm.exe", "explorer.exe", "fontdrvhost.exe", "sihost.exe", "taskhostw.exe",
                "runtimebroker.exe", "searchhost.exe", "searchapp.exe", "startmenuexperiencehost.exe",
                "shellexperiencehost.exe", "applicationframehost.exe", "ctfmon.exe", "textinputhost.exe",
                "conhost.exe", "dllhost.exe", "spoolsv.exe", "audiodg.exe", "wudfhost.exe", "lsaiso.exe",
                "securityhealthservice.exe", "securityhealthsystray.exe", "msmpeng.exe", "nissrv.exe",
                "smartscreen.exe", "mpdefendercore.exe", "backgroundtaskhost.exe", "lockapp.exe", "logonui.exe",
                "consent.exe", "widgets.exe", "widgetservice.exe", "wmiprvse.exe", "dashost.exe",
            }),
        new WhitelistGroup(
            "Anti-cheat",
            "Closing anti-cheat software can disconnect you from a game or cause a ban.",
            ProtectionKind.AntiCheat,
            "Protected \u2014 Anti-cheat",
            new[]
            {
                "easyanticheat.exe", "easyanticheat_eos.exe", "start_protected_game.exe",
                "beservice.exe", "beservice_x64.exe", "battleye.exe",
                "vgc.exe", "vgtray.exe",
                "pnkbstra.exe", "pnkbstrb.exe",
                "gamemon.des", "gameguard.des", "xigncode3.exe",
                "sguard64.exe", "sguardsvc64.exe",
                "faceitclient.exe", "esportal.exe",
            }),
        new WhitelistGroup(
            "GPU and audio drivers",
            "Driver helpers keep the display, overlay and sound working correctly.",
            ProtectionKind.GpuDriver,
            "Protected \u2014 GPU/audio driver",
            new[]
            {
                "nvcontainer.exe", "nvdisplay.container.exe", "nvidia overlay.exe", "nvidia share.exe",
                "nvsphelper64.exe", "nvsmartmaxapp.exe",
                "amdrsserv.exe", "radeonsoftware.exe", "amdow.exe", "atiesrxx.exe", "atieclxx.exe",
                "amdfendrsr.exe",
                "igfxem.exe", "igfxhk.exe", "igfxtray.exe",
                "rtkauduservice64.exe",
            }),
    };

    private static readonly Dictionary<string, ProtectionInfo> HardcodedMap = BuildHardcoded();

    private static Dictionary<string, ProtectionInfo> BuildHardcoded()
    {
        var map = new Dictionary<string, ProtectionInfo>(StringComparer.Ordinal)
        {
            ["gameoptimizer.exe"] = new ProtectionInfo(ProtectionKind.Self, "Protected \u2014 Game Optimizer"),
        };

        foreach (var group in HardcodedGroups)
        {
            var info = new ProtectionInfo(group.Kind, group.ProtectionLabel);
            foreach (var raw in group.Names)
            {
                var name = ProcessNameRules.Normalize(raw) ?? raw.ToLowerInvariant();
                map[name] = info;
            }
        }

        return map;
    }

    /// <summary>True for entries that can never be unprotected by the user.</summary>
    public static bool IsHardcodedProtected(string? processName)
    {
        var name = ProcessNameRules.Normalize(processName);
        return name != null && HardcodedMap.ContainsKey(name);
    }

    internal static bool TryGetHardcoded(string normalizedName, out ProtectionInfo info)
    {
        return HardcodedMap.TryGetValue(normalizedName, out info!);
    }

    public static ProtectionContext CreateContext(IEnumerable<string>? enabledUserWhitelist, IEnumerable<string>? monitoredGames)
    {
        return new ProtectionContext(enabledUserWhitelist, monitoredGames);
    }
}

/// <summary>Fast protection lookup for a fixed set of settings. Reuse it while listing processes.</summary>
public sealed class ProtectionContext
{
    private readonly HashSet<string> _userWhitelist;
    private readonly HashSet<string> _games;

    public ProtectionContext(IEnumerable<string>? userWhitelist, IEnumerable<string>? games)
    {
        _userWhitelist = new HashSet<string>(
            SettingsStore.NormalizeList(userWhitelist), StringComparer.Ordinal);
        _games = new HashSet<string>(
            SettingsStore.NormalizeList(games), StringComparer.Ordinal);
    }

    public ProtectionInfo Evaluate(string? processName)
    {
        var name = ProcessNameRules.Normalize(processName);
        if (name == null)
        {
            return ProtectionInfo.NotProtected;
        }

        if (WhitelistPolicy.TryGetHardcoded(name, out var hardcoded))
        {
            return hardcoded;
        }

        if (_userWhitelist.Contains(name))
        {
            return new ProtectionInfo(ProtectionKind.UserWhitelist, "Protected \u2014 Your whitelist (Steam, Epic, Discord or custom)");
        }

        if (_games.Contains(name))
        {
            return new ProtectionInfo(ProtectionKind.Game, "Protected \u2014 Your game list");
        }

        return ProtectionInfo.NotProtected;
    }

    public bool IsProtected(string? processName) => Evaluate(processName).IsProtected;
}
