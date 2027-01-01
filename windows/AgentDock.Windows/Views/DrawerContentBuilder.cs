using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AgentDock.Windows.Models;
using AgentDock.Windows.State;
using AgentDock.Windows.Themes;
using Forms = System.Windows.Forms;

namespace AgentDock.Windows.Views;

internal sealed class DrawerContentBuilder
{
    private readonly DockViewModel _vm;
    private readonly Action _beginModal;
    private readonly Action _endModal;

    private int _moreTabIndex;
    private string _appSearchFilter = string.Empty;
    private bool _editingAlias;

    public DrawerContentBuilder(DockViewModel vm, Action beginModal, Action endModal)
    {
        _vm = vm;
        _beginModal = beginModal;
        _endModal = endModal;
    }

    public UIElement Build(ActiveDrawerKind kind) => kind switch
    {
        ActiveDrawerKind.Inbox => BuildInboxView(),
        ActiveDrawerKind.More => BuildMoreView(),
        ActiveDrawerKind.Resume => BuildResumeView(),
        ActiveDrawerKind.DropStaging => BuildDropStagingView(),
        ActiveDrawerKind.QuickPalette => BuildQuickPaletteView(),
        _ => new Grid()
    };

    // =========================================================================
    // 1. Attention Inbox Drawer (工作匣 · 待處理)
    // =========================================================================
    private Grid BuildInboxView()
    {
        DockThemePalette p = _vm.Palette;
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header
        var header = new DockPanel { Margin = new Thickness(18, 16, 18, 12) };
        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(rightButtons, Dock.Right);

        Button refreshBtn = UiHelper.CreateIconCircleButton("refresh", p, "即時同步工作狀態", () => _ = _vm.RefreshLiveDiagnosticsAsync());
        refreshBtn.Margin = new Thickness(0, 0, 6, 0);
        rightButtons.Children.Add(refreshBtn);
        rightButtons.Children.Add(UiHelper.CreateIconCircleButton("close", p, "關閉 (ESC)", () => _vm.CloseDrawer()));
        header.Children.Add(rightButtons);

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = "工作匣 · 待處理",
            FontFamily = UiHelper.UiFont,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (_vm.AttentionCount > 0)
        {
            titleStack.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = p.AttentionTintBrush,
                Padding = new Thickness(8, 2, 8, 3),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = $"{_vm.AttentionCount} 個對話",
                    FontFamily = UiHelper.MonoFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.AttentionBrush
                }
            });
        }
        header.Children.Add(titleStack);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        AddDivider(root, 1, p);

        // Scrollable Body
        var bodyStack = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        List<WorkItem> waiting = _vm.HumanAttentionItems;
        List<WorkItem> errors = _vm.ActionableErrorItems;
        List<WorkItem> completed = _vm.RecentCompletedItems;
        List<WorkItem> running = _vm.RunningWorkItems;

        if (waiting.Count == 0 && errors.Count == 0 && completed.Count == 0 && running.Count == 0)
        {
            bodyStack.Children.Add(BuildInboxEmptyState(p));
        }
        else
        {
            int idx = 1;
            if (waiting.Count > 0)
            {
                bodyStack.Children.Add(BuildSectionHeader("等你回覆", "數字鍵 1–9 直達", p));
                foreach (WorkItem item in waiting)
                {
                    bodyStack.Children.Add(BuildWorkItemCard(item, idx++, p.AttentionBrush, p));
                }
            }

            if (errors.Count > 0)
            {
                bodyStack.Children.Add(BuildSectionHeader("需要處理", "已確認出錯", p, topMargin: 10));
                foreach (WorkItem item in errors)
                {
                    bodyStack.Children.Add(BuildWorkItemCard(item, idx++, p.FailureBrush, p));
                }
            }

            if (completed.Count > 0)
            {
                bodyStack.Children.Add(BuildSectionHeader("剛完成 · 收件跟進", "不會增加琥珀計數", p, topMargin: 10));
                foreach (WorkItem item in completed)
                {
                    bodyStack.Children.Add(BuildWorkItemCard(item, idx++, p.SuccessBrush, p));
                }
            }

            if (running.Count > 0)
            {
                bodyStack.Children.Add(BuildSectionHeader($"執行中（{running.Count}）", "可點鈴鐺追蹤完成", p, topMargin: 10));
                foreach (WorkItem item in running)
                {
                    bodyStack.Children.Add(BuildWorkItemCard(item, null, p.SecondaryTextBrush, p));
                }
            }
        }

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = bodyStack
        };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);

        AddDivider(root, 3, p);

        // Footer
        var footer = new DockPanel { Margin = new Thickness(18, 11, 18, 12) };
        var demoBtn = CreateTextButton("發送測試提醒", p.FocusBrush, 11.5, FontWeights.SemiBold, () => _vm.InjectDemoAttentionEvent());
        DockPanel.SetDock(demoBtn, Dock.Right);
        footer.Children.Add(demoBtn);

        var statusStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        statusStack.Children.Add(new Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = _vm.IsPipeListening ? p.SuccessBrush : p.TertiaryTextBrush,
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        statusStack.Children.Add(new TextBlock
        {
            Text = _vm.IsPipeListening ? "本機 Named Pipe 匯流排運行中" : "本機事件匯流排已停用",
            FontFamily = UiHelper.UiFont,
            FontSize = 11,
            Foreground = p.SecondaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        footer.Children.Add(statusStack);

        Grid.SetRow(footer, 4);
        root.Children.Add(footer);
        return root;
    }

    private StackPanel BuildInboxEmptyState(DockThemePalette p)
    {
        var wrap = new StackPanel();
        var card = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = p.SubSurfaceBrush,
            Padding = new Thickness(14),
            Margin = new Thickness(0, 2, 0, 10)
        };
        var row = new DockPanel();
        var iconHost = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = DockThemePalette.CreateBrush(p.SuccessHex, 0.16),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Child = UiHelper.CreateVectorIcon("check", 14, p.SuccessBrush)
        };
        DockPanel.SetDock(iconHost, Dock.Left);
        row.Children.Add(iconHost);

        var textStack = new StackPanel();
        textStack.Children.Add(new TextBlock
        {
            Text = "目前無 Agent 等你回覆",
            FontFamily = UiHelper.UiFont,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush
        });
        textStack.Children.Add(new TextBlock
        {
            Text = "所有工作平靜進行中。當 Agent 需要審批或完成追蹤任務時會即時出現於此。",
            FontFamily = UiHelper.UiFont,
            FontSize = 11.5,
            Foreground = p.SecondaryTextBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });
        row.Children.Add(textStack);
        card.Child = row;
        wrap.Children.Add(card);

        wrap.Children.Add(new TextBlock
        {
            Text = $@"提示：可於「設定 → 整合與快捷鍵」複製 PowerShell / Python 範例，將任何本機 Agent Hook 推送至 {_vm.PipeServer.PipeFullPath}。",
            FontFamily = UiHelper.UiFont,
            FontSize = 11,
            Foreground = p.TertiaryTextBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 0, 4, 0)
        });
        return wrap;
    }

    private Border BuildWorkItemCard(WorkItem item, int? numberHint, Brush accent, DockThemePalette p)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = p.SubSurfaceBrush,
            BorderBrush = p.CardBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 9, 10, 9),
            Margin = new Thickness(0, 0, 0, 8),
            Cursor = Cursors.Hand
        };

        card.MouseEnter += (_, _) => card.Background = p.HoverSurfaceBrush;
        card.MouseLeave += (_, _) => card.Background = p.SubSurfaceBrush;
        card.MouseLeftButtonUp += (_, _) =>
        {
            _vm.CloseDrawer();
            Services.RoutingService.OpenWorkItem(item, _vm.Config.Slots);
        };

        var row = new DockPanel();

        // Right controls: output folder, watch bell, numeric keycap, dismiss X
        var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(rightStack, Dock.Right);

        if (!string.IsNullOrWhiteSpace(item.OutputFilePath))
        {
            var folderBtn = CreateSmallIconBtn("folder", p.FocusBrush, p, "在檔案總管顯示檔案", () => Services.RoutingService.RevealInExplorer(item.OutputFilePath!));
            folderBtn.Margin = new Thickness(4, 0, 0, 0);
            rightStack.Children.Add(folderBtn);
        }

        if (item.State == WorkStateKind.Running)
        {
            var bellBtn = CreateSmallIconBtn("bell", item.IsWatched ? p.FocusBrush : p.TertiaryTextBrush, p, "完成時提醒我", () => _vm.ToggleWatchWorkItem(item.Id));
            bellBtn.Margin = new Thickness(4, 0, 0, 0);
            rightStack.Children.Add(bellBtn);
        }

        if (numberHint is >= 1 and <= 9)
        {
            rightStack.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = p.SubSurfaceBrush,
                BorderBrush = p.HairlineBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(6, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = numberHint.Value.ToString(CultureInfo.InvariantCulture),
                    FontFamily = UiHelper.MonoFont,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.SecondaryTextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
        }

        var dismissBtn = CreateSmallIconBtn("close", p.TertiaryTextBrush, p, "清除此項目", () => _vm.DismissWorkItem(item.Id));
        dismissBtn.Margin = new Thickness(4, 0, 0, 0);
        rightStack.Children.Add(dismissBtn);
        row.Children.Add(rightStack);

        // Left app icon
        DockSlot? matchedSlot = _vm.Config.Slots.FirstOrDefault(s =>
            string.Equals(s.Destination.AppId, item.AppId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(s.CanonicalName, item.AppDisplayName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(s.DisplayLabel, item.AppDisplayName, StringComparison.OrdinalIgnoreCase));

        UIElement iconEl;
        if (matchedSlot is not null)
        {
            iconEl = UiHelper.CreateSlotArtwork(matchedSlot, 34, p, _vm.IconService);
        }
        else
        {
            iconEl = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = DockThemePalette.CreateBrush(p.FocusHex, 0.16),
                Child = UiHelper.CreateVectorIcon("spark", 15, accent)
            };
        }
        var iconWrapper = new Border { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Child = iconEl };
        DockPanel.SetDock(iconWrapper, Dock.Left);
        row.Children.Add(iconWrapper);

        // Center text
        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = item.Title,
            FontFamily = UiHelper.UiFont,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        subRow.Children.Add(new TextBlock { Text = item.AppDisplayName, FontSize = 11, Foreground = p.SecondaryTextBrush });
        subRow.Children.Add(new TextBlock { Text = " · ", FontSize = 11, Foreground = p.TertiaryTextBrush });
        subRow.Children.Add(new TextBlock { Text = item.EnvironmentName, FontSize = 11, Foreground = p.SecondaryTextBrush });
        subRow.Children.Add(new TextBlock { Text = " · ", FontSize = 11, Foreground = p.TertiaryTextBrush });
        subRow.Children.Add(new TextBlock
        {
            Text = item.Subtitle,
            FontSize = 11,
            Foreground = accent,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 155
        });
        textStack.Children.Add(subRow);
        row.Children.Add(textStack);

        card.Child = row;
        return card;
    }

    // =========================================================================
    // 2. More Tools & Engine Room Drawer (更多工具與引擎室)
    // =========================================================================
    private Grid BuildMoreView()
    {
        DockThemePalette p = _vm.Palette;
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header
        var header = new DockPanel { Margin = new Thickness(18, 16, 18, 10) };
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(rightBtns, Dock.Right);
        Button gearBtn = UiHelper.CreateIconCircleButton("gear", p, "完整偏好設定", () =>
        {
            _vm.CloseDrawer();
            _vm.RequestOpenSettings(0);
        });
        gearBtn.Margin = new Thickness(0, 0, 6, 0);
        rightBtns.Children.Add(gearBtn);
        rightBtns.Children.Add(UiHelper.CreateIconCircleButton("close", p, "關閉 (ESC)", () => _vm.CloseDrawer()));
        header.Children.Add(rightBtns);

        header.Children.Add(new TextBlock
        {
            Text = "更多工具與引擎室",
            FontFamily = UiHelper.UiFont,
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Theme pills strip
        var themePanel = new WrapPanel { Margin = new Thickness(16, 0, 16, 10) };
        foreach (DockThemeId tid in ThemeRegistry.AllThemes)
        {
            DockThemePalette tp = ThemeRegistry.GetPalette(tid);
            bool selected = _vm.ThemeId == tid;
            DockThemeId captured = tid;

            var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pillRow.Children.Add(new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = tp.FocusBrush,
                Margin = new Thickness(0, 0, 5, 0)
            });
            pillRow.Children.Add(new TextBlock
            {
                Text = tp.ShortTag,
                FontSize = 11,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = selected ? p.FocusInkBrush : p.PrimaryTextBrush
            });

            var pill = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = selected ? p.FocusBrush : p.SubSurfaceBrush,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 4),
                Cursor = Cursors.Hand,
                Child = pillRow
            };
            pill.MouseLeftButtonUp += (_, _) => _vm.SetTheme(captured);
            themePanel.Children.Add(pill);
        }
        Grid.SetRow(themePanel, 1);
        root.Children.Add(themePanel);

        // Segmented tabs: 工具庫 | 引擎室 | 加程式 / 網頁
        string[] tabNames = { "工具庫", "引擎室", "加程式 / 網頁" };
        var segGrid = new Grid();
        for (int i = 0; i < tabNames.Length; i++)
        {
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int capturedIdx = i;
            bool on = _moreTabIndex == i;
            var tabBtn = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = on ? p.HoverSurfaceBrush : Brushes.Transparent,
                Padding = new Thickness(6, 6, 6, 6),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = tabNames[i],
                    FontSize = 12,
                    FontWeight = on ? FontWeights.SemiBold : FontWeights.Medium,
                    Foreground = on ? p.PrimaryTextBrush : p.SecondaryTextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            tabBtn.MouseLeftButtonUp += (_, _) =>
            {
                _moreTabIndex = capturedIdx;
                if (capturedIdx == 1) _ = _vm.RefreshLiveDiagnosticsAsync();
                _vm.ToggleDrawer(ActiveDrawerKind.More, 0.92);
                _vm.ToggleDrawer(ActiveDrawerKind.More, 0.92);
            };
            Grid.SetColumn(tabBtn, i);
            segGrid.Children.Add(tabBtn);
        }

        var segWrap = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = p.SubSurfaceBrush,
            Padding = new Thickness(3),
            Margin = new Thickness(16, 0, 16, 10),
            Child = segGrid
        };
        Grid.SetRow(segWrap, 2);
        root.Children.Add(segWrap);

        AddDivider(root, 3, p);

        // Tab content
        UIElement tabContent = _moreTabIndex switch
        {
            0 => BuildToolsLibrarySection(p),
            1 => BuildEngineRoomSection(p),
            _ => BuildAddAppWebSection(p)
        };

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border { Padding = new Thickness(16), Child = tabContent }
        };
        Grid.SetRow(scroll, 4);
        root.Children.Add(scroll);

        AddDivider(root, 5, p);

        // Bottom Quick Actions: Give-Way + Fit Beside Rail
        var bottomGrid = new Grid { Margin = new Thickness(16, 10, 16, 12) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        UIElement giveWayBtn = CreateFooterActionChip("eye-off", "暫時讓位 5s", "L", p, () => _vm.TriggerGiveWay(5));
        Grid.SetColumn(giveWayBtn, 0);
        bottomGrid.Children.Add(giveWayBtn);

        UIElement fitBtn = CreateFooterActionChip("fit", "貼齊側欄", "F", p, () =>
        {
            _vm.CloseDrawer();
            _vm.FitFrontWindowBesideRail();
        });
        Grid.SetColumn(fitBtn, 2);
        bottomGrid.Children.Add(fitBtn);

        Grid.SetRow(bottomGrid, 6);
        root.Children.Add(bottomGrid);

        return root;
    }

    private StackPanel BuildToolsLibrarySection(DockThemePalette p)
    {
        var stack = new StackPanel();
        stack.Children.Add(BuildSectionHeader("已偵測 AI 工具與 CLI（可一鍵釘上主欄）", $"主欄 {_vm.RailSlots.Count}/{DockViewModel.MaxRailSlots}", p));

        List<DockSlot> lib = _vm.LibrarySlots;
        if (lib.Count == 0)
        {
            stack.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = p.SubSurfaceBrush,
                Padding = new Thickness(12),
                Child = new TextBlock
                {
                    Text = "所有已偵測 AI 工具均已在主欄顯示。可切換至「加程式 / 網頁」或「偏好設定」加入更多工具。",
                    FontSize = 12,
                    Foreground = p.SecondaryTextBrush,
                    TextWrapping = TextWrapping.Wrap
                }
            });
            return stack;
        }

        foreach (DockSlot slot in lib)
        {
            DockSlot captured = slot;
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = p.SubSurfaceBrush,
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 7),
                Cursor = Cursors.Hand
            };
            card.MouseEnter += (_, _) => card.Background = p.HoverSurfaceBrush;
            card.MouseLeave += (_, _) => card.Background = p.SubSurfaceBrush;
            card.MouseLeftButtonUp += (_, _) =>
            {
                _vm.CloseDrawer();
                string? err = Services.RoutingService.OpenSlot(captured, _vm.Config.PreferredTerminal);
                if (!string.IsNullOrEmpty(err)) _vm.ShowToast(err);
            };

            var row = new DockPanel();
            var pinBtn = CreatePillActionButton("釘上主欄", p.FocusBrush, DockThemePalette.CreateBrush(p.FocusHex, 0.14), () => _vm.TogglePinToRail(captured.Id));
            DockPanel.SetDock(pinBtn, Dock.Right);
            row.Children.Add(pinBtn);

            var art = new Border { Margin = new Thickness(0, 0, 10, 0), Child = UiHelper.CreateSlotArtwork(captured, 30, p, _vm.IconService) };
            DockPanel.SetDock(art, Dock.Left);
            row.Children.Add(art);

            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = captured.DisplayLabel, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = p.PrimaryTextBrush });
            txt.Children.Add(new TextBlock
            {
                Text = captured.Destination.Kind == DestinationKind.CliSession
                    ? (captured.Destination.CliCommand ?? "CLI")
                    : (captured.Destination.WebUrl ?? "Windows App"),
                FontSize = 10.5,
                Foreground = p.SecondaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            row.Children.Add(txt);

            card.Child = row;
            stack.Children.Add(card);
        }

        return stack;
    }

    private StackPanel BuildEngineRoomSection(DockThemePalette p)
    {
        var stack = new StackPanel();
        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var recheckBtn = CreateTextButton("重新檢查", p.FocusBrush, 11, FontWeights.SemiBold, () => _ = _vm.RefreshLiveDiagnosticsAsync());
        DockPanel.SetDock(recheckBtn, Dock.Right);
        topBar.Children.Add(recheckBtn);
        topBar.Children.Add(new TextBlock
        {
            Text = "本機 AI 引擎室健康探測（限 127.0.0.1 只讀）",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.TertiaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        stack.Children.Add(topBar);

        foreach (LocalServiceStatus svc in _vm.ServiceStatuses)
        {
            Brush dotColor = svc.State switch
            {
                ServiceHealthState.Healthy => p.SuccessBrush,
                ServiceHealthState.ReachableAuthRequired => p.FocusBrush,
                ServiceHealthState.Unreachable => p.AttentionBrush,
                _ => p.TertiaryTextBrush
            };

            var row = new DockPanel();
            var detail = new TextBlock
            {
                Text = svc.Detail,
                FontFamily = UiHelper.MonoFont,
                FontSize = 11,
                Foreground = svc.State == ServiceHealthState.Stopped ? p.TertiaryTextBrush : p.SecondaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(detail, Dock.Right);
            row.Children.Add(detail);

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = dotColor, Margin = new Thickness(0, 0, 8, 0) });
            left.Children.Add(new TextBlock { Text = svc.Endpoint.Name, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = p.PrimaryTextBrush });
            row.Children.Add(left);

            stack.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = p.SubSurfaceBrush,
                Padding = new Thickness(11, 8, 11, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Child = row
            });
        }

        return stack;
    }

    private StackPanel BuildAddAppWebSection(DockThemePalette p)
    {
        var stack = new StackPanel();
        stack.Children.Add(BuildSectionHeader("加入本機程式至左側 Dock", "點擊即可釘選", p));

        var searchBox = CreateThemedTextBox(p, _appSearchFilter, "搜尋已安裝程式…");
        searchBox.Margin = new Thickness(0, 0, 0, 8);
        var listPanel = new StackPanel();

        void PopulateApps(string query)
        {
            listPanel.Children.Clear();
            IEnumerable<InstalledAppInfo> filtered = _vm.InstalledApps.Where(a =>
                string.IsNullOrWhiteSpace(query) || a.Name.Contains(query, StringComparison.OrdinalIgnoreCase));

            foreach (InstalledAppInfo app in filtered.Take(16))
            {
                InstalledAppInfo captured = app;
                bool onRail = _vm.RailSlots.Any(s =>
                    (!string.IsNullOrWhiteSpace(captured.Path) && string.Equals(s.Destination.AppPath, captured.Path, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrWhiteSpace(captured.AppUserModelId) && string.Equals(s.Destination.AppUserModelId, captured.AppUserModelId, StringComparison.OrdinalIgnoreCase)));

                var row = new DockPanel();
                if (onRail)
                {
                    var badge = new TextBlock { Text = "已在主欄", FontSize = 10.5, Foreground = p.SuccessBrush, VerticalAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(badge, Dock.Right);
                    row.Children.Add(badge);
                }
                else
                {
                    var addBtn = CreatePillActionButton("加入主欄", p.FocusBrush, DockThemePalette.CreateBrush(p.FocusHex, 0.14), () => _vm.AddInstalledApp(captured, true));
                    DockPanel.SetDock(addBtn, Dock.Right);
                    row.Children.Add(addBtn);
                }

                var bmp = _vm.IconService.GetIconForApp(captured);
                if (bmp is not null)
                {
                    var img = new Image { Source = bmp, Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    DockPanel.SetDock(img, Dock.Left);
                    row.Children.Add(img);
                }

                row.Children.Add(new TextBlock
                {
                    Text = captured.Name,
                    FontSize = 12,
                    Foreground = p.PrimaryTextBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                listPanel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = p.SubSurfaceBrush,
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 0, 0, 5),
                    Child = row
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _appSearchFilter = searchBox.Text;
            PopulateApps(_appSearchFilter);
        };
        PopulateApps(_appSearchFilter);

        stack.Children.Add(searchBox);
        stack.Children.Add(listPanel);

        // Quick Add Web AI Workspace
        stack.Children.Add(new Rectangle { Fill = p.HairlineBrush, Height = 1, Margin = new Thickness(0, 10, 0, 10) });
        stack.Children.Add(BuildSectionHeader("加入網頁 AI 工作區", "https://", p));

        var webTitleBox = CreateThemedTextBox(p, string.Empty, "名稱（如 Claude Web）");
        webTitleBox.Margin = new Thickness(0, 0, 0, 6);
        var webUrlBox = CreateThemedTextBox(p, string.Empty, "https://claude.ai");
        webUrlBox.Margin = new Thickness(0, 0, 0, 8);

        var addWebBtn = CreatePillActionButton("加入並釘上主欄", p.FocusInkBrush, p.FocusBrush, () =>
        {
            _vm.AddWebWorkspace(webTitleBox.Text, webUrlBox.Text, string.Empty, true);
            webTitleBox.Text = string.Empty;
            webUrlBox.Text = string.Empty;
        });
        addWebBtn.HorizontalAlignment = HorizontalAlignment.Right;

        stack.Children.Add(webTitleBox);
        stack.Children.Add(webUrlBox);
        stack.Children.Add(addWebBtn);

        return stack;
    }

    // =========================================================================
    // 3. Resume Work Drawer (接續工作)
    // =========================================================================
    private Grid BuildResumeView()
    {
        DockThemePalette p = _vm.Palette;
        DockSlot? slot = _vm.Config.Slots.FirstOrDefault(s => s.Id == _vm.ResumeSlotId);
        if (slot is null) return new Grid();

        (List<PinnedWorkDestination> pins, List<WorkItem> liveWork) = _vm.GetResumeDestinations(slot.Id);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header
        var header = new DockPanel { Margin = new Thickness(18, 16, 18, 12) };
        var closeBtn = UiHelper.CreateIconCircleButton("close", p, "關閉 (ESC)", () => _vm.CloseDrawer());
        DockPanel.SetDock(closeBtn, Dock.Right);
        header.Children.Add(closeBtn);

        var art = new Border { Margin = new Thickness(0, 0, 10, 0), Child = UiHelper.CreateSlotArtwork(slot, 32, p, _vm.IconService) };
        DockPanel.SetDock(art, Dock.Left);
        header.Children.Add(art);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = $"{slot.DisplayLabel} · 接續工作",
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush
        });
        if (!string.IsNullOrWhiteSpace(slot.CustomAlias))
        {
            titleStack.Children.Add(new TextBlock { Text = slot.CanonicalName, FontSize = 11, Foreground = p.TertiaryTextBrush });
        }
        header.Children.Add(titleStack);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        AddDivider(root, 1, p);

        // Scrollable Body
        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };

        // Pinned project folders header + Pin button
        var pinHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var pinFolderBtn = CreateTextButton("+ 釘選專案資料夾", p.FocusBrush, 11.5, FontWeights.SemiBold, () =>
        {
            _beginModal();
            try
            {
                using var dlg = new Forms.FolderBrowserDialog
                {
                    Description = $"選擇要釘選至 {slot.DisplayLabel} 的專案資料夾",
                    UseDescriptionForTitle = true
                };
                if (dlg.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    _vm.PinFolderDestination(slot.Id, dlg.SelectedPath);
                }
            }
            finally
            {
                _endModal();
            }
        });
        DockPanel.SetDock(pinFolderBtn, Dock.Right);
        pinHeader.Children.Add(pinFolderBtn);
        pinHeader.Children.Add(new TextBlock
        {
            Text = "釘選工作目的地",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.TertiaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        body.Children.Add(pinHeader);

        if (pins.Count == 0)
        {
            body.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = p.SubSurfaceBrush,
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock
                {
                    Text = $"未有釘選工作資料夾。釘選常用專案後，點擊即可直接用 {slot.DisplayLabel} 開啟。",
                    FontSize = 11.5,
                    Foreground = p.SecondaryTextBrush,
                    TextWrapping = TextWrapping.Wrap
                }
            });
        }
        else
        {
            for (int i = 0; i < pins.Count; i++)
            {
                PinnedWorkDestination pin = pins[i];
                var card = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Background = p.SubSurfaceBrush,
                    Padding = new Thickness(11, 8, 11, 8),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand
                };
                card.MouseEnter += (_, _) => card.Background = p.HoverSurfaceBrush;
                card.MouseLeave += (_, _) => card.Background = p.SubSurfaceBrush;
                card.MouseLeftButtonUp += (_, _) =>
                {
                    _vm.CloseDrawer();
                    Services.RoutingService.OpenPinnedWork(pin, slot);
                };

                var row = new DockPanel();
                var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(right, Dock.Right);
                if (i < 9)
                {
                    right.Children.Add(new Border
                    {
                        Width = 20,
                        Height = 20,
                        CornerRadius = new CornerRadius(6),
                        Background = p.HoverSurfaceBrush,
                        Margin = new Thickness(0, 0, 6, 0),
                        Child = new TextBlock
                        {
                            Text = (i + 1).ToString(CultureInfo.InvariantCulture),
                            FontFamily = UiHelper.MonoFont,
                            FontSize = 10.5,
                            Foreground = p.SecondaryTextBrush,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                }
                right.Children.Add(CreateSmallIconBtn("trash", p.TertiaryTextBrush, p, "移除釘選", () => _vm.RemovePinnedWork(pin.Id)));
                row.Children.Add(right);

                var folderIcon = new Border { Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, Child = UiHelper.CreateVectorIcon("folder", 15, p.FocusBrush) };
                DockPanel.SetDock(folderIcon, Dock.Left);
                row.Children.Add(folderIcon);

                var txt = new StackPanel();
                txt.Children.Add(new TextBlock { Text = pin.Title, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = p.PrimaryTextBrush });
                txt.Children.Add(new TextBlock { Text = $"{pin.EnvironmentName} · {pin.Subtitle}", FontSize = 11, Foreground = p.SecondaryTextBrush });
                row.Children.Add(txt);

                card.Child = row;
                body.Children.Add(card);
            }
        }

        // Live work items for this slot
        if (liveWork.Count > 0)
        {
            body.Children.Add(BuildSectionHeader("進行中 / 最近工作", "數字鍵直達", p, topMargin: 8));
            for (int i = 0; i < liveWork.Count; i++)
            {
                WorkItem item = liveWork[i];
                Brush accent = item.State == WorkStateKind.WaitingForHuman ? p.AttentionBrush
                    : (item.State == WorkStateKind.Completed ? p.SuccessBrush : p.SecondaryTextBrush);
                body.Children.Add(BuildWorkItemCard(item, pins.Count + i + 1, accent, p));
            }
        }

        // Custom Alias editor
        var aliasHeader = new DockPanel { Margin = new Thickness(0, 10, 0, 6) };
        if (!_editingAlias)
        {
            var editBtn = CreateTextButton("修改別名", p.FocusBrush, 11, FontWeights.SemiBold, () =>
            {
                _editingAlias = true;
                _vm.OpenResumeDrawer(slot, _vm.DrawerAnchorNormalizedY);
                _vm.OpenResumeDrawer(slot, _vm.DrawerAnchorNormalizedY);
            });
            DockPanel.SetDock(editBtn, Dock.Right);
            aliasHeader.Children.Add(editBtn);
        }
        aliasHeader.Children.Add(new TextBlock { Text = "側欄顯示別名", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = p.TertiaryTextBrush });
        body.Children.Add(aliasHeader);

        if (_editingAlias)
        {
            var aliasRow = new DockPanel();
            var aliasBox = CreateThemedTextBox(p, slot.CustomAlias ?? slot.CanonicalName, "輸入短名（留空回復原名）");
            var saveBtn = CreatePillActionButton("儲存", p.FocusInkBrush, p.FocusBrush, () =>
            {
                _vm.UpdateAlias(slot.Id, aliasBox.Text);
                _editingAlias = false;
            });
            saveBtn.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(saveBtn, Dock.Right);
            aliasRow.Children.Add(saveBtn);
            aliasRow.Children.Add(aliasBox);
            body.Children.Add(aliasRow);
        }

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = body
        };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);

        AddDivider(root, 3, p);

        // Footer
        var footer = new DockPanel { Margin = new Thickness(18, 11, 18, 12) };
        var revealBtn = CreateTextButton("檔案總管顯示", p.SecondaryTextBrush, 11.5, FontWeights.Normal, () => Services.RoutingService.RevealInExplorer(slot));
        DockPanel.SetDock(revealBtn, Dock.Right);
        footer.Children.Add(revealBtn);

        var openBtn = CreateTextButton($"開啟 {slot.DisplayLabel}", p.FocusBrush, 12, FontWeights.SemiBold, () =>
        {
            _vm.CloseDrawer();
            _ = Services.RoutingService.OpenSlot(slot, _vm.Config.PreferredTerminal);
        });
        footer.Children.Add(openBtn);
        Grid.SetRow(footer, 4);
        root.Children.Add(footer);

        return root;
    }

    // =========================================================================
    // 4. Safe 3-Tier Drag-and-Drop Staging Drawer
    // =========================================================================
    private Grid BuildDropStagingView()
    {
        DockThemePalette p = _vm.Palette;
        StagedDropItem? drop = _vm.StagedDrop;
        if (drop is null) return new Grid();

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new DockPanel { Margin = new Thickness(18, 16, 18, 12) };
        var closeBtn = UiHelper.CreateIconCircleButton("close", p, "取消", () =>
        {
            _vm.StagedDrop = null;
            _vm.CloseDrawer();
        });
        DockPanel.SetDock(closeBtn, Dock.Right);
        header.Children.Add(closeBtn);

        var art = new Border { Margin = new Thickness(0, 0, 10, 0), Child = UiHelper.CreateSlotArtwork(drop.TargetSlot, 30, p, _vm.IconService) };
        DockPanel.SetDock(art, Dock.Left);
        header.Children.Add(art);

        header.Children.Add(new TextBlock
        {
            Text = $"交給 {drop.TargetSlot.DisplayLabel}",
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        AddDivider(root, 1, p);

        var content = new StackPanel { Margin = new Thickness(16) };

        // File / text summary chip
        var chip = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = p.SubSurfaceBrush,
            BorderBrush = p.CardBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var chipRow = new DockPanel();
        var iconBox = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Background = p.FocusTintBrush,
            Margin = new Thickness(0, 0, 10, 0),
            Child = UiHelper.CreateVectorIcon("file", 16, p.FocusBrush)
        };
        DockPanel.SetDock(iconBox, Dock.Left);
        chipRow.Children.Add(iconBox);

        var chipText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        chipText.Children.Add(new TextBlock
        {
            Text = drop.FilePaths.Count > 1 ? $"{drop.PrimaryFilename} 等 {drop.FilePaths.Count} 個項目" : drop.PrimaryFilename,
            FontFamily = UiHelper.MonoFont,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (drop.FilePaths.Count > 0)
        {
            chipText.Children.Add(new TextBlock
            {
                Text = System.IO.Path.GetDirectoryName(drop.FilePaths[0]) ?? string.Empty,
                FontSize = 10.5,
                Foreground = p.SecondaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        chipRow.Children.Add(chipText);
        chip.Child = chipRow;
        content.Children.Add(chip);

        content.Children.Add(new TextBlock
        {
            Text = "附加指示（可選，會連同路徑複製至剪貼簿）",
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = p.SecondaryTextBrush,
            Margin = new Thickness(0, 0, 0, 5)
        });

        var noteBox = CreateThemedTextBox(p, drop.PromptNote, "輸入給 AI Agent 的備註或問題…");
        noteBox.AcceptsReturn = true;
        noteBox.TextWrapping = TextWrapping.Wrap;
        noteBox.Height = 76;
        noteBox.VerticalContentAlignment = VerticalAlignment.Top;
        noteBox.TextChanged += (_, _) =>
        {
            if (_vm.StagedDrop is not null) _vm.StagedDrop.PromptNote = noteBox.Text;
        };
        content.Children.Add(noteBox);

        if (!string.IsNullOrWhiteSpace(drop.WarningMessage))
        {
            var warnRow = new DockPanel();
            var shield = new Border { Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Top, Child = UiHelper.CreateVectorIcon("shield", 14, p.AttentionBrush) };
            DockPanel.SetDock(shield, Dock.Left);
            warnRow.Children.Add(shield);
            warnRow.Children.Add(new TextBlock
            {
                Text = drop.WarningMessage,
                FontSize = 11,
                Foreground = p.SecondaryTextBrush,
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = DockThemePalette.CreateBrush(p.AttentionHex, 0.12),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 10, 0, 12),
                Child = warnRow
            });
        }

        // Action buttons
        var btnBar = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(rightBtns, Dock.Right);

        if (drop.CanOpenDirectly)
        {
            var openDirectBtn = CreatePillActionButton("直接開啟檔案", p.PrimaryTextBrush, p.HoverSurfaceBrush, () => _vm.ConfirmDropOpenDirectly());
            openDirectBtn.Margin = new Thickness(0, 0, 8, 0);
            rightBtns.Children.Add(openDirectBtn);
        }

        rightBtns.Children.Add(CreatePillActionButton("複製草稿與路徑並切換", p.FocusInkBrush, p.FocusBrush, () => _vm.ConfirmDropCopyDraftAndSwitch()));
        btnBar.Children.Add(rightBtns);

        btnBar.Children.Add(CreateTextButton("取消", p.SecondaryTextBrush, 12, FontWeights.Medium, () =>
        {
            _vm.StagedDrop = null;
            _vm.CloseDrawer();
        }));
        content.Children.Add(btnBar);

        Grid.SetRow(content, 2);
        root.Children.Add(content);
        return root;
    }

    // =========================================================================
    // 5. Quick Search Palette (Ctrl+Shift+Alt+K)
    // =========================================================================
    private Grid BuildQuickPaletteView()
    {
        DockThemePalette p = _vm.Palette;
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var searchRow = new DockPanel { Margin = new Thickness(16, 13, 16, 13) };
        var escTag = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = p.SubSurfaceBrush,
            Padding = new Thickness(6, 3, 6, 3),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "ESC", FontFamily = UiHelper.MonoFont, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = p.TertiaryTextBrush }
        };
        escTag.MouseLeftButtonUp += (_, _) => _vm.CloseDrawer();
        DockPanel.SetDock(escTag, Dock.Right);
        searchRow.Children.Add(escTag);

        var icon = new Border { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Child = UiHelper.CreateVectorIcon("search", 15, p.FocusBrush) };
        DockPanel.SetDock(icon, Dock.Left);
        searchRow.Children.Add(icon);

        var searchBox = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = p.PrimaryTextBrush,
            CaretBrush = p.FocusBrush,
            FontFamily = UiHelper.UiFont,
            FontSize = 14,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        searchRow.Children.Add(searchBox);
        Grid.SetRow(searchRow, 0);
        root.Children.Add(searchRow);

        AddDivider(root, 1, p);

        var resultsStack = new StackPanel { Margin = new Thickness(14) };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = resultsStack
        };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);

        Action? firstAction = null;

        void RebuildResults(string q)
        {
            resultsStack.Children.Clear();
            firstAction = null;
            var entries = new List<(string Title, string Subtitle, string Badge, DockSlot? Slot, Action Run)>();

            foreach (WorkItem item in _vm.HumanAttentionItems)
            {
                WorkItem captured = item;
                entries.Add((captured.Title, $"{captured.AppDisplayName} · 等你回覆", "待處理", null, () =>
                {
                    _vm.CloseDrawer();
                    Services.RoutingService.OpenWorkItem(captured, _vm.Config.Slots);
                }));
            }

            foreach (DockSlot slot in _vm.Config.Slots)
            {
                DockSlot captured = slot;
                string sub = captured.CanonicalName != captured.DisplayLabel
                    ? $"{captured.CanonicalName} · {captured.Group.DisplayName()}"
                    : captured.Group.DisplayName();
                entries.Add((captured.DisplayLabel, sub, captured.IsPinnedToRail ? "主欄" : "工具庫", captured, () =>
                {
                    _vm.CloseDrawer();
                    _ = Services.RoutingService.OpenSlot(captured, _vm.Config.PreferredTerminal);
                }));
            }

            entries.Add(("暫時讓位 5 秒", "側欄半透明穿透點擊 (Ctrl+Shift+Alt+L)", "動作", null, () => _vm.TriggerGiveWay(5)));
            entries.Add(("目前視窗貼齊側欄", "自動避開側欄寬度並保留還原 (Ctrl+Shift+Alt+F)", "動作", null, () =>
            {
                _vm.CloseDrawer();
                _vm.FitFrontWindowBesideRail();
            }));
            entries.Add(("開啟 AgentDock 偏好設定", "主題、圓角、工具清單與 Named Pipe 整合", "設定", null, () =>
            {
                _vm.CloseDrawer();
                _vm.RequestOpenSettings(0);
            }));

            string trimmed = q.Trim();
            IEnumerable<(string Title, string Subtitle, string Badge, DockSlot? Slot, Action Run)> filtered = string.IsNullOrEmpty(trimmed)
                ? entries.Take(12)
                : entries.Where(e => e.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || e.Subtitle.Contains(trimmed, StringComparison.OrdinalIgnoreCase));

            foreach (var entry in filtered)
            {
                firstAction ??= entry.Run;
                var card = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Background = p.SubSurfaceBrush,
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand
                };
                card.MouseEnter += (_, _) => card.Background = p.HoverSurfaceBrush;
                card.MouseLeave += (_, _) => card.Background = p.SubSurfaceBrush;
                Action run = entry.Run;
                card.MouseLeftButtonUp += (_, _) => run();

                var row = new DockPanel();
                var badge = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = p.HoverSurfaceBrush,
                    Padding = new Thickness(7, 2, 7, 3),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = entry.Badge,
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = entry.Badge == "待處理" ? p.AttentionBrush : p.SecondaryTextBrush
                    }
                };
                DockPanel.SetDock(badge, Dock.Right);
                row.Children.Add(badge);

                UIElement artEl = entry.Slot is not null
                    ? UiHelper.CreateSlotArtwork(entry.Slot, 28, p, _vm.IconService)
                    : new Border
                    {
                        Width = 28,
                        Height = 28,
                        CornerRadius = new CornerRadius(8),
                        Background = p.FocusTintBrush,
                        Child = UiHelper.CreateVectorIcon("spark", 13, p.FocusBrush)
                    };
                var artHost = new Border { Margin = new Thickness(0, 0, 10, 0), Child = artEl };
                DockPanel.SetDock(artHost, Dock.Left);
                row.Children.Add(artHost);

                var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                txt.Children.Add(new TextBlock { Text = entry.Title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = p.PrimaryTextBrush });
                txt.Children.Add(new TextBlock { Text = entry.Subtitle, FontSize = 11, Foreground = p.SecondaryTextBrush, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(txt);

                card.Child = row;
                resultsStack.Children.Add(card);
            }
        }

        searchBox.TextChanged += (_, _) => RebuildResults(searchBox.Text);
        searchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && firstAction is not null)
            {
                e.Handled = true;
                firstAction();
            }
        };
        searchBox.Loaded += (_, _) => searchBox.Focus();

        RebuildResults(string.Empty);
        return root;
    }

    // =========================================================================
    // Shared UI Builders
    // =========================================================================
    private static void AddDivider(Grid parent, int row, DockThemePalette p)
    {
        var rect = new Rectangle { Fill = p.HairlineBrush, Height = 1 };
        Grid.SetRow(rect, row);
        parent.Children.Add(rect);
    }

    private static DockPanel BuildSectionHeader(string title, string trailing, DockThemePalette p, double topMargin = 0)
    {
        var dp = new DockPanel { Margin = new Thickness(0, topMargin, 0, 7) };
        var right = new TextBlock { Text = trailing, FontSize = 10.5, Foreground = p.TertiaryTextBrush };
        DockPanel.SetDock(right, Dock.Right);
        dp.Children.Add(right);
        dp.Children.Add(new TextBlock { Text = title, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = p.TertiaryTextBrush });
        return dp;
    }

    private static Button CreateTextButton(string text, Brush fg, double fontSize, FontWeight weight, Action onClick)
    {
        var btn = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Padding = new Thickness(2),
            Content = new TextBlock { Text = text, FontFamily = UiHelper.UiFont, FontSize = fontSize, FontWeight = weight, Foreground = fg }
        };
        btn.Template = UiHelper.CreateCleanButtonTemplate();
        btn.Click += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        return btn;
    }

    private static Button CreatePillActionButton(string text, Brush fg, Brush bg, Action onClick)
    {
        var btn = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Content = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = bg,
                Padding = new Thickness(11, 5, 11, 5),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiHelper.UiFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = fg
                }
            }
        };
        btn.Template = UiHelper.CreateCleanButtonTemplate();
        btn.Click += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        return btn;
    }

    private static Button CreateSmallIconBtn(string iconName, Brush fg, DockThemePalette p, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 22,
            Height = 22,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Content = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = p.SubSurfaceBrush,
                Child = UiHelper.CreateVectorIcon(iconName, 10.5, fg)
            }
        };
        btn.Template = UiHelper.CreateCleanButtonTemplate();
        btn.Click += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        return btn;
    }

    private static Border CreateFooterActionChip(string iconName, string label, string keyHint, DockThemePalette p, Action onClick)
    {
        var row = new DockPanel();
        var hint = new TextBlock
        {
            Text = $"⌃⇧⌥{keyHint}",
            FontFamily = UiHelper.MonoFont,
            FontSize = 10,
            Foreground = p.TertiaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(hint, Dock.Right);
        row.Children.Add(hint);

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ic = new Border { Margin = new Thickness(0, 0, 6, 0), Child = UiHelper.CreateVectorIcon(iconName, 13, p.PrimaryTextBrush) };
        left.Children.Add(ic);
        left.Children.Add(new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = p.PrimaryTextBrush });
        row.Children.Add(left);

        var chip = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = p.SubSurfaceBrush,
            Padding = new Thickness(10, 8, 10, 8),
            Cursor = Cursors.Hand,
            Child = row
        };
        chip.MouseEnter += (_, _) => chip.Background = p.HoverSurfaceBrush;
        chip.MouseLeave += (_, _) => chip.Background = p.SubSurfaceBrush;
        chip.MouseLeftButtonUp += (_, _) => onClick();
        return chip;
    }

    private static TextBox CreateThemedTextBox(DockThemePalette p, string initialText, string placeholder)
    {
        return new TextBox
        {
            Text = initialText,
            ToolTip = placeholder,
            Background = p.SubSurfaceBrush,
            Foreground = p.PrimaryTextBrush,
            CaretBrush = p.FocusBrush,
            BorderBrush = p.HairlineBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6, 8, 6),
            FontFamily = UiHelper.UiFont,
            FontSize = 12
        };
    }
}
