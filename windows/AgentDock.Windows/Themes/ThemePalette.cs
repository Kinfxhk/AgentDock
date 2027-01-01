using System;
using System.Collections.Generic;
using System.Windows.Media;
using Microsoft.Win32;

namespace AgentDock.Windows.Themes;

public enum DockThemeId
{
    NativeGlass,
    ObsidianGold,
    GraphiteIce,
    MidnightVolt,
    WarmPaper
}

public sealed class DockThemePalette
{
    public DockThemeId Id { get; init; }
    public string RawId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ShortTag { get; init; } = string.Empty;
    public bool UsesSystemAppearance { get; init; }
    public bool PrefersDarkAppearance { get; init; }
    public string BaseTintHex { get; init; } = "#10141A";
    public double BaseTintOpacity { get; init; } = 0.84;
    public string ScrimHex { get; init; } = "#0D1117";
    public double ContentScrimOpacity { get; init; } = 0.34;
    public string OpaqueFallbackHex { get; init; } = "#10141A";
    public string PrimaryTextHex { get; init; } = "#F2F4F7";
    public string SecondaryTextHex { get; init; } = "#A7B0BC";
    public string TertiaryTextHex { get; init; } = "#7E8898";
    public string FocusHex { get; init; } = "#F6B93B";
    public string FocusInkHex { get; init; } = "#1A1200";
    public string AttentionHex { get; init; } = "#F2A24A";
    public string SuccessHex { get; init; } = "#36D896";
    public string FailureHex { get; init; } = "#FF6F6F";
    public string RunningDotHex { get; init; } = "#E3E7EE";
    public string HairlineHex { get; init; } = "#FFFFFF";
    public double HairlineOpacity { get; init; } = 0.16;

    public bool IsEffectiveDark => UsesSystemAppearance ? IsWindowsDarkMode() : PrefersDarkAppearance;

    public SolidColorBrush PrimaryTextBrush => CreateBrush(PrimaryTextHex);
    public SolidColorBrush SecondaryTextBrush => CreateBrush(SecondaryTextHex);
    public SolidColorBrush TertiaryTextBrush => CreateBrush(TertiaryTextHex);
    public SolidColorBrush FocusBrush => CreateBrush(FocusHex);
    public SolidColorBrush FocusInkBrush => CreateBrush(FocusInkHex);
    public SolidColorBrush AttentionBrush => CreateBrush(AttentionHex);
    public SolidColorBrush SuccessBrush => CreateBrush(SuccessHex);
    public SolidColorBrush FailureBrush => CreateBrush(FailureHex);
    public SolidColorBrush RunningDotBrush => CreateBrush(RunningDotHex, 0.86);
    public SolidColorBrush HairlineBrush => CreateBrush(HairlineHex, HairlineOpacity);
    public SolidColorBrush BadgeCutoutBrush => CreateBrush(OpaqueFallbackHex);
    public SolidColorBrush OpaqueFallbackBrush => CreateBrush(OpaqueFallbackHex);

    public SolidColorBrush SubSurfaceBrush => IsEffectiveDark
        ? CreateBrush("#FFFFFF", 0.068)
        : CreateBrush("#000000", 0.055);

    public SolidColorBrush HoverSurfaceBrush => IsEffectiveDark
        ? CreateBrush("#FFFFFF", 0.115)
        : CreateBrush("#000000", 0.088);

    public SolidColorBrush CardBorderBrush => IsEffectiveDark
        ? CreateBrush("#FFFFFF", 0.09)
        : CreateBrush("#000000", 0.09);

    public SolidColorBrush FocusTintBrush => CreateBrush(FocusHex, 0.16);
    public SolidColorBrush AttentionTintBrush => CreateBrush(AttentionHex, 0.18);
    public SolidColorBrush SpecularRimBrush => IsEffectiveDark
        ? CreateBrush("#FFFFFF", 0.20)
        : CreateBrush("#25221E", 0.16);

    public Brush CreateSurfaceBrush(double scrimScale)
    {
        double clampedScale = Math.Clamp(scrimScale, 0.0, 1.6);
        double alpha;
        if (Id == DockThemeId.NativeGlass)
        {
            alpha = Math.Clamp(0.68 + (clampedScale - 1.0) * 0.18, 0.45, 0.94);
        }
        else
        {
            alpha = Math.Clamp(BaseTintOpacity + (clampedScale - 1.0) * 0.16, 0.56, 0.96);
        }

        Color topColor = ParseHex(BaseTintHex, alpha);
        Color bottomColor = ParseHex(ScrimHex, Math.Clamp(alpha + 0.06, 0.0, 0.98));
        var brush = new LinearGradientBrush(topColor, bottomColor, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        brush.Freeze();
        return brush;
    }

    public static Color ParseHex(string hex, double opacity = 1.0)
    {
        string cleaned = hex.Trim().TrimStart('#');
        if (cleaned.Length != 6)
        {
            return Color.FromArgb((byte)(Math.Clamp(opacity, 0, 1) * 255), 24, 28, 36);
        }

        byte r = Convert.ToByte(cleaned.Substring(0, 2), 16);
        byte g = Convert.ToByte(cleaned.Substring(2, 2), 16);
        byte b = Convert.ToByte(cleaned.Substring(4, 2), 16);
        byte a = (byte)Math.Round(Math.Clamp(opacity, 0.0, 1.0) * 255.0);
        return Color.FromArgb(a, r, g, b);
    }

    public static SolidColorBrush CreateBrush(string hex, double opacity = 1.0)
    {
        var b = new SolidColorBrush(ParseHex(hex, opacity));
        b.Freeze();
        return b;
    }

    public static bool IsWindowsDarkMode()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            if (value is int intVal)
            {
                return intVal == 0;
            }
        }
        catch
        {
            // Default to dark if registry unavailable
        }
        return true;
    }
}

public static class ThemeRegistry
{
    public static IReadOnlyList<DockThemeId> AllThemes { get; } = new[]
    {
        DockThemeId.NativeGlass,
        DockThemeId.ObsidianGold,
        DockThemeId.GraphiteIce,
        DockThemeId.MidnightVolt,
        DockThemeId.WarmPaper
    };

    public static DockThemeId FromRawId(string? rawId) => rawId switch
    {
        "native_glass" => DockThemeId.NativeGlass,
        "obsidian_gold" => DockThemeId.ObsidianGold,
        "graphite_ice" => DockThemeId.GraphiteIce,
        "midnight_volt" => DockThemeId.MidnightVolt,
        "warm_paper" => DockThemeId.WarmPaper,
        _ => DockThemeId.ObsidianGold
    };

    public static string ToRawId(DockThemeId id) => id switch
    {
        DockThemeId.NativeGlass => "native_glass",
        DockThemeId.ObsidianGold => "obsidian_gold",
        DockThemeId.GraphiteIce => "graphite_ice",
        DockThemeId.MidnightVolt => "midnight_volt",
        DockThemeId.WarmPaper => "warm_paper",
        _ => "obsidian_gold"
    };

    public static DockThemePalette GetPalette(DockThemeId id)
    {
        bool systemDark = DockThemePalette.IsWindowsDarkMode();

        return id switch
        {
            DockThemeId.NativeGlass => systemDark
                ? new DockThemePalette
                {
                    Id = DockThemeId.NativeGlass,
                    RawId = "native_glass",
                    DisplayName = "原生液態玻璃",
                    ShortTag = "Native",
                    UsesSystemAppearance = true,
                    PrefersDarkAppearance = true,
                    BaseTintHex = "#202530",
                    BaseTintOpacity = 0.72,
                    ScrimHex = "#181C24",
                    ContentScrimOpacity = 0.22,
                    OpaqueFallbackHex = "#1C1F26",
                    PrimaryTextHex = "#FFFFFF",
                    SecondaryTextHex = "#D8E0EB",
                    TertiaryTextHex = "#B0BAC9",
                    FocusHex = "#4DA3FF",
                    FocusInkHex = "#FFFFFF",
                    AttentionHex = "#FF9F0A",
                    SuccessHex = "#30D158",
                    FailureHex = "#FF453A",
                    RunningDotHex = "#FFFFFF",
                    HairlineHex = "#FFFFFF",
                    HairlineOpacity = 0.22
                }
                : new DockThemePalette
                {
                    Id = DockThemeId.NativeGlass,
                    RawId = "native_glass",
                    DisplayName = "原生液態玻璃",
                    ShortTag = "Native",
                    UsesSystemAppearance = true,
                    PrefersDarkAppearance = false,
                    BaseTintHex = "#F4F7FB",
                    BaseTintOpacity = 0.78,
                    ScrimHex = "#EAEFF5",
                    ContentScrimOpacity = 0.22,
                    OpaqueFallbackHex = "#EFF3F8",
                    PrimaryTextHex = "#1B222C",
                    SecondaryTextHex = "#4E5968",
                    TertiaryTextHex = "#727E8E",
                    FocusHex = "#0067C0",
                    FocusInkHex = "#FFFFFF",
                    AttentionHex = "#D47A00",
                    SuccessHex = "#14804A",
                    FailureHex = "#C42B1C",
                    RunningDotHex = "#243040",
                    HairlineHex = "#1B222C",
                    HairlineOpacity = 0.16
                },

            DockThemeId.ObsidianGold => new DockThemePalette
            {
                Id = DockThemeId.ObsidianGold,
                RawId = "obsidian_gold",
                DisplayName = "曜石金 Obsidian",
                ShortTag = "Obsidian",
                UsesSystemAppearance = false,
                PrefersDarkAppearance = true,
                BaseTintHex = "#131922",
                BaseTintOpacity = 0.87,
                ScrimHex = "#0D1117",
                ContentScrimOpacity = 0.34,
                OpaqueFallbackHex = "#10141A",
                PrimaryTextHex = "#F2F4F7",
                SecondaryTextHex = "#A7B0BC",
                TertiaryTextHex = "#7E8898",
                FocusHex = "#F6B93B",
                FocusInkHex = "#1A1200",
                AttentionHex = "#F2A24A",
                SuccessHex = "#36D896",
                FailureHex = "#FF6F6F",
                RunningDotHex = "#E3E7EE",
                HairlineHex = "#FFFFFF",
                HairlineOpacity = 0.16
            },

            DockThemeId.GraphiteIce => new DockThemePalette
            {
                Id = DockThemeId.GraphiteIce,
                RawId = "graphite_ice",
                DisplayName = "冷鉛藍 Graphite",
                ShortTag = "Ice",
                UsesSystemAppearance = false,
                PrefersDarkAppearance = true,
                BaseTintHex = "#121C2A",
                BaseTintOpacity = 0.86,
                ScrimHex = "#0E1621",
                ContentScrimOpacity = 0.32,
                OpaqueFallbackHex = "#121B28",
                PrimaryTextHex = "#F2F6FB",
                SecondaryTextHex = "#A9B8CB",
                TertiaryTextHex = "#7E90A8",
                FocusHex = "#6FC9FF",
                FocusInkHex = "#061522",
                AttentionHex = "#F4AE52",
                SuccessHex = "#36D896",
                FailureHex = "#FF7272",
                RunningDotHex = "#DCE8F7",
                HairlineHex = "#CFE6FF",
                HairlineOpacity = 0.18
            },

            DockThemeId.MidnightVolt => new DockThemePalette
            {
                Id = DockThemeId.MidnightVolt,
                RawId = "midnight_volt",
                DisplayName = "深夜青檸 Volt",
                ShortTag = "Volt",
                UsesSystemAppearance = false,
                PrefersDarkAppearance = true,
                BaseTintHex = "#13191A",
                BaseTintOpacity = 0.88,
                ScrimHex = "#0E1213",
                ContentScrimOpacity = 0.35,
                OpaqueFallbackHex = "#131719",
                PrimaryTextHex = "#F3F6F4",
                SecondaryTextHex = "#A6B2AD",
                TertiaryTextHex = "#7C8A84",
                FocusHex = "#C9F24B",
                FocusInkHex = "#131B00",
                AttentionHex = "#F2A24A",
                SuccessHex = "#36D896",
                FailureHex = "#FF6F6F",
                RunningDotHex = "#E6EFEA",
                HairlineHex = "#FFFFFF",
                HairlineOpacity = 0.15
            },

            DockThemeId.WarmPaper => new DockThemePalette
            {
                Id = DockThemeId.WarmPaper,
                RawId = "warm_paper",
                DisplayName = "暖紙白 Paper",
                ShortTag = "Paper",
                UsesSystemAppearance = false,
                PrefersDarkAppearance = false,
                BaseTintHex = "#F7F3EB",
                BaseTintOpacity = 0.90,
                ScrimHex = "#EFE9DD",
                ContentScrimOpacity = 0.42,
                OpaqueFallbackHex = "#F4EFE6",
                PrimaryTextHex = "#25221E",
                SecondaryTextHex = "#57524A",
                TertiaryTextHex = "#7A7369",
                FocusHex = "#805300",
                FocusInkHex = "#FFFFFF",
                AttentionHex = "#994B05",
                SuccessHex = "#116348",
                FailureHex = "#AD2D3B",
                RunningDotHex = "#3C3832",
                HairlineHex = "#25221E",
                HairlineOpacity = 0.14
            },

            _ => GetPalette(DockThemeId.ObsidianGold)
        };
    }
}
