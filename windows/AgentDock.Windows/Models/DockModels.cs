using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AgentDock.Windows.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DockGroup
{
    Agents,
    Studio,
    Custom
}

public static class DockGroupExtensions
{
    public static string DisplayName(this DockGroup group) => group switch
    {
        DockGroup.Agents => "AI Agents & IDEs",
        DockGroup.Studio => "AI 工具與創作",
        DockGroup.Custom => "自訂捷徑",
        _ => "其他"
    };

    public static string ShortName(this DockGroup group) => group switch
    {
        DockGroup.Agents => "Agents",
        DockGroup.Studio => "工具",
        DockGroup.Custom => "自訂",
        _ => "其他"
    };
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DestinationKind
{
    NativeApp,
    CliSession,
    WebWorkspace,
    PinnedWork
}

public sealed class DockDestination
{
    public DestinationKind Kind { get; set; } = DestinationKind.NativeApp;
    public string? AppId { get; set; }
    public string? ProcessName { get; set; }
    public string? AppPath { get; set; }
    public string? AppUserModelId { get; set; }
    public string? IconSourcePath { get; set; }
    public string? Arguments { get; set; }
    public string? CliCommand { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? WebUrl { get; set; }
    public string? BadgeGlyph { get; set; }
    public string? BadgeMonogram { get; set; }
}

public sealed class DockSlot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string CanonicalName { get; set; } = string.Empty;
    public string? CustomAlias { get; set; }
    public DockGroup Group { get; set; } = DockGroup.Agents;
    public DockDestination Destination { get; set; } = new();
    public bool IsPinnedToRail { get; set; } = true;

    [JsonIgnore]
    public string DisplayLabel
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(CustomAlias))
            {
                return CustomAlias.Trim();
            }
            return CanonicalName;
        }
    }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WorkStateKind
{
    WaitingForHuman,
    ActionableError,
    Completed,
    Running,
    Unverified
}

public sealed class WorkItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Source { get; set; } = "hook";
    public string? AppId { get; set; }
    public string AppDisplayName { get; set; } = "AI Agent";
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string EnvironmentName { get; set; } = "Local";
    public WorkStateKind State { get; set; } = WorkStateKind.WaitingForHuman;
    public string? RouteUrl { get; set; }
    public string? OutputFilePath { get; set; }
    public bool IsWatched { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
}

public sealed class PinnedWorkDestination
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string SlotId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string EnvironmentName { get; set; } = "Local";
    public string? RouteUrl { get; set; }
    public string? FolderPath { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ServiceHealthState
{
    Healthy,
    ReachableAuthRequired,
    Stopped,
    Unreachable
}

public sealed class LocalServiceEndpoint
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; }
    public string HealthPath { get; set; } = "/health";
    public bool IsOptional { get; set; } = true;
}

public sealed class LocalServiceStatus
{
    public LocalServiceEndpoint Endpoint { get; init; } = new();
    public ServiceHealthState State { get; init; }
    public string Detail { get; init; } = string.Empty;
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.Now;
}

public sealed class StagedDropItem
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public DockSlot TargetSlot { get; init; } = new();
    public List<string> FilePaths { get; init; } = new();
    public string? DroppedText { get; init; }
    public string PromptNote { get; set; } = string.Empty;
    public bool CanOpenDirectly { get; init; }
    public string? WarningMessage { get; init; }

    public string PrimaryFilename
    {
        get
        {
            if (FilePaths.Count > 0)
            {
                string trimmed = FilePaths[0].TrimEnd('\\', '/');
                string name = System.IO.Path.GetFileName(trimmed);
                return string.IsNullOrEmpty(name) ? trimmed : name;
            }
            return "文字片段";
        }
    }
}

public sealed class InstalledAppInfo
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string? AppUserModelId { get; init; }
    public string? IconSourcePath { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public string? Arguments { get; init; }
    public DockGroup SuggestedGroup { get; init; } = DockGroup.Agents;
    public bool IsKnownAiApp { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RailSizePreset
{
    Standard,
    Large
}

public static class RailSizePresetExtensions
{
    public static string DisplayName(this RailSizePreset preset) => preset switch
    {
        RailSizePreset.Standard => "標準 (94px)",
        RailSizePreset.Large => "大尺寸 (104px)",
        _ => "標準 (94px)"
    };

    public static double RailWidth(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 94 : 104;
    public static double IconBox(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 52 : 58;
    public static double RowHeight(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 76 : 84;
    public static double LabelSize(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 11.0 : 11.5;
    public static double OuterCornerRadius(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 28 : 30;
    public static double InnerCornerRadius(this RailSizePreset preset) => preset == RailSizePreset.Standard ? 18 : 20;
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AnimationSpeedPreset
{
    Snappy,
    Standard,
    Gentle
}

public static class AnimationSpeedPresetExtensions
{
    public static string DisplayName(this AnimationSpeedPreset preset) => preset switch
    {
        AnimationSpeedPreset.Snappy => "俐落",
        AnimationSpeedPreset.Standard => "原生標準",
        AnimationSpeedPreset.Gentle => "柔和",
        _ => "原生標準"
    };

    public static double DurationMultiplier(this AnimationSpeedPreset preset) => preset switch
    {
        AnimationSpeedPreset.Snappy => 0.72,
        AnimationSpeedPreset.Standard => 1.0,
        AnimationSpeedPreset.Gentle => 1.35,
        _ => 1.0
    };
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TerminalPreference
{
    WindowsTerminal,
    PowerShell,
    Cmd
}

public static class TerminalPreferenceExtensions
{
    public static string DisplayName(this TerminalPreference pref) => pref switch
    {
        TerminalPreference.WindowsTerminal => "Windows Terminal",
        TerminalPreference.PowerShell => "PowerShell",
        TerminalPreference.Cmd => "命令提示字元 (cmd)",
        _ => "Windows Terminal"
    };
}

public enum DockHotKeyAction
{
    JumpInbox = 1,
    QuickPalette = 2,
    GiveWay = 3,
    FitWindow = 4
}

public static class DockHotKeyActionExtensions
{
    public static string Title(this DockHotKeyAction action) => action switch
    {
        DockHotKeyAction.JumpInbox => "開啟工作匣 / 單一待處理直達",
        DockHotKeyAction.QuickPalette => "快速搜尋面板 (Quick Palette)",
        DockHotKeyAction.GiveWay => "暫時讓位 5 秒（穿透點擊）",
        DockHotKeyAction.FitWindow => "目前視窗貼齊側欄（可還原）",
        _ => action.ToString()
    };

    public static string ShortcutLabel(this DockHotKeyAction action) => action switch
    {
        DockHotKeyAction.JumpInbox => "Ctrl+Shift+Alt+J",
        DockHotKeyAction.QuickPalette => "Ctrl+Shift+Alt+K",
        DockHotKeyAction.GiveWay => "Ctrl+Shift+Alt+L",
        DockHotKeyAction.FitWindow => "Ctrl+Shift+Alt+F",
        _ => string.Empty
    };

    public static uint VirtualKey(this DockHotKeyAction action) => action switch
    {
        DockHotKeyAction.JumpInbox => 0x4A,    // J
        DockHotKeyAction.QuickPalette => 0x4B, // K
        DockHotKeyAction.GiveWay => 0x4C,      // L
        DockHotKeyAction.FitWindow => 0x46,    // F
        _ => 0
    };
}

public enum ActiveDrawerKind
{
    None,
    Inbox,
    Resume,
    DropStaging,
    More,
    QuickPalette
}

public sealed class MonitorOption
{
    public string DeviceName { get; init; } = string.Empty;
    public string DisplayTitle { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
}

public sealed class AgentDockConfig
{
    public string ThemeId { get; set; } = "obsidian_gold";
    public RailSizePreset SizePreset { get; set; } = RailSizePreset.Standard;
    public bool ShowLabels { get; set; } = true;
    public bool EnableWaveMagnification { get; set; }
    public bool EnableHoverNudge { get; set; } = true;
    public bool EnableLaunchBounce { get; set; } = true;
    public double SeamInset { get; set; } = 8;
    public double GlassScrimScale { get; set; } = 1.0;
    public double CornerRadiusDelta { get; set; }
    public AnimationSpeedPreset AnimationSpeed { get; set; } = AnimationSpeedPreset.Standard;
    public string? PreferredDisplayName { get; set; }
    public bool EnableNamedPipeServer { get; set; } = true;
    public List<int> DisabledHotKeys { get; set; } = new();
    public TerminalPreference PreferredTerminal { get; set; } = TerminalPreference.WindowsTerminal;
    public List<DockSlot> Slots { get; set; } = new();
    public List<PinnedWorkDestination> PinnedWork { get; set; } = new();
    public List<string> WatchedWorkIds { get; set; } = new();
    public List<LocalServiceEndpoint> CustomServiceEndpoints { get; set; } = new();
    public bool HasCompletedInitialDiscovery { get; set; }
}
