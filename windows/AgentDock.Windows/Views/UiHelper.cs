using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AgentDock.Windows.Models;
using AgentDock.Windows.Services;
using AgentDock.Windows.Themes;

namespace AgentDock.Windows.Views;

internal static class UiHelper
{
    public static readonly FontFamily UiFont = new("Segoe UI Variable Text, Microsoft JhengHei UI, Segoe UI");
    public static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, Courier New");

    public static UIElement CreateVectorIcon(string name, double size, Brush strokeOrFill, bool filled = false)
    {
        string pathData = name switch
        {
            "tray" => "M3,13 L5,5 L19,5 L21,13 L21,19 L3,19 Z M3,13 L8,13 L9.5,15.5 L14.5,15.5 L16,13 L21,13",
            "grid" => "M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
            "refresh" => "M20,12 A8,8 0 1 1 17.5,6.2 M20,4 V9 H15",
            "close" => "M6,6 L18,18 M18,6 L6,18",
            "gear" => "M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z M12,2 V4.5 M12,19.5 V22 M4.9,4.9 L6.7,6.7 M17.3,17.3 L19.1,19.1 M2,12 H4.5 M19.5,12 H22 M4.9,19.1 L6.7,17.3 M17.3,6.7 L19.1,4.9",
            "folder" => "M3,6 L9,6 L11,8.5 L21,8.5 L21,19 L3,19 Z",
            "trash" => "M4,6 H20 M9,6 V4 H15 V6 M7,6 L8,20 H16 L17,6",
            "search" => "M10.5,4 A6.5,6.5 0 1 0 10.5,17 A6.5,6.5 0 1 0 10.5,4 Z M15.5,15.5 L20.5,20.5",
            "terminal" => "M4,6 L10,12 L4,18 M12,18 H20",
            "globe" => "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M3,12 H21 M12,3 C9,6.5 9,17.5 12,21 M12,3 C15,6.5 15,17.5 12,21",
            "shield" => "M12,3 L19,6 V12 C19,16.5 15.8,19.8 12,21 C8.2,19.8 5,16.5 5,12 V6 Z",
            "check" => "M5,12.5 L9.5,17 L19,7.5",
            "bell" => "M18,16 V11 A6,6 0 0 0 6,11 V16 L4,18 H20 Z M10,20 A2,2 0 0 0 14,20",
            "eye-off" => "M3,12 C5.5,7.5 8.5,6 12,6 C15.5,6 18.5,7.5 21,12 C18.5,16.5 15.5,18 12,18 C8.5,18 5.5,16.5 3,12 Z M4,4 L20,20",
            "fit" => "M3,5 H21 V19 H3 Z M9,5 V19",
            "up" => "M6,15 L12,9 L18,15",
            "down" => "M6,9 L12,15 L18,9",
            "spark" => "M12,3 L14.2,9.8 L21,12 L14.2,14.2 L12,21 L9.8,14.2 L3,12 L9.8,9.8 Z",
            "file" => "M6,3 H14 L19,8 V21 H6 Z M14,3 V8 H19",
            _ => "M12,4 A8,8 0 1 0 12,20 A8,8 0 1 0 12,4 Z"
        };

        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = filled ? null : strokeOrFill,
            Fill = filled ? strokeOrFill : null,
            StrokeThickness = 1.85,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Child = path
        };
    }

    public static UIElement CreateSlotArtwork(DockSlot slot, double boxSize, DockThemePalette palette, AppIconService iconService)
    {
        BitmapSource? icon = iconService.GetIcon(slot);
        if (icon is not null)
        {
            var img = new Image
            {
                Source = icon,
                Width = boxSize - 8,
                Height = boxSize - 8,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

            return new Border
            {
                Width = boxSize,
                Height = boxSize,
                CornerRadius = new CornerRadius(boxSize * 0.24),
                Background = palette.IsEffectiveDark
                    ? DockThemePalette.CreateBrush("#FFFFFF", 0.06)
                    : DockThemePalette.CreateBrush("#000000", 0.04),
                BorderBrush = palette.IsEffectiveDark
                    ? DockThemePalette.CreateBrush("#FFFFFF", 0.14)
                    : DockThemePalette.CreateBrush("#000000", 0.08),
                BorderThickness = new Thickness(1),
                Child = img
            };
        }

        // Cohesive obsidian squircle badge for CLI / Web / fallback apps
        string mono = !string.IsNullOrWhiteSpace(slot.Destination.BadgeMonogram)
            ? slot.Destination.BadgeMonogram!
            : slot.DisplayLabel[..Math.Min(2, slot.DisplayLabel.Length)].ToUpperInvariant();

        string glyph = slot.Destination.BadgeGlyph
            ?? (slot.Destination.Kind == DestinationKind.WebWorkspace ? "globe"
                : slot.Destination.Kind == DestinationKind.CliSession ? "terminal"
                : "spark");

        var bg = new LinearGradientBrush(
            DockThemePalette.ParseHex("#262F3D"),
            DockThemePalette.ParseHex("#121720"),
            new Point(0, 0),
            new Point(1, 1));
        bg.Freeze();

        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        stack.Children.Add(CreateVectorIcon(glyph, Math.Max(11, boxSize * 0.26), palette.FocusBrush));
        stack.Children.Add(new TextBlock
        {
            Text = mono,
            FontFamily = MonoFont,
            FontSize = Math.Max(9.5, boxSize * 0.21),
            FontWeight = FontWeights.Bold,
            Foreground = DockThemePalette.CreateBrush("#F2F5FA", 0.94),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        });

        return new Border
        {
            Width = boxSize - 4,
            Height = boxSize - 4,
            CornerRadius = new CornerRadius(boxSize * 0.25),
            Background = bg,
            BorderBrush = DockThemePalette.CreateBrush("#FFFFFF", 0.22),
            BorderThickness = new Thickness(1),
            Child = stack
        };
    }

    public static Button CreateIconCircleButton(string iconName, DockThemePalette palette, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 26,
            Height = 26,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = tooltip,
            Padding = new Thickness(0),
            Content = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = palette.SubSurfaceBrush,
                Child = CreateVectorIcon(iconName, 12, palette.SecondaryTextBrush)
            }
        };
        btn.Template = CreateCleanButtonTemplate();
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static ControlTemplate CreateCleanButtonTemplate()
    {
        var factory = new FrameworkElementFactory(typeof(ContentPresenter));
        factory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        factory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        return new ControlTemplate(typeof(Button)) { VisualTree = factory };
    }
}
