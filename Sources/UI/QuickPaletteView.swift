import AppKit
import SwiftUI

/// `⌃⇧⌘K` Keyboard-first fuzzy command palette across all AI apps, CLI agents, pinned work, themes, and actions.
public struct QuickPaletteView: View {
    @Bindable var viewModel: DockViewModel
    @State private var query: String = ""
    @FocusState private var isSearchFocused: Bool

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }

    private struct PaletteRow: Identifiable {
        let id: String
        let title: String
        let subtitle: String
        let badge: String
        let appPath: String?
        let action: () -> Void
    }

    private var rows: [PaletteRow] {
        var all: [PaletteRow] = []

        // 1. Attention items first
        for item in viewModel.humanAttentionItems {
            all.append(PaletteRow(
                id: "att-\(item.id)",
                title: item.title,
                subtitle: "\(item.appDisplayName) · 等你回覆",
                badge: "待處理",
                appPath: item.appBundleID.flatMap { NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0)?.path },
                action: {
                    viewModel.closeDrawer()
                    RoutingService.shared.openWorkItem(item)
                }
            ))
        }

        // 2. All configured slots (Rail + Library)
        for slot in viewModel.config.slots {
            all.append(PaletteRow(
                id: "slot-\(slot.id)",
                title: slot.displayLabel,
                subtitle: slot.canonicalName != slot.displayLabel ? "\(slot.canonicalName) · \(slot.group.displayName)" : slot.group.displayName,
                badge: slot.isPinnedToRail ? "主欄" : "工具庫",
                appPath: slot.destination.appPath,
                action: {
                    viewModel.closeDrawer()
                    RoutingService.shared.open(slot: slot, terminal: viewModel.config.preferredTerminal)
                }
            ))
        }

        // 3. Built-in quick commands
        all.append(PaletteRow(
            id: "cmd-giveway",
            title: "暫時讓位 5 秒",
            subtitle: "側欄變半透明點穿模式（⌃⇧⌘L）",
            badge: "動作",
            appPath: nil,
            action: { viewModel.windowController?.triggerGiveWay(seconds: 5) }
        ))
        all.append(PaletteRow(
            id: "cmd-fit",
            title: "將目前視窗貼齊側欄",
            subtitle: "避開左側欄寬度並保留還原（⌃⇧⌘F）",
            badge: "動作",
            appPath: nil,
            action: {
                viewModel.closeDrawer()
                viewModel.fitFrontWindowBesideRail()
            }
        ))
        all.append(PaletteRow(
            id: "cmd-settings",
            title: "打開 AgentDock 外觀與設定",
            subtitle: "切換 5 套液態玻璃主題、螢幕、尺寸與原生 Dock 整理",
            badge: "設定",
            appPath: nil,
            action: {
                viewModel.closeDrawerImmediately()
                viewModel.onOpenSettings?()
            }
        ))

        let q = query.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !q.isEmpty else { return Array(all.prefix(12)) }
        return all.filter {
            $0.title.localizedCaseInsensitiveContains(q) || $0.subtitle.localizedCaseInsensitiveContains(q)
        }
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 10) {
                Image(systemName: "magnifyingglass")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundStyle(palette.focus)
                TextField("搜尋 AI App、CLI、Hermes 專家、待處理任務或動作…", text: $query)
                    .textFieldStyle(.plain)
                    .font(.system(size: 14))
                    .foregroundStyle(palette.primaryText)
                    .focused($isSearchFocused)
                    .onSubmit {
                        rows.first?.action()
                    }
                Button {
                    viewModel.closeDrawer()
                } label: {
                    Text("ESC")
                        .font(.system(size: 10, weight: .semibold, design: .monospaced))
                        .foregroundStyle(palette.tertiaryText)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 3)
                        .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(palette.subSurface))
                }
                .buttonStyle(.plain)
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 14)

            Divider().overlay(palette.hairline)

            ScrollView {
                LazyVStack(spacing: 6) {
                    ForEach(rows) { row in
                        HStack(spacing: 10) {
                            if let path = row.appPath {
                                Image(nsImage: AppIconCache.shared.icon(forPath: path))
                                    .resizable()
                                    .frame(width: 26, height: 26)
                            } else {
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .fill(palette.focus.opacity(0.16))
                                    .frame(width: 26, height: 26)
                                    .overlay(
                                        Image(systemName: "command")
                                            .font(.system(size: 12, weight: .semibold))
                                            .foregroundStyle(palette.focus)
                                    )
                            }

                            VStack(alignment: .leading, spacing: 1) {
                                Text(row.title)
                                    .font(.system(size: 13, weight: .semibold))
                                    .foregroundStyle(palette.primaryText)
                                Text(row.subtitle)
                                    .font(.system(size: 11))
                                    .foregroundStyle(palette.secondaryText)
                                    .lineLimit(1)
                            }

                            Spacer()

                            Text(row.badge)
                                .font(.system(size: 10, weight: .semibold))
                                .foregroundStyle(row.badge == "待處理" ? palette.attention : palette.secondaryText)
                                .padding(.horizontal, 7)
                                .padding(.vertical, 3)
                                .background(Capsule().fill(palette.subSurface))
                        }
                        .padding(.horizontal, 10)
                        .padding(.vertical, 8)
                        .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
                        .contentShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                        .onTapGesture {
                            row.action()
                        }
                    }
                }
                .padding(14)
            }
        }
        .onAppear {
            isSearchFocused = true
        }
    }
}
