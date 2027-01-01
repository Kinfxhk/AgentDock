using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public sealed class AppDiscoveryService
{
    private sealed record KnownAppRule(string CanonicalName, string[] Keywords, DockGroup Group, int Priority);
    private sealed record KnownCliRule(string CanonicalName, string Command, string Monogram, string Glyph, int Priority);

    private static readonly KnownAppRule[] KnownAiApps =
    {
        new("Cursor", new[] { "cursor" }, DockGroup.Agents, 10),
        new("Claude", new[] { "claude" }, DockGroup.Agents, 20),
        new("ChatGPT", new[] { "chatgpt" }, DockGroup.Agents, 30),
        new("T3 Code", new[] { "t3 code", "t3-code", "t3code" }, DockGroup.Agents, 40),
        new("Hermes", new[] { "hermes" }, DockGroup.Agents, 50),
        new("Antigravity", new[] { "antigravity" }, DockGroup.Agents, 60),
        new("Windsurf", new[] { "windsurf" }, DockGroup.Agents, 70),
        new("Zed", new[] { "zed" }, DockGroup.Agents, 80),
        new("Trae", new[] { "trae" }, DockGroup.Agents, 85),
        new("VS Code", new[] { "visual studio code", "code" }, DockGroup.Agents, 90),
        new("LM Studio", new[] { "lm studio", "lmstudio" }, DockGroup.Studio, 100),
        new("Ollama", new[] { "ollama" }, DockGroup.Studio, 110),
        new("ComfyUI", new[] { "comfyui" }, DockGroup.Studio, 120),
        new("AnythingLLM", new[] { "anythingllm" }, DockGroup.Studio, 130),
        new("Jan", new[] { "jan" }, DockGroup.Studio, 140),
        new("GPT4All", new[] { "gpt4all" }, DockGroup.Studio, 150),
        new("Perplexity", new[] { "perplexity" }, DockGroup.Studio, 160),
        new("Obsidian", new[] { "obsidian" }, DockGroup.Studio, 170),
        new("Notion", new[] { "notion" }, DockGroup.Studio, 180)
    };

    private static readonly KnownCliRule[] KnownAiClis =
    {
        new("Codex CLI", "codex", "CX", "terminal", 10),
        new("Claude Code", "claude", "CC", "terminal", 20),
        new("AGY CLI", "agy", "AG", "terminal", 30),
        new("Hermes CLI", "hermes", "HM", "terminal", 40),
        new("OpenCode", "opencode", "OC", "terminal", 50),
        new("Aider", "aider", "AI", "terminal", 60),
        new("Ollama CLI", "ollama", "OL", "terminal", 70),
        new("Gemini CLI", "gemini", "GM", "terminal", 80)
    };

    public static List<DockSlot> DiscoverInitialSlots()
    {
        List<InstalledAppInfo> installed = ScanInstalledApplications();
        var slots = new List<DockSlot>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var matchedApps = installed
            .Where(a => a.IsKnownAiApp)
            .OrderBy(a => GetKnownAppPriority(a.Name))
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int pinnedCount = 0;
        const int initialRailCap = 8;

        foreach (InstalledAppInfo app in matchedApps)
        {
            if (!seenNames.Add(app.Name)) continue;
            bool pin = pinnedCount < initialRailCap;
            if (pin) pinnedCount++;

            slots.Add(new DockSlot
            {
                Id = $"app-{SanitizeId(app.Name)}",
                CanonicalName = app.Name,
                Group = app.SuggestedGroup,
                Destination = new DockDestination
                {
                    Kind = DestinationKind.NativeApp,
                    AppId = SanitizeId(app.Name),
                    ProcessName = app.ProcessName,
                    AppPath = app.Path,
                    Arguments = app.Arguments
                },
                IsPinnedToRail = pin
            });
        }

        List<DockSlot> cliSlots = DiscoverCliSlots();
        foreach (DockSlot cli in cliSlots)
        {
            if (!seenNames.Add(cli.CanonicalName)) continue;
            if (pinnedCount < initialRailCap && slots.Count < 7)
            {
                cli.IsPinnedToRail = true;
                pinnedCount++;
            }
            slots.Add(cli);
        }

        // If the workstation has no AI apps or CLIs installed yet, seed clean generic public web AI entries
        if (slots.Count == 0)
        {
            slots.Add(CreateWebSlot("web-claude", "Claude Web", "https://claude.ai", "CL", true));
            slots.Add(CreateWebSlot("web-chatgpt", "ChatGPT Web", "https://chatgpt.com", "GP", true));
            slots.Add(CreateWebSlot("web-gemini", "Gemini Web", "https://gemini.google.com", "GM", true));
        }

        return slots;
    }

    public static List<DockSlot> DiscoverCliSlots()
    {
        var results = new List<DockSlot>();
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        string[] dirs = pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] exts = { ".exe", ".cmd", ".bat", ".ps1" };

        foreach (KnownCliRule rule in KnownAiClis)
        {
            bool found = false;
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string ext in exts)
                {
                    string candidate = Path.Combine(dir, rule.Command + ext);
                    if (File.Exists(candidate))
                    {
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }

            if (found)
            {
                results.Add(new DockSlot
                {
                    Id = $"cli-{rule.Command}",
                    CanonicalName = rule.CanonicalName,
                    Group = DockGroup.Custom,
                    Destination = new DockDestination
                    {
                        Kind = DestinationKind.CliSession,
                        AppId = $"cli-{rule.Command}",
                        CliCommand = rule.Command,
                        BadgeGlyph = rule.Glyph,
                        BadgeMonogram = rule.Monogram
                    },
                    IsPinnedToRail = false
                });
            }
        }

        return results;
    }

    public static List<InstalledAppInfo> ScanInstalledApplications()
    {
        var byName = new Dictionary<string, InstalledAppInfo>(StringComparer.OrdinalIgnoreCase);

        // 1. Scan Start Menu shortcuts (.lnk)
        string[] startMenuRoots =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs")
        };

        foreach (string root in startMenuRoots)
        {
            if (!Directory.Exists(root)) continue;
            IEnumerable<string> shortcuts;
            try
            {
                shortcuts = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories);
            }
            catch
            {
                continue;
            }

            foreach (string lnk in shortcuts)
            {
                string linkName = Path.GetFileNameWithoutExtension(lnk);
                if (ShouldIgnoreShortcut(linkName)) continue;

                (string? targetPath, string? args) = ResolveShortcutTarget(lnk);
                if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath)) continue;
                if (!targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (ShouldIgnoreExecutable(targetPath)) continue;

                AddCandidate(byName, linkName, targetPath, args);
            }
        }

        // 2. Scan %LOCALAPPDATA%\Programs and Program Files for well-known AI executables
        string localPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        string[] scanRoots =
        {
            localPrograms,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (string root in scanRoots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(root);
            }
            catch
            {
                continue;
            }

            foreach (string sub in subDirs)
            {
                string dirName = Path.GetFileName(sub);
                KnownAppRule? rule = MatchKnownRule(dirName);
                if (rule is null) continue;

                string? exe = FindPrimaryExeInDirectory(sub, rule.Keywords);
                if (exe is not null)
                {
                    AddCandidate(byName, rule.CanonicalName, exe, null);
                }
            }
        }

        return byName.Values
            .OrderByDescending(a => a.IsKnownAiApp)
            .ThenBy(a => a.IsKnownAiApp ? GetKnownAppPriority(a.Name) : 999)
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static InstalledAppInfo? CreateFromFilePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;

        string resolvedPath = filePath;
        string? args = null;
        string displayName = Path.GetFileNameWithoutExtension(filePath);

        if (filePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            (string? target, string? lnkArgs) = ResolveShortcutTarget(filePath);
            if (!string.IsNullOrWhiteSpace(target) && File.Exists(target))
            {
                resolvedPath = target;
                args = lnkArgs;
            }
        }

        KnownAppRule? rule = MatchKnownRule(displayName) ?? MatchKnownRule(Path.GetFileNameWithoutExtension(resolvedPath));
        string procName = Path.GetFileNameWithoutExtension(resolvedPath);

        return new InstalledAppInfo
        {
            Id = $"app-{SanitizeId(rule?.CanonicalName ?? displayName)}",
            Name = rule?.CanonicalName ?? displayName,
            Path = resolvedPath,
            ProcessName = procName,
            Arguments = args,
            SuggestedGroup = rule?.Group ?? DockGroup.Custom,
            IsKnownAiApp = rule is not null
        };
    }

    private static void AddCandidate(Dictionary<string, InstalledAppInfo> map, string rawName, string exePath, string? args)
    {
        string procName = Path.GetFileNameWithoutExtension(exePath);
        KnownAppRule? rule = MatchKnownRule(rawName) ?? MatchKnownRule(procName);
        string name = rule?.CanonicalName ?? rawName.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        if (map.ContainsKey(name)) return;

        map[name] = new InstalledAppInfo
        {
            Id = $"app-{SanitizeId(name)}",
            Name = name,
            Path = exePath,
            ProcessName = procName,
            Arguments = args,
            SuggestedGroup = rule?.Group ?? DockGroup.Custom,
            IsKnownAiApp = rule is not null
        };
    }

    private static KnownAppRule? MatchKnownRule(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string lower = text.Trim().ToLowerInvariant();
        foreach (KnownAppRule rule in KnownAiApps)
        {
            foreach (string kw in rule.Keywords)
            {
                if (lower == kw || lower.StartsWith(kw + " ", StringComparison.Ordinal) || lower.Contains(kw, StringComparison.Ordinal))
                {
                    // Guard against short keyword false positives like "jan" inside unrelated words
                    if (kw.Length <= 4 && lower != kw && !lower.StartsWith(kw + " ", StringComparison.Ordinal) && !lower.EndsWith(" " + kw, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    return rule;
                }
            }
        }
        return null;
    }

    private static int GetKnownAppPriority(string name)
    {
        KnownAppRule? rule = MatchKnownRule(name);
        return rule?.Priority ?? 500;
    }

    private static string? FindPrimaryExeInDirectory(string dir, string[] keywords)
    {
        try
        {
            string[] exes = Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly);
            foreach (string exe in exes)
            {
                string file = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
                if (ShouldIgnoreExecutable(exe)) continue;
                if (keywords.Any(k => file.Contains(k.Replace(" ", string.Empty), StringComparison.Ordinal)))
                {
                    return exe;
                }
            }
            return exes.FirstOrDefault(e => !ShouldIgnoreExecutable(e));
        }
        catch
        {
            return null;
        }
    }

    private static bool ShouldIgnoreShortcut(string name)
    {
        string lower = name.ToLowerInvariant();
        return lower.Contains("uninstall", StringComparison.Ordinal)
            || lower.Contains("unins", StringComparison.Ordinal)
            || lower.Contains("readme", StringComparison.Ordinal)
            || lower.Contains("help", StringComparison.Ordinal)
            || lower.Contains("update", StringComparison.Ordinal)
            || lower.Contains("documentation", StringComparison.Ordinal);
    }

    private static bool ShouldIgnoreExecutable(string path)
    {
        string file = Path.GetFileName(path).ToLowerInvariant();
        return file.StartsWith("unins", StringComparison.Ordinal)
            || file.Contains("uninstall", StringComparison.Ordinal)
            || file.Contains("crashpad", StringComparison.Ordinal)
            || file.Contains("updater", StringComparison.Ordinal)
            || file == "cmd.exe"
            || file == "msiexec.exe";
    }

    public static (string? TargetPath, string? Arguments) ResolveShortcutTarget(string lnkPath)
    {
        object? shell = null;
        object? shortcut = null;
        try
        {
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return (null, null);
            shell = Activator.CreateInstance(shellType);
            if (shell is null) return (null, null);

            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                null,
                shell,
                new object[] { lnkPath },
                CultureInfo.InvariantCulture);

            if (shortcut is null) return (null, null);
            Type scType = shortcut.GetType();
            string? target = scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null, CultureInfo.InvariantCulture) as string;
            string? args = scType.InvokeMember("Arguments", BindingFlags.GetProperty, null, shortcut, null, CultureInfo.InvariantCulture) as string;
            return (string.IsNullOrWhiteSpace(target) ? null : target, string.IsNullOrWhiteSpace(args) ? null : args);
        }
        catch
        {
            return (null, null);
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    private static DockSlot CreateWebSlot(string id, string title, string url, string monogram, bool pinned) => new()
    {
        Id = id,
        CanonicalName = title,
        Group = DockGroup.Custom,
        Destination = new DockDestination
        {
            Kind = DestinationKind.WebWorkspace,
            AppId = id,
            WebUrl = url,
            BadgeGlyph = "globe",
            BadgeMonogram = monogram
        },
        IsPinnedToRail = pinned
    };

    private static string SanitizeId(string value)
    {
        char[] chars = value.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray();
        return new string(chars).Trim('-');
    }
}
