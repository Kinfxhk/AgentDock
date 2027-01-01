import AppKit
import SwiftUI

public enum SettingsTab: Int, Hashable {
    case appearance = 0
    case tools = 1
    case integration = 2
    case migration = 3
}

public struct SettingsView: View {
    @Bindable var viewModel: DockViewModel

    // Add Tool Sheet states
    @State private var showAddAppSheet = false
    @State private var showAddCLISheet = false
    @State private var showAddWebSheet = false
    @State private var appSearchQuery = ""

    @State private var cliTitle = ""
    @State private var cliCommand = ""
    @State private var cliWorkDir = ""
    @State private var cliMonogram = ""

    @State private var webTitle = ""
    @State private var webURL = ""
    @State private var webMonogram = ""

    // Custom local service probe form
    @State private var svcName = ""
    @State private var svcPort = ""
    @State private var svcPath = "/health"

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    public var body: some View {
        TabView(selection: Binding(
            get: { SettingsTab(rawValue: viewModel.selectedSettingsTab) ?? .appearance },
            set: { viewModel.selectedSettingsTab = $0.rawValue }
        )) {
            appearanceTab
                .tag(SettingsTab.appearance)
                .tabItem { Label("外觀與細節", systemImage: "paintpalette") }

            toolsManagementTab
                .tag(SettingsTab.tools)
                .tabItem { Label("加減工具顯示", systemImage: "sidebar.left") }

            integrationTab
                .tag(SettingsTab.integration)
                .tabItem { Label("整合與快捷鍵", systemImage: "bolt.horizontal.circle") }

            migrationTab
                .tag(SettingsTab.migration)
                .tabItem { Label("原生 Dock 整理", systemImage: "dock.rectangle") }
        }
        .padding(16)
        .frame(width: 700, height: 570)
        .sheet(isPresented: $showAddAppSheet) { addAppSheet }
        .sheet(isPresented: $showAddCLISheet) { addCLISheet }
        .sheet(isPresented: $showAddWebSheet) { addWebSheet }
    }

    // MARK: - Tab 1: Appearance, Liquid Glass & Fine Detail Tuning

    private var appearanceTab: some View {
        Form {
            Section("液態玻璃主題（Liquid Glass）") {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 5), spacing: 8) {
                    ForEach(DockThemeID.allCases) { theme in
                        let selected = viewModel.theme == theme
                        Button {
                            viewModel.setTheme(theme)
                        } label: {
                            VStack(spacing: 6) {
                                ZStack {
                                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                                        .fill(
                                            theme == .nativeLiquidGlass
                                                ? LinearGradient(colors: [Color.white.opacity(0.26), Color.gray.opacity(0.22)], startPoint: .topLeading, endPoint: .bottomTrailing)
                                                : LinearGradient(colors: [theme.palette.opaqueFallback, theme.palette.opaqueFallback.opacity(0.85)], startPoint: .top, endPoint: .bottom)
                                        )
                                        .frame(height: 44)
                                        .overlay(
                                            RoundedRectangle(cornerRadius: 14, style: .continuous)
                                                .strokeBorder(selected ? theme.palette.focus : Color.primary.opacity(0.18), lineWidth: selected ? 2.5 : 1)
                                        )
                                    HStack(spacing: 6) {
                                        Circle().fill(theme.palette.focus).frame(width: 12, height: 12)
                                        Circle().fill(theme.palette.attention).frame(width: 9, height: 9)
                                        Circle().fill(theme.palette.success).frame(width: 9, height: 9)
                                    }
                                }
                                Text(theme.displayName)
                                    .font(.system(size: 11.5, weight: selected ? .semibold : .regular))
                                    .lineLimit(1)
                            }
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.vertical, 4)
            }

            Section("尺寸、圓角與玻璃細節微調") {
                Picker("側欄尺寸", selection: Binding(
                    get: { viewModel.sizePreset },
                    set: { viewModel.setSizePreset($0) }
                )) {
                    ForEach(RailSizePreset.allCases) { preset in
                        Text(preset.displayName).tag(preset)
                    }
                }
                .pickerStyle(.segmented)

                HStack {
                    Text("左邊接縫留白（防雙芒跨屏誤觸）")
                    Spacer()
                    Slider(
                        value: Binding(
                            get: { Double(viewModel.config.seamInset) },
                            set: { viewModel.setSeamInset(CGFloat($0)) }
                        ),
                        in: 4...24,
                        step: 1
                    )
                    .frame(width: 170)
                    Text("\(Int(viewModel.effectiveSeamInset)) pt")
                        .font(.system(.caption, design: .monospaced))
                        .frame(width: 38, alignment: .trailing)
                }

                HStack {
                    Text("同心圓角曲率微調（外框 \(Int(viewModel.effectiveOuterCornerRadius))pt / 內格 \(Int(viewModel.effectiveInnerCornerRadius))pt）")
                    Spacer()
                    Slider(
                        value: Binding(
                            get: { Double(viewModel.config.cornerRadiusDelta) },
                            set: { viewModel.setCornerRadiusDelta(CGFloat($0)) }
                        ),
                        in: -6...6,
                        step: 1
                    )
                    .frame(width: 150)
                    Text("\(viewModel.config.cornerRadiusDelta >= 0 ? "+" : "")\(Int(viewModel.config.cornerRadiusDelta))")
                        .font(.system(.caption, design: .monospaced))
                        .frame(width: 30, alignment: .trailing)
                }

                if viewModel.theme != .nativeLiquidGlass {
                    HStack {
                        Text("玻璃承托底層濃度（文字對比 vs 透光度）")
                        Spacer()
                        Slider(
                            value: Binding(
                                get: { viewModel.config.glassScrimScale },
                                set: { viewModel.setGlassScrimScale($0) }
                            ),
                            in: 0.0...1.6,
                            step: 0.05
                        )
                        .frame(width: 160)
                        Text("\(Int(viewModel.config.glassScrimScale * 100))%")
                            .font(.system(.caption, design: .monospaced))
                            .frame(width: 38, alignment: .trailing)
                    }
                }

                Picker("展開特效速度", selection: Binding(
                    get: { viewModel.config.animationSpeed },
                    set: { viewModel.setAnimationSpeed($0) }
                )) {
                    ForEach(AnimationSpeedPreset.allCases) { spd in
                        Text(spd.displayName).tag(spd)
                    }
                }
                .pickerStyle(.segmented)
            }

            Section("視覺回饋與手感") {
                Toggle("圖示下方顯示文字名稱（方便分辨相似圖示）", isOn: Binding(
                    get: { viewModel.config.showLabels },
                    set: { viewModel.setShowLabels($0) }
                ))
                Toggle("滑鼠停駐時圖示向右微推 2.5pt", isOn: Binding(
                    get: { viewModel.config.enableHoverNudge },
                    set: {
                        viewModel.config.enableHoverNudge = $0
                        viewModel.persist()
                    }
                ))
                Toggle("啟動未開啟 App 時播放原生彈跳動畫", isOn: Binding(
                    get: { viewModel.config.enableLaunchBounce },
                    set: { viewModel.setLaunchBounce($0) }
                ))
                Toggle("開啟 macOS 風格波浪放大效果（雙芒跨屏建議關閉）", isOn: Binding(
                    get: { viewModel.config.enableWaveMagnification },
                    set: { viewModel.setWaveMagnification($0) }
                ))
            }

            Section("顯示器與系統啟動") {
                let displays = viewModel.windowController?.availableDisplays() ?? []
                Picker("常駐螢幕位置", selection: Binding(
                    get: { viewModel.config.preferredDisplayUUID ?? "__main__" },
                    set: { viewModel.setPreferredDisplay(uuid: $0 == "__main__" ? nil : $0) }
                )) {
                    Text("主顯示器（自動跟隨）").tag("__main__")
                    ForEach(displays, id: \.uuid) { d in
                        Text("\(d.name) (\(Int(d.frame.width))×\(Int(d.frame.height)))\(d.isMain ? " · 主芒" : "")")
                            .tag(d.uuid)
                    }
                }

                Toggle("嘗試喺全螢幕 App 上方保持顯示", isOn: Binding(
                    get: { viewModel.config.allowFullScreenOverlay },
                    set: { viewModel.setFullScreenOverlay($0) }
                ))

                Toggle("登入 macOS 時自動啟動 AgentDock", isOn: Binding(
                    get: { viewModel.isLaunchAtLoginEnabled },
                    set: { viewModel.setLaunchAtLogin($0) }
                ))
            }
        }
        .formStyle(.grouped)
    }

    // MARK: - Tab 2: Tools Management (`加減工具顯示`)

    private var toolsManagementTab: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("主欄與工具庫管理（已顯示 \(viewModel.railSlots.count) / \(DockViewModel.maxRailSlots) 格）")
                        .font(.headline)
                    Text("開關右側掣即可決定邊啲工具常駐左側主欄、邊啲收納喺「更多」，亦可以隨時加減 App / CLI / 網頁同改短名。")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                Spacer()
            }

            HStack(spacing: 8) {
                Button {
                    appSearchQuery = ""
                    showAddAppSheet = true
                } label: {
                    Label("加本機 App", systemImage: "plus.app")
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.small)

                Button {
                    cliTitle = ""; cliCommand = ""; cliWorkDir = ""; cliMonogram = ""
                    showAddCLISheet = true
                } label: {
                    Label("加 CLI 命令", systemImage: "terminal")
                }
                .controlSize(.small)

                Button {
                    webTitle = ""; webURL = ""; webMonogram = ""
                    showAddWebSheet = true
                } label: {
                    Label("加網頁 AI", systemImage: "globe")
                }
                .controlSize(.small)

                Spacer()

                Button("重新掃描") {
                    viewModel.rescanInstalledTools()
                }
                .controlSize(.small)

                Button("重設預設") {
                    viewModel.resetToAutoDiscoveredDefaults()
                }
                .controlSize(.small)
            }

            List {
                ForEach(viewModel.config.slots) { slot in
                    HStack(spacing: 8) {
                        if slot.destination.kind == .nativeApp, let img = AppIconCache.shared.icon(for: slot) {
                            Image(nsImage: img)
                                .resizable()
                                .frame(width: 24, height: 24)
                        } else {
                            RoundedRectangle(cornerRadius: 6, style: .continuous)
                                .fill(Color.secondary.opacity(0.18))
                                .frame(width: 24, height: 24)
                                .overlay(
                                    Text(slot.destination.badgeMonogram ?? ">_")
                                        .font(.system(size: 9, weight: .bold, design: .monospaced))
                                )
                        }

                        VStack(alignment: .leading, spacing: 1) {
                            Text(slot.canonicalName)
                                .font(.system(size: 12.5, weight: .medium))
                                .lineLimit(1)
                            Text(slotKindLabel(slot))
                                .font(.system(size: 10))
                                .foregroundStyle(.secondary)
                        }
                        .frame(minWidth: 115, alignment: .leading)

                        Picker("", selection: Binding(
                            get: { slot.group },
                            set: { viewModel.setSlotGroup(slotID: slot.id, group: $0) }
                        )) {
                            ForEach(DockGroup.allCases) { g in
                                Text(g.shortName).tag(g)
                            }
                        }
                        .labelsHidden()
                        .frame(width: 82)
                        .controlSize(.small)

                        TextField("自訂別名", text: Binding(
                            get: { slot.customAlias ?? "" },
                            set: { viewModel.updateAlias(slotID: slot.id, alias: $0) }
                        ))
                        .textFieldStyle(.roundedBorder)
                        .frame(width: 105)
                        .controlSize(.small)

                        Spacer(minLength: 4)

                        Button {
                            viewModel.moveSlotUp(slot.id)
                        } label: {
                            Image(systemName: "chevron.up")
                        }
                        .buttonStyle(.borderless)
                        .help("上移")

                        Button {
                            viewModel.moveSlotDown(slot.id)
                        } label: {
                            Image(systemName: "chevron.down")
                        }
                        .buttonStyle(.borderless)
                        .help("下移")

                        Toggle("顯示", isOn: Binding(
                            get: { slot.isPinnedToRail },
                            set: { _ in viewModel.togglePinToRail(slot.id) }
                        ))
                        .labelsHidden()
                        .toggleStyle(.switch)
                        .controlSize(.small)
                        .help(slot.isPinnedToRail ? "顯示喺主欄" : "收納喺「更多」")

                        Button(role: .destructive) {
                            viewModel.removeSlot(slot.id)
                        } label: {
                            Image(systemName: "trash")
                                .foregroundStyle(.secondary)
                        }
                        .buttonStyle(.borderless)
                        .help("徹底移除此項目")
                    }
                    .padding(.vertical, 2)
                }
            }
            .listStyle(.inset)
        }
    }

    // MARK: - Tab 3: Integrations, Custom Services & Hotkeys

    private var integrationTab: some View {
        Form {
            Section("全域快捷鍵（可逐個獨立開關 · 避開 Spotlight / Raycast）") {
                ForEach(DockHotKeyAction.allCases, id: \.rawValue) { action in
                    HStack {
                        Toggle(action.title, isOn: Binding(
                            get: { viewModel.isHotKeyEnabled(action) },
                            set: { viewModel.setHotKeyEnabled(action, enabled: $0) }
                        ))
                        Spacer()
                        if viewModel.isHotKeyEnabled(action), viewModel.hotKeyErrors[action] != nil {
                            Text("系統衝突")
                                .font(.caption)
                                .foregroundStyle(.red)
                        }
                        Text(action.shortcutLabel)
                            .font(.system(.caption, design: .monospaced))
                            .padding(.horizontal, 8)
                            .padding(.vertical, 3)
                            .background(RoundedRectangle(cornerRadius: 6).fill(Color.secondary.opacity(0.15)))
                    }
                }
            }

            Section("Agent 連接器與終端機") {
                Toggle("啟用 T3 Code 只讀整合（只計算 waitingForInput）", isOn: Binding(
                    get: { viewModel.config.enableT3Connector },
                    set: {
                        viewModel.config.enableT3Connector = $0
                        viewModel.persist()
                        Task { await viewModel.refreshLiveDiagnostics() }
                    }
                ))

                Picker("啟動 CLI Agent 使用嘅終端機", selection: Binding(
                    get: { viewModel.config.preferredTerminal },
                    set: {
                        viewModel.config.preferredTerminal = $0
                        viewModel.persist()
                    }
                )) {
                    ForEach(TerminalPreference.allCases) { t in
                        Text(t.rawValue).tag(t)
                    }
                }
            }

            Section("自訂本機引擎室健康檢查端點") {
                HStack(spacing: 6) {
                    TextField("名稱（如 vLLM）", text: $svcName)
                        .textFieldStyle(.roundedBorder)
                    TextField("Port", text: $svcPort)
                        .textFieldStyle(.roundedBorder)
                        .frame(width: 72)
                    TextField("路徑", text: $svcPath)
                        .textFieldStyle(.roundedBorder)
                        .frame(width: 90)
                    Button("加入") {
                        if let portNum = Int(svcPort) {
                            viewModel.addCustomServiceEndpoint(name: svcName, host: "127.0.0.1", port: portNum, healthPath: svcPath)
                            svcName = ""; svcPort = ""; svcPath = "/health"
                        }
                    }
                    .disabled(svcName.isEmpty || Int(svcPort) == nil)
                }

                ForEach(viewModel.config.customServiceEndpoints) { ep in
                    HStack {
                        Text(ep.name)
                        Spacer()
                        Text("\(ep.host):\(ep.port)\(ep.healthPath)")
                            .font(.system(.caption, design: .monospaced))
                            .foregroundStyle(.secondary)
                        Button(role: .destructive) {
                            viewModel.removeCustomServiceEndpoint(id: ep.id)
                        } label: {
                            Image(systemName: "trash")
                        }
                        .buttonStyle(.borderless)
                    }
                }
            }

            Section("本機私有 Unix Socket 事件匯流排（0600 · 同 UID 驗證）") {
                Toggle("啟用本機事件 Socket 監聽（\(viewModel.isSocketListening ? "運行中" : "已停用")）", isOn: Binding(
                    get: { viewModel.config.enableLocalSocketServer },
                    set: { viewModel.setLocalSocketServerEnabled($0) }
                ))

                Text(viewModel.eventServer.socketPath)
                    .font(.system(size: 11, design: .monospaced))
                    .textSelection(.enabled)

                HStack {
                    Button("複製 Hook 推送範例") {
                        let cmd = """
                        python3 -c 'import socket,json; s=socket.socket(socket.AF_UNIX); s.connect("\(viewModel.eventServer.socketPath)"); s.sendall((json.dumps({"id":"hook-1","source":"hook","appName":"Hermes","appBundleID":"com.nousresearch.hermes","title":"需要批准執行指令","event":"waiting_input"})+"\\n").encode()); s.close()'
                        """
                        RoutingService.shared.copyToPasteboard(cmd)
                        viewModel.showToast("已複製本機 Hook 測試指令")
                    }
                    Button("發送測試待處理提醒") {
                        viewModel.injectDemoAttentionEvent()
                    }
                }
            }
        }
        .formStyle(.grouped)
    }

    // MARK: - Tab 4: Guided Native Dock Declutter Helper

    private var migrationTab: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                VStack(alignment: .leading, spacing: 3) {
                    Text("引導式原生 macOS Dock 減負精靈")
                        .font(.headline)
                    Text("只讀掃描現有底部 Dock，絕唔亂改系統 plist。以下 AI App 已匯入 AgentDock，你可以放心喺底部 Dock 右鍵 →「選項」→「從 Dock 移除」。")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                Spacer()
                Button("開系統 Dock 設定") {
                    RoutingService.shared.openDesktopAndDockSettings()
                }
            }

            let aiEntries = viewModel.nativeDockEntries.filter(\.isAIAgentApp)
            let totalCount = viewModel.nativeDockEntries.count

            HStack(spacing: 12) {
                statPill(title: "目前原生常駐", value: "\(totalCount) 個")
                statPill(title: "可移走 AI App", value: "\(aiEntries.count) 個")
                statPill(title: "整理後常駐", value: "\(max(0, totalCount - aiEntries.count)) 個")
            }

            List(aiEntries) { entry in
                HStack(spacing: 10) {
                    Text("#\(entry.index)")
                        .font(.system(.caption, design: .monospaced))
                        .foregroundStyle(.secondary)
                        .frame(width: 28, alignment: .leading)
                    if !entry.appPath.isEmpty {
                        Image(nsImage: AppIconCache.shared.icon(forPath: entry.appPath))
                            .resizable()
                            .frame(width: 22, height: 22)
                    }
                    Text(entry.label)
                        .font(.system(size: 12.5, weight: .medium))
                    Spacer()
                    let running = viewModel.runningBundleIDs.contains(entry.bundleID)
                    Text(running ? "運行中（Quit 後離開底部）" : "未開啟（移除即消失）")
                        .font(.caption)
                        .foregroundStyle(running ? .orange : .green)
                }
            }
            .listStyle(.inset)

            Text("小貼士：macOS 標準 App 取消釘選後，運行中仍會暫時留喺底部 Dock。建議同時喺「桌面與 Dock」關閉「顯示建議和最近使用的 App」，或啟用原生底部 Dock 自動隱藏。")
                .font(.caption)
                .foregroundStyle(.secondary)
        }
    }

    // MARK: - Sheets for Adding App / CLI / Web AI

    private var addAppSheet: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("從本機應用程式加入 AgentDock")
                    .font(.headline)
                Spacer()
                Button("完成") { showAddAppSheet = false }
            }
            TextField("搜尋 /Applications 與 ~/Applications…", text: $appSearchQuery)
                .textFieldStyle(.roundedBorder)

            let filtered = viewModel.installedApps.filter {
                appSearchQuery.isEmpty || $0.name.localizedCaseInsensitiveContains(appSearchQuery)
            }
            List(filtered) { app in
                let existsOnRail = viewModel.railSlots.contains { $0.destination.bundleIdentifier == app.bundleID && !app.bundleID.isEmpty }
                HStack(spacing: 10) {
                    Image(nsImage: AppIconCache.shared.icon(forPath: app.path))
                        .resizable()
                        .frame(width: 24, height: 24)
                    Text(app.name)
                    Spacer()
                    if existsOnRail {
                        Text("已在主欄")
                            .font(.caption)
                            .foregroundStyle(.green)
                    } else {
                        Button("釘上主欄") {
                            viewModel.addInstalledApp(app, pinToRail: true)
                        }
                        .controlSize(.small)
                        Button("放「更多」") {
                            viewModel.addInstalledApp(app, pinToRail: false)
                        }
                        .controlSize(.small)
                    }
                }
            }
            .listStyle(.inset)
        }
        .padding(16)
        .frame(width: 480, height: 420)
    }

    private var addCLISheet: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("新增 CLI Agent / 命令捷徑")
                .font(.headline)
            Form {
                TextField("顯示名稱（例如 Codex CLI）", text: $cliTitle)
                TextField("執行指令（例如 codex 或 claude）", text: $cliCommand)
                TextField("預設工作資料夾（可留空）", text: $cliWorkDir)
                TextField("兩字圖示簡稱（例如 CX）", text: $cliMonogram)
            }
            .formStyle(.grouped)
            HStack {
                Spacer()
                Button("取消") { showAddCLISheet = false }
                Button("加入並釘上主欄") {
                    viewModel.addCustomCLISlot(
                        title: cliTitle,
                        command: cliCommand,
                        workingDirectory: cliWorkDir,
                        monogram: cliMonogram,
                        pinToRail: true
                    )
                    showAddCLISheet = false
                }
                .buttonStyle(.borderedProminent)
                .disabled(cliTitle.isEmpty || cliCommand.isEmpty)
            }
        }
        .padding(16)
        .frame(width: 440, height: 290)
    }

    private var addWebSheet: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("新增網頁 AI 工作區")
                .font(.headline)
            Form {
                TextField("名稱（例如 Claude Web）", text: $webTitle)
                TextField("網址（例如 https://claude.ai）", text: $webURL)
                TextField("兩字簡稱（例如 CL）", text: $webMonogram)
            }
            .formStyle(.grouped)
            HStack {
                Spacer()
                Button("取消") { showAddWebSheet = false }
                Button("加入並釘上主欄") {
                    viewModel.addWebWorkspace(title: webTitle, urlString: webURL, monogram: webMonogram, pinToRail: true)
                    showAddWebSheet = false
                }
                .buttonStyle(.borderedProminent)
                .disabled(webTitle.isEmpty || webURL.isEmpty)
            }
        }
        .padding(16)
        .frame(width: 420, height: 260)
    }

    private func slotKindLabel(_ slot: DockSlot) -> String {
        switch slot.destination.kind {
        case .nativeApp: return "macOS App"
        case .cliSession: return "CLI · \(slot.destination.cliCommand ?? "")"
        case .webWorkspace: return "Web · \(slot.destination.webURL ?? "")"
        case .pinnedWork: return "工作捷徑"
        }
    }

    private func statPill(title: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(title).font(.caption).foregroundStyle(.secondary)
            Text(value).font(.system(size: 15, weight: .bold, design: .monospaced))
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Color.secondary.opacity(0.12)))
    }
}
