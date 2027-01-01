import AppKit
import SwiftUI

public struct MoreDrawerView: View {
    @Bindable var viewModel: DockViewModel

    @State private var selectedTab: MoreTab = .tools
    @State private var appSearchText: String = ""
    @State private var webTitle: String = ""
    @State private var webURL: String = ""

    enum MoreTab: String, CaseIterable, Identifiable {
        case tools = "工具庫"
        case engines = "引擎室"
        case addApp = "加 App / 網頁"
        var id: String { rawValue }
    }

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            // Header
            HStack(spacing: 8) {
                Text("更多工具與引擎室")
                    .font(.system(size: 15.5, weight: .semibold))
                    .foregroundStyle(palette.primaryText)
                Spacer()
                Button {
                    viewModel.closeDrawerImmediately()
                    viewModel.onOpenSettings?()
                } label: {
                    Image(systemName: "gearshape")
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(palette.secondaryText)
                        .frame(width: 26, height: 26)
                        .background(Circle().fill(palette.subSurface))
                }
                .buttonStyle(.plain)
                .help("完整偏好設定")

                Button {
                    viewModel.closeDrawer()
                } label: {
                    Image(systemName: "xmark")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(palette.secondaryText)
                        .frame(width: 26, height: 26)
                        .background(Circle().fill(palette.subSurface))
                }
                .buttonStyle(.plain)
            }
            .padding(.horizontal, 18)
            .padding(.top, 16)
            .padding(.bottom, 10)

            // Instant Theme Pills right in the drawer so the user can test all 5 Liquid Glass themes live!
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 6) {
                    ForEach(DockThemeID.allCases) { theme in
                        let selected = viewModel.theme == theme
                        Button {
                            viewModel.setTheme(theme)
                        } label: {
                            HStack(spacing: 5) {
                                Circle()
                                    .fill(theme.palette.focus)
                                    .frame(width: 8, height: 8)
                                Text(theme.shortTag)
                                    .font(.system(size: 11, weight: selected ? .semibold : .medium))
                            }
                            .foregroundStyle(selected ? palette.focusInk : palette.primaryText)
                            .padding(.horizontal, 9)
                            .padding(.vertical, 5)
                            .background(
                                Capsule()
                                    .fill(selected ? palette.focus : palette.subSurface)
                            )
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal, 18)
            }
            .padding(.bottom, 10)

            // Segmented Tabs
            HStack(spacing: 4) {
                ForEach(MoreTab.allCases) { tab in
                    let on = selectedTab == tab
                    Button {
                        withAnimation(.spring(response: 0.22, dampingFraction: 0.85)) {
                            selectedTab = tab
                        }
                    } label: {
                        Text(tab.rawValue)
                            .font(.system(size: 12, weight: on ? .semibold : .medium))
                            .foregroundStyle(on ? palette.primaryText : palette.secondaryText)
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 6)
                            .background(
                                RoundedRectangle(cornerRadius: 9, style: .continuous)
                                    .fill(on ? palette.hoverSurface : Color.clear)
                            )
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(3)
            .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
            .padding(.horizontal, 16)
            .padding(.bottom, 10)

            Divider().overlay(palette.hairline)

            // Tab Content
            ScrollView {
                VStack(alignment: .leading, spacing: 10) {
                    switch selectedTab {
                    case .tools:
                        toolsLibrarySection
                    case .engines:
                        engineRoomSection
                    case .addApp:
                        addAppAndWebSection
                    }
                }
                .padding(16)
            }

            Divider().overlay(palette.hairline)

            // Bottom Quick Actions (Give-Way + Fit Beside Rail)
            HStack(spacing: 8) {
                Button {
                    viewModel.windowController?.triggerGiveWay(seconds: 5)
                } label: {
                    HStack {
                        Image(systemName: "eye.slash")
                        Text("暫時讓位 5s")
                        Spacer()
                        Text("⌃⇧⌘L")
                            .font(.system(size: 10, design: .monospaced))
                            .foregroundStyle(palette.tertiaryText)
                    }
                    .font(.system(size: 11.5, weight: .medium))
                    .foregroundStyle(palette.primaryText)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 8)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(palette.subSurface))
                }
                .buttonStyle(.plain)

                Button {
                    viewModel.closeDrawer()
                    viewModel.fitFrontWindowBesideRail()
                } label: {
                    HStack {
                        Image(systemName: "rectangle.lefthalf.inset.filled")
                        Text("貼齊側欄")
                        Spacer()
                        Text("⌃⇧⌘F")
                            .font(.system(size: 10, design: .monospaced))
                            .foregroundStyle(palette.tertiaryText)
                    }
                    .font(.system(size: 11.5, weight: .medium))
                    .foregroundStyle(palette.primaryText)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 8)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(palette.subSurface))
                }
                .buttonStyle(.plain)
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 11)
        }
    }

    // MARK: - Tab 1: Tools & CLI Specialists

    private var toolsLibrarySection: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("已偵測 AI 工具與 CLI（可一鍵釘上主欄）")
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(palette.tertiaryText)
                Spacer()
                Text("主欄 \(viewModel.railSlots.count)/\(DockViewModel.maxRailSlots)")
                    .font(.system(size: 10.5, weight: .semibold, design: .monospaced))
                    .foregroundStyle(palette.secondaryText)
            }

            if viewModel.librarySlots.isEmpty {
                Text("所有已偵測 AI 工具已經釘晒喺主欄！你可以去「加 App / 網頁」加入更多工具。")
                    .font(.system(size: 12))
                    .foregroundStyle(palette.secondaryText)
                    .padding(12)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
            } else {
                ForEach(viewModel.librarySlots) { slot in
                    HStack(spacing: 10) {
                        if slot.destination.kind == .nativeApp, let img = AppIconCache.shared.icon(for: slot) {
                            Image(nsImage: img)
                                .resizable()
                                .frame(width: 28, height: 28)
                        } else {
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(palette.hoverSurface)
                                .frame(width: 28, height: 28)
                                .overlay(
                                    Text(slot.destination.badgeMonogram ?? ">_")
                                        .font(.system(size: 10, weight: .bold, design: .monospaced))
                                        .foregroundStyle(palette.focus)
                                )
                        }

                        VStack(alignment: .leading, spacing: 1) {
                            Text(slot.displayLabel)
                                .font(.system(size: 12.5, weight: .semibold))
                                .foregroundStyle(palette.primaryText)
                            Text(slot.destination.kind == .cliSession ? (slot.destination.cliCommand ?? "CLI") : (slot.destination.webURL ?? "macOS App"))
                                .font(.system(size: 10.5))
                                .foregroundStyle(palette.secondaryText)
                                .lineLimit(1)
                                .truncationMode(.middle)
                        }

                        Spacer()

                        Button("釘上主欄") {
                            viewModel.togglePinToRail(slot.id)
                        }
                        .buttonStyle(.plain)
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(palette.focus)
                        .padding(.horizontal, 8)
                        .padding(.vertical, 4)
                        .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(palette.focus.opacity(0.14)))
                    }
                    .padding(.horizontal, 10)
                    .padding(.vertical, 8)
                    .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
                    .contentShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                    .onTapGesture {
                        viewModel.closeDrawer()
                        RoutingService.shared.open(slot: slot, terminal: viewModel.config.preferredTerminal)
                    }
                }
            }
        }
    }

    // MARK: - Tab 2: Local AI Engine Room & Remote Nodes

    private var engineRoomSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("本機 AI 推理與背景服務（只讀探測）")
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(palette.tertiaryText)
                Spacer()
                Button("重新檢查") {
                    Task { await viewModel.refreshLiveDiagnostics() }
                }
                .buttonStyle(.plain)
                .font(.system(size: 11, weight: .medium))
                .foregroundStyle(palette.focus)
            }

            ForEach(viewModel.serviceStatuses) { svc in
                HStack(spacing: 8) {
                    Circle()
                        .fill(statusColor(svc.state))
                        .frame(width: 8, height: 8)
                    Text(svc.endpoint.name)
                        .font(.system(size: 12.5, weight: .medium))
                        .foregroundStyle(palette.primaryText)
                    Spacer()
                    Text(svc.detail)
                        .font(.system(size: 11, design: .monospaced))
                        .foregroundStyle(svc.state == .stopped ? palette.tertiaryText : palette.secondaryText)
                }
                .padding(.horizontal, 11)
                .padding(.vertical, 8)
                .background(RoundedRectangle(cornerRadius: 11, style: .continuous).fill(palette.subSurface))
            }

            if !viewModel.remoteEnvironments.isEmpty {
                Text("已連線遠端工作站")
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(palette.tertiaryText)
                    .padding(.top, 6)

                ForEach(viewModel.remoteEnvironments) { env in
                    HStack(spacing: 8) {
                        Circle()
                            .fill(env.isReachable ? palette.success : palette.tertiaryText)
                            .frame(width: 8, height: 8)
                        Text(env.label)
                            .font(.system(size: 12.5, weight: .medium))
                            .foregroundStyle(palette.primaryText)
                        Spacer()
                        Text(env.isReachable ? "在線" : env.status)
                            .font(.system(size: 11, design: .monospaced))
                            .foregroundStyle(env.isReachable ? palette.success : palette.tertiaryText)
                    }
                    .padding(.horizontal, 11)
                    .padding(.vertical, 8)
                    .background(RoundedRectangle(cornerRadius: 11, style: .continuous).fill(palette.subSurface))
                }
            }
        }
    }

    // MARK: - Tab 3: Add Any Installed macOS App or Web AI Workspace

    private var addAppAndWebSection: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("加入本機任何 App 到左側 Dock")
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(palette.tertiaryText)

            TextField("搜尋 /Applications 內嘅 App…", text: $appSearchText)
                .textFieldStyle(.roundedBorder)
                .font(.system(size: 12))

            let filtered = viewModel.installedApps.filter { app in
                appSearchText.isEmpty || app.name.localizedCaseInsensitiveContains(appSearchText)
            }

            ForEach(filtered.prefix(24)) { app in
                let alreadyOnRail = viewModel.railSlots.contains { $0.destination.bundleIdentifier == app.bundleID && !app.bundleID.isEmpty }
                HStack(spacing: 10) {
                    Image(nsImage: AppIconCache.shared.icon(forPath: app.path))
                        .resizable()
                        .frame(width: 26, height: 26)
                    Text(app.name)
                        .font(.system(size: 12.5, weight: .medium))
                        .foregroundStyle(palette.primaryText)
                        .lineLimit(1)
                    Spacer()
                    if alreadyOnRail {
                        Text("已在主欄")
                            .font(.system(size: 10.5))
                            .foregroundStyle(palette.success)
                    } else {
                        Button("加入主欄") {
                            viewModel.addInstalledApp(app, pinToRail: true)
                        }
                        .buttonStyle(.plain)
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(palette.focus)
                        .padding(.horizontal, 8)
                        .padding(.vertical, 4)
                        .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(palette.focus.opacity(0.14)))
                    }
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 6)
                .background(RoundedRectangle(cornerRadius: 11, style: .continuous).fill(palette.subSurface))
            }

            Divider().overlay(palette.hairline).padding(.vertical, 4)

            Text("加入網頁 AI 工作區（如 ChatGPT / Claude / Gemini）")
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(palette.tertiaryText)

            HStack(spacing: 6) {
                TextField("名稱", text: $webTitle)
                    .textFieldStyle(.roundedBorder)
                    .frame(width: 95)
                TextField("https://...", text: $webURL)
                    .textFieldStyle(.roundedBorder)
                Button("加入") {
                    viewModel.addWebWorkspace(title: webTitle, urlString: webURL, monogram: "", pinToRail: true)
                    webTitle = ""
                    webURL = ""
                }
                .buttonStyle(.borderedProminent)
                .tint(palette.focus)
                .controlSize(.small)
                .disabled(webTitle.isEmpty || webURL.isEmpty)
            }
        }
    }

    private func statusColor(_ state: ServiceHealthState) -> Color {
        switch state {
        case .healthy: return palette.success
        case .reachableAuthRequired: return palette.focus
        case .stopped: return palette.tertiaryText
        case .unreachable: return palette.attention
        }
    }
}
