import AppKit
import Observation
import ServiceManagement
import SwiftUI

@Observable
@MainActor
public final class DockViewModel {
    // Persisted configuration
    public var config: AgentDockConfig

    // Live OS state
    public var runningBundleIDs: Set<String> = []
    public var frontmostBundleID: String?
    public var bouncingSlotID: String?

    // UI & Drawer state
    public var activeDrawer: ActiveDrawer = .none
    public var selectedSettingsTab: Int = 0
    public var stagedDrop: StagedDropItem?
    public var isGivingWay: Bool = false
    public var giveWaySecondsRemaining: Int = 0
    public var toastMessage: String?

    // Live Connectors & Diagnostics
    public var workItems: [WorkItem] = []
    public var serviceStatuses: [LocalServiceStatus] = []
    public var remoteEnvironments: [RemoteEnvironmentInfo] = []
    public var installedApps: [InstalledAppInfo] = []
    public var nativeDockEntries: [NativeDockEntry] = []
    public var isT3Available: Bool = false
    public var isSocketListening: Bool = false
    public var launchAtLoginEnabled: Bool = false
    public var hotKeyErrors: [DockHotKeyAction: OSStatus] = [:]
    public var configLoadWarning: String?
    public var lastSyncTime: Date?

    // References to controllers & services
    public weak var windowController: RailWindowController?
    public var onOpenSettings: (() -> Void)?

    private let workspaceMonitor = WorkspaceMonitor()
    private let serviceProbe = LocalServiceProbe()
    private let t3Connector = T3Connector()
    public let eventServer = AgentEventServer()

    private var periodicTimer: Timer?
    private var toastTimer: Timer?

    // Soft ergonomic rail capacity before suggesting "更多"
    public static let maxRailSlots = 11

    public init() {
        switch ConfigStore.shared.loadDetailed() {
        case .loaded(var loaded):
            if !loaded.hasCompletedInitialDiscovery && loaded.slots.isEmpty {
                let discovered = AppDiscoveryService.shared.discoverInitialSlots()
                loaded.slots = discovered.slots
                loaded.capturedNativeDockOrder = discovered.dockSnapshot
                loaded.hasCompletedInitialDiscovery = true
                ConfigStore.shared.save(loaded)
            }
            self.config = loaded
        case .missing:
            var fresh = AgentDockConfig()
            let discovered = AppDiscoveryService.shared.discoverInitialSlots()
            fresh.slots = discovered.slots
            fresh.capturedNativeDockOrder = discovered.dockSnapshot
            fresh.hasCompletedInitialDiscovery = true
            ConfigStore.shared.save(fresh)
            self.config = fresh
        case .corrupt(let reason):
            // Never overwrite a corrupt user config automatically
            var fallback = AgentDockConfig()
            let discovered = AppDiscoveryService.shared.discoverInitialSlots()
            fallback.slots = discovered.slots
            fallback.capturedNativeDockOrder = discovered.dockSnapshot
            self.config = fallback
            self.configLoadWarning = "設定檔讀取失敗（\(reason)），為保護原有設定未有自動覆寫。"
        }
        self.launchAtLoginEnabled = (SMAppService.mainApp.status == .enabled)
        self.installedApps = AppDiscoveryService.shared.scanInstalledApplications()
        self.nativeDockEntries = AppDiscoveryService.shared.readNativeDockEntries()
    }

    // MARK: - Computed Views & Theme

    public var theme: DockThemeID {
        DockThemeID(rawValue: config.themeID) ?? .obsidianGold
    }

    public var palette: DockThemePalette {
        theme.palette
    }

    public var sizePreset: RailSizePreset {
        config.sizePreset
    }

    public var effectiveSeamInset: CGFloat {
        min(max(config.seamInset, 2), 32)
    }

    public var effectiveOuterCornerRadius: CGFloat {
        min(max(sizePreset.outerCornerRadius + config.cornerRadiusDelta, 18), 38)
    }

    public var effectiveInnerCornerRadius: CGFloat {
        max(10, effectiveOuterCornerRadius - 10)
    }

    public var effectiveDrawerCornerRadius: CGFloat {
        min(max(24 + config.cornerRadiusDelta * 0.5, 16), 30)
    }

    public var effectiveFitMargin: CGFloat {
        sizePreset.railWidth + effectiveSeamInset + 8
    }

    public var effectiveScrimColor: Color {
        guard let hex = palette.scrimHex else { return .clear }
        let scaled = min(max(palette.contentScrimOpacity * config.glassScrimScale, 0.0), 0.90)
        return Color(hex: hex).opacity(scaled)
    }

    public var isLaunchAtLoginEnabled: Bool {
        launchAtLoginEnabled
    }

    public var railSlots: [DockSlot] {
        config.slots.filter(\.isPinnedToRail)
    }

    public var railAgentSlots: [DockSlot] {
        railSlots.filter { $0.group == .agents }
    }

    public var railStudioSlots: [DockSlot] {
        railSlots.filter { $0.group == .studio }
    }

    public var railCustomSlots: [DockSlot] {
        railSlots.filter { $0.group == .custom }
    }

    public var librarySlots: [DockSlot] {
        config.slots.filter { !$0.isPinnedToRail }
    }

    /// Distinct conversations currently requiring confirmed human input.
    public var humanAttentionItems: [WorkItem] {
        workItems
            .filter { $0.state == .waitingForHuman }
            .sorted { $0.updatedAt > $1.updatedAt }
    }

    public var actionableErrorItems: [WorkItem] {
        workItems
            .filter { $0.state == .actionableError }
            .sorted { $0.updatedAt > $1.updatedAt }
    }

    public var recentCompletedItems: [WorkItem] {
        workItems
            .filter { $0.state == .completed }
            .sorted {
                if $0.isWatched != $1.isWatched { return $0.isWatched }
                return $0.updatedAt > $1.updatedAt
            }
    }

    public var runningWorkItems: [WorkItem] {
        workItems
            .filter { $0.state == .running }
            .sorted { $0.updatedAt > $1.updatedAt }
    }

    public var attentionCount: Int {
        humanAttentionItems.count
    }

    public func hasAttention(for slot: DockSlot) -> Bool {
        guard let bid = slot.destination.bundleIdentifier else { return false }
        return humanAttentionItems.contains { $0.appBundleID == bid }
    }

    public func hasError(for slot: DockSlot) -> Bool {
        guard let bid = slot.destination.bundleIdentifier else { return false }
        return actionableErrorItems.contains { $0.appBundleID == bid }
    }

    public func isRunning(_ slot: DockSlot) -> Bool {
        guard slot.destination.kind == .nativeApp,
              let bid = slot.destination.bundleIdentifier else { return false }
        return runningBundleIDs.contains(bid)
    }

    public func isForeground(_ slot: DockSlot) -> Bool {
        guard slot.destination.kind == .nativeApp,
              let bid = slot.destination.bundleIdentifier else { return false }
        return frontmostBundleID == bid
    }

    // MARK: - Lifecycle

    public func startServices() {
        workspaceMonitor.onChange = { [weak self] running, front in
            self?.runningBundleIDs = running
            self?.frontmostBundleID = front
        }
        workspaceMonitor.start()

        eventServer.onEvent = { [weak self] incoming in
            Task { @MainActor in
                self?.ingestExternalEvent(incoming)
            }
        }
        eventServer.onListenStateChange = { [weak self] listening in
            Task { @MainActor in
                self?.isSocketListening = listening
            }
        }
        if config.enableLocalSocketServer {
            eventServer.start()
        }

        GlobalHotKeyManager.shared.onAction = { [weak self] action in
            self?.handleHotKey(action)
        }
        reregisterHotKeys()

        // Initial background health & connector sync
        Task {
            await refreshLiveDiagnostics()
        }

        // Low-frequency gentle background refresh (60s) scheduled in .common mode
        periodicTimer?.invalidate()
        let timer = Timer(timeInterval: 60.0, repeats: true) { [weak self] _ in
            Task { @MainActor in
                await self?.refreshLiveDiagnostics()
            }
        }
        RunLoop.main.add(timer, forMode: .common)
        periodicTimer = timer
    }

    public func stopServices() {
        workspaceMonitor.stop()
        eventServer.stop()
        GlobalHotKeyManager.shared.unregisterAll()
        periodicTimer?.invalidate()
        periodicTimer = nil
    }

    public func persist() {
        ConfigStore.shared.save(config)
    }

    // MARK: - Rail Interactions

    public func handleSlotPrimaryClick(_ slot: DockSlot, anchorNormalizedY: CGFloat) {
        // Command-click reveals in Finder
        if NSEvent.modifierFlags.contains(.command) {
            RoutingService.shared.revealInFinder(slot: slot)
            return
        }

        // If already foreground native app, open its Resume Work / Windows drawer!
        if isForeground(slot) {
            toggleDrawer(.resume(slotID: slot.id), anchorNormalizedY: anchorNormalizedY)
            return
        }

        // Classic macOS Dock launch bounce when opening a closed app
        if config.enableLaunchBounce && slot.destination.kind == .nativeApp && !isRunning(slot) && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
            bouncingSlotID = slot.id
            Task { @MainActor in
                try? await Task.sleep(for: .milliseconds(720))
                if self.bouncingSlotID == slot.id {
                    self.bouncingSlotID = nil
                }
            }
        }

        closeDrawer()
        if let err = RoutingService.shared.open(slot: slot, terminal: config.preferredTerminal) {
            showToast(err)
        }
    }

    public func openResumeDrawer(for slot: DockSlot, anchorNormalizedY: CGFloat = 0.5) {
        toggleDrawer(.resume(slotID: slot.id), anchorNormalizedY: anchorNormalizedY)
    }

    public func toggleDrawer(_ drawer: ActiveDrawer, anchorNormalizedY: CGFloat? = nil) {
        if activeDrawer == drawer {
            closeDrawer()
        } else {
            activeDrawer = drawer
            windowController?.syncDrawerPresentation(drawer: drawer, anchorNormalizedY: anchorNormalizedY)
            if drawer == .inbox || drawer == .more {
                Task { await refreshLiveDiagnostics() }
            }
        }
    }

    public func closeDrawer() {
        activeDrawer = .none
        windowController?.syncDrawerPresentation(drawer: .none)
    }

    public func closeDrawerImmediately() {
        activeDrawer = .none
        windowController?.closeDrawerImmediately()
    }

    public func handleHotKey(_ action: DockHotKeyAction) {
        switch action {
        case .jumpInbox:
            // Only auto-jump on hotkey if there's 1 confirmed item AND its routeURL (if any) is strictly HTTPS
            if humanAttentionItems.count == 1, let only = humanAttentionItems.first {
                let routeSafe = only.routeURL.flatMap { URL(string: $0) }.map { RoutingService.shared.isAutoJumpSafeURL($0) } ?? true
                if routeSafe {
                    RoutingService.shared.openWorkItem(only)
                    showToast("已跳轉至：\(only.title)")
                } else {
                    toggleDrawer(.inbox, anchorNormalizedY: 0.08)
                }
            } else {
                toggleDrawer(.inbox, anchorNormalizedY: 0.08)
            }
        case .quickPalette:
            toggleDrawer(.quickPalette, anchorNormalizedY: 0.5)
        case .giveWay:
            windowController?.triggerGiveWay(seconds: 5)
        case .fitWindow:
            fitFrontWindowBesideRail()
        }
    }

    /// 1-9 quick jump inside Inbox or Resume drawer.
    public func handleNumericShortcut(_ digit: Int) -> Bool {
        let index = digit - 1
        switch activeDrawer {
        case .inbox:
            let combined = humanAttentionItems + actionableErrorItems + recentCompletedItems
            guard combined.indices.contains(index) else { return false }
            let target = combined[index]
            closeDrawer()
            RoutingService.shared.openWorkItem(target)
            return true
        case .resume(let slotID):
            let items = resumeDestinations(for: slotID)
            if items.pins.indices.contains(index) {
                let pin = items.pins[index]
                let slot = config.slots.first(where: { $0.id == slotID })
                closeDrawer()
                RoutingService.shared.openPinnedWork(pin, slot: slot)
                return true
            }
            let workIdx = index - items.pins.count
            if items.liveWork.indices.contains(workIdx) {
                let work = items.liveWork[workIdx]
                closeDrawer()
                RoutingService.shared.openWorkItem(work)
                return true
            }
            return false
        default:
            return false
        }
    }

    public func resumeDestinations(for slotID: String) -> (pins: [PinnedWorkDestination], liveWork: [WorkItem]) {
        let slot = config.slots.first(where: { $0.id == slotID })
        let pins = config.pinnedWork.filter { $0.slotID == slotID }
        let live: [WorkItem]
        if let bid = slot?.destination.bundleIdentifier {
            live = workItems.filter { $0.appBundleID == bid }.sorted { $0.updatedAt > $1.updatedAt }
        } else {
            live = []
        }
        return (pins, live)
    }

    // MARK: - Safe Drag-and-Drop Staging

    public func stageDrop(fileURLs: [URL], droppedText: String?, onto slot: DockSlot, anchorNormalizedY: CGFloat) {
        let canOpenDirect = slot.destination.kind == .nativeApp && !fileURLs.isEmpty
        var warning: String?
        if let first = fileURLs.first, first.path.hasPrefix("/") {
            warning = "只會引用本機路徑或由你確認開啟，絕唔會自動上傳去雲端模型；如目標係遠端 Windows/Linux 機器，請先確認對應專案路徑。"
        }
        stagedDrop = StagedDropItem(
            targetSlot: slot,
            fileURLs: fileURLs,
            droppedText: droppedText,
            promptNote: droppedText ?? "",
            canOpenDirectly: canOpenDirect,
            warningMessage: warning
        )
        activeDrawer = .dropStaging
        windowController?.syncDrawerPresentation(drawer: .dropStaging, anchorNormalizedY: anchorNormalizedY)
    }

    public func confirmDropOpenDirectly() {
        guard let drop = stagedDrop else { return }
        _ = RoutingService.shared.openFiles(drop.fileURLs, with: drop.targetSlot)
        stagedDrop = nil
        closeDrawer()
        showToast("已用 \(drop.targetSlot.displayLabel) 開啟 \(drop.primaryFilename)")
    }

    public func confirmDropCopyDraftAndSwitch() {
        guard let drop = stagedDrop else { return }
        var lines: [String] = []
        if !drop.promptNote.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            lines.append(drop.promptNote.trimmingCharacters(in: .whitespacesAndNewlines))
        }
        if !drop.fileURLs.isEmpty {
            lines.append("")
            lines.append("Files:")
            for url in drop.fileURLs {
                lines.append("- \(url.path)")
            }
        }
        RoutingService.shared.copyToPasteboard(lines.joined(separator: "\n"))
        RoutingService.shared.open(slot: drop.targetSlot, terminal: config.preferredTerminal)
        stagedDrop = nil
        closeDrawer()
        showToast("已複製草稿與路徑，並切換至 \(drop.targetSlot.displayLabel)")
    }

    // MARK: - Slot Management (Promote / Demote / Alias / Add / Reorder)

    public func setTheme(_ theme: DockThemeID) {
        config.themeID = theme.rawValue
        persist()
        windowController?.applyAppearanceAndGeometry(animated: true)
    }

    public func setSizePreset(_ preset: RailSizePreset) {
        config.sizePreset = preset
        persist()
        windowController?.applyAppearanceAndGeometry(animated: true)
    }

    public func setShowLabels(_ show: Bool) {
        config.showLabels = show
        persist()
        windowController?.applyAppearanceAndGeometry(animated: true)
    }

    public func setWaveMagnification(_ enabled: Bool) {
        config.enableWaveMagnification = enabled
        persist()
    }

    public func setPreferredDisplay(uuid: String?) {
        config.preferredDisplayUUID = uuid
        persist()
        windowController?.applyAppearanceAndGeometry(animated: true)
    }

    public func setFullScreenOverlay(_ allow: Bool) {
        config.allowFullScreenOverlay = allow
        persist()
        windowController?.applyAppearanceAndGeometry(animated: false)
    }

    public func setSeamInset(_ value: CGFloat) {
        config.seamInset = round(value)
        persist()
        windowController?.updateRailLayout(animated: false)
        windowController?.updateDrawerFrame(animated: false)
    }

    public func setGlassScrimScale(_ value: Double) {
        config.glassScrimScale = value
        persist()
    }

    public func setCornerRadiusDelta(_ value: CGFloat) {
        config.cornerRadiusDelta = round(value)
        persist()
        windowController?.applyAppearanceAndGeometry(animated: false)
    }

    public func setAnimationSpeed(_ speed: AnimationSpeedPreset) {
        config.animationSpeed = speed
        persist()
    }

    public func setLaunchBounce(_ enabled: Bool) {
        config.enableLaunchBounce = enabled
        persist()
    }

    public func isHotKeyEnabled(_ action: DockHotKeyAction) -> Bool {
        !config.disabledHotKeys.contains(action.rawValue)
    }

    public func setHotKeyEnabled(_ action: DockHotKeyAction, enabled: Bool) {
        if enabled {
            config.disabledHotKeys.removeAll { $0 == action.rawValue }
        } else if !config.disabledHotKeys.contains(action.rawValue) {
            config.disabledHotKeys.append(action.rawValue)
        }
        persist()
        reregisterHotKeys()
    }

    public func reregisterHotKeys() {
        let disabled = Set(config.disabledHotKeys.compactMap { DockHotKeyAction(rawValue: $0) })
        GlobalHotKeyManager.shared.registerDefaults(disabledActions: disabled)
        hotKeyErrors = GlobalHotKeyManager.shared.registrationErrors
    }

    public func setLocalSocketServerEnabled(_ enabled: Bool) {
        config.enableLocalSocketServer = enabled
        persist()
        if enabled {
            eventServer.start()
        } else {
            eventServer.stop()
        }
    }

    public func setSlotGroup(slotID: String, group: DockGroup) {
        guard let idx = config.slots.firstIndex(where: { $0.id == slotID }) else { return }
        config.slots[idx].group = group
        persist()
        windowController?.updateRailLayout(animated: true)
    }

    public func addCustomCLISlot(title: String, command: String, workingDirectory: String?, monogram: String, pinToRail: Bool) {
        let cleanTitle = title.trimmingCharacters(in: .whitespacesAndNewlines)
        let cleanCmd = command.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleanTitle.isEmpty, !cleanCmd.isEmpty else { return }
        let canPin = pinToRail && railSlots.count < Self.maxRailSlots
        let cleanDir = workingDirectory?.trimmingCharacters(in: .whitespacesAndNewlines)
        let slot = DockSlot(
            canonicalName: cleanTitle,
            group: .custom,
            destination: DockDestination(
                kind: .cliSession,
                cliCommand: cleanCmd,
                workingDirectory: (cleanDir?.isEmpty == false) ? cleanDir : nil,
                badgeGlyph: "terminal",
                badgeMonogram: monogram.isEmpty ? String(cleanTitle.prefix(2)).uppercased() : String(monogram.prefix(2)).uppercased()
            ),
            isPinnedToRail: canPin
        )
        config.slots.append(slot)
        persist()
        windowController?.updateRailLayout(animated: true)
        showToast(canPin ? "已將 CLI「\(cleanTitle)」釘上主欄" : "已將 CLI「\(cleanTitle)」加入工具庫")
    }

    public func addCustomServiceEndpoint(name: String, host: String, port: Int, healthPath: String) {
        let cleanName = name.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleanName.isEmpty, (1...65535).contains(port) else { return }
        let cleanHost = host.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "127.0.0.1" : host.trimmingCharacters(in: .whitespacesAndNewlines)
        let cleanPath = healthPath.hasPrefix("/") ? healthPath : "/\(healthPath)"
        config.customServiceEndpoints.append(LocalServiceEndpoint(name: cleanName, host: cleanHost, port: port, healthPath: cleanPath))
        persist()
        Task { await refreshLiveDiagnostics() }
    }

    public func removeCustomServiceEndpoint(id: String) {
        config.customServiceEndpoints.removeAll { $0.id == id }
        persist()
        Task { await refreshLiveDiagnostics() }
    }

    public func resetToAutoDiscoveredDefaults() {
        let discovered = AppDiscoveryService.shared.discoverInitialSlots()
        config.slots = discovered.slots
        config.capturedNativeDockOrder = discovered.dockSnapshot
        config.seamInset = 8
        config.glassScrimScale = 1.0
        config.cornerRadiusDelta = 0
        config.animationSpeed = .standard
        persist()
        windowController?.applyAppearanceAndGeometry(animated: true)
        showToast("已重設為自動偵測預設清單")
    }

    public func setLaunchAtLogin(_ enabled: Bool) {
        do {
            if enabled {
                try SMAppService.mainApp.register()
                launchAtLoginEnabled = (SMAppService.mainApp.status == .enabled)
                showToast("已啟用開機自動啟動")
            } else {
                try SMAppService.mainApp.unregister()
                launchAtLoginEnabled = (SMAppService.mainApp.status == .enabled)
                showToast("已關閉開機自動啟動")
            }
        } catch {
            launchAtLoginEnabled = (SMAppService.mainApp.status == .enabled)
            showToast("需要將 AgentDock.app 放入 /Applications 後方可設為開機啟動")
        }
    }

    public func togglePinToRail(_ slotID: String) {
        guard let idx = config.slots.firstIndex(where: { $0.id == slotID }) else { return }
        if !config.slots[idx].isPinnedToRail && railSlots.count >= Self.maxRailSlots {
            showToast("主欄已達建議上限（\(Self.maxRailSlots) 格），可先移走一個再釘上。")
            return
        }
        config.slots[idx].isPinnedToRail.toggle()
        persist()
        windowController?.updateRailLayout(animated: true)
    }

    public func updateAlias(slotID: String, alias: String) {
        guard let idx = config.slots.firstIndex(where: { $0.id == slotID }) else { return }
        let cleaned = alias.trimmingCharacters(in: .whitespacesAndNewlines)
        config.slots[idx].customAlias = cleaned.isEmpty ? nil : cleaned
        persist()
    }

    public func moveSlotUp(_ slotID: String) {
        guard let idx = config.slots.firstIndex(where: { $0.id == slotID }) else { return }
        let target = config.slots[idx]
        // Swap with previous slot in the same group & pin status so visual rail order updates reliably
        if let prevIdx = (0..<idx).reversed().first(where: {
            config.slots[$0].group == target.group && config.slots[$0].isPinnedToRail == target.isPinnedToRail
        }) {
            config.slots.swapAt(idx, prevIdx)
            persist()
            windowController?.updateRailLayout(animated: true)
        }
    }

    public func moveSlotDown(_ slotID: String) {
        guard let idx = config.slots.firstIndex(where: { $0.id == slotID }) else { return }
        let target = config.slots[idx]
        if let nextIdx = ((idx + 1)..<config.slots.count).first(where: {
            config.slots[$0].group == target.group && config.slots[$0].isPinnedToRail == target.isPinnedToRail
        }) {
            config.slots.swapAt(idx, nextIdx)
            persist()
            windowController?.updateRailLayout(animated: true)
        }
    }

    public func removeSlot(_ slotID: String) {
        config.slots.removeAll { $0.id == slotID }
        persist()
        windowController?.updateRailLayout(animated: true)
    }

    public func addInstalledApp(_ app: InstalledAppInfo, pinToRail: Bool = true) {
        if let existing = config.slots.firstIndex(where: { $0.destination.bundleIdentifier == app.bundleID && !app.bundleID.isEmpty }) {
            if pinToRail && !config.slots[existing].isPinnedToRail && railSlots.count < Self.maxRailSlots {
                config.slots[existing].isPinnedToRail = true
                persist()
                windowController?.updateRailLayout(animated: true)
            }
            showToast("\(app.name) 已加入主欄")
            return
        }
        let canPin = pinToRail && railSlots.count < Self.maxRailSlots
        let slot = DockSlot(
            id: "app-\(app.bundleID.isEmpty ? UUID().uuidString : app.bundleID)",
            canonicalName: app.name,
            group: app.suggestedGroup,
            destination: DockDestination(kind: .nativeApp, bundleIdentifier: app.bundleID, appPath: app.path),
            isPinnedToRail: canPin
        )
        config.slots.append(slot)
        persist()
        windowController?.updateRailLayout(animated: true)
        showToast(canPin ? "已將 \(app.name) 釘上主欄" : "已將 \(app.name) 加入「更多」工具庫")
    }

    public func addWebWorkspace(title: String, urlString: String, monogram: String, pinToRail: Bool) {
        let cleanTitle = title.trimmingCharacters(in: .whitespacesAndNewlines)
        let trimmedURL = urlString.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleanTitle.isEmpty, !trimmedURL.isEmpty else { return }
        let normalizedURL = (trimmedURL.hasPrefix("https://") || trimmedURL.hasPrefix("http://")) ? trimmedURL : "https://\(trimmedURL)"
        guard let parsed = URL(string: normalizedURL), RoutingService.shared.isSafeWebOrAppURL(parsed) else {
            showToast("網址無效（請使用有效 https:// 網址）")
            return
        }
        let canPin = pinToRail && railSlots.count < Self.maxRailSlots
        let cleanMono = monogram.trimmingCharacters(in: .whitespacesAndNewlines)
        let slot = DockSlot(
            canonicalName: cleanTitle,
            group: .custom,
            destination: DockDestination(
                kind: .webWorkspace,
                webURL: parsed.absoluteString,
                badgeGlyph: "globe",
                badgeMonogram: cleanMono.isEmpty ? String(cleanTitle.prefix(2)).uppercased() : String(cleanMono.prefix(2)).uppercased()
            ),
            isPinnedToRail: canPin
        )
        config.slots.append(slot)
        persist()
        windowController?.updateRailLayout(animated: true)
        showToast(canPin ? "已將「\(cleanTitle)」釘上主欄" : "主欄已滿，已將「\(cleanTitle)」放入工具庫")
    }

    public func pinFolderDestination(for slotID: String, folderURL: URL) {
        let pin = PinnedWorkDestination(
            slotID: slotID,
            title: folderURL.lastPathComponent,
            subtitle: folderURL.deletingLastPathComponent().lastPathComponent,
            environmentName: "Local",
            folderPath: folderURL.path
        )
        config.pinnedWork.append(pin)
        persist()
        showToast("已釘選工作資料夾：\(folderURL.lastPathComponent)")
    }

    public func removePinnedWork(_ pinID: String) {
        config.pinnedWork.removeAll { $0.id == pinID }
        persist()
    }

    public func rescanInstalledTools() {
        installedApps = AppDiscoveryService.shared.scanInstalledApplications()
        nativeDockEntries = AppDiscoveryService.shared.readNativeDockEntries()
        let discoveredCLI = AppDiscoveryService.shared.discoverCLISlots()
        for cli in discoveredCLI where !config.slots.contains(where: { $0.id == cli.id }) {
            config.slots.append(cli)
        }
        persist()
        showToast("已完成掃描（\(installedApps.count) 個本機 App）")
    }

    // MARK: - Window Fit & Give-Way

    public func fitFrontWindowBesideRail() {
        guard let screen = windowController?.activeTargetScreen() else { return }
        let msg = WindowFitController.shared.fitFrontmostWindow(besideRailOn: screen, fitMargin: effectiveFitMargin)
        showToast(msg)
    }

    public func undoWindowFit() {
        let msg = WindowFitController.shared.undoLastFit()
        showToast(msg)
    }

    // MARK: - Live Telemetry & External Events

    public func refreshLiveDiagnostics() async {
        async let probed = serviceProbe.probeAll(custom: config.customServiceEndpoints)
        async let t3Sync: T3Connector.SyncResult = config.enableT3Connector
            ? t3Connector.syncReadOnly()
            : T3Connector.SyncResult(isAvailable: false, workItems: [], remoteEnvironments: [], lastSyncedAt: Date())

        let (statuses, t3Result) = await (probed, t3Sync)
        self.serviceStatuses = statuses
        self.isT3Available = t3Result.isAvailable
        self.remoteEnvironments = t3Result.remoteEnvironments
        self.lastSyncTime = Date()

        // Replace only T3-sourced work items while keeping Unix-socket hook events intact
        let nonT3 = workItems.filter { $0.source != "t3" }
        var merged = nonT3
        for item in t3Result.workItems {
            var copy = item
            copy.isWatched = config.watchedWorkIDs.contains(item.id)
            merged.append(copy)
        }
        self.workItems = merged
    }

    public func ingestExternalEvent(_ evt: AgentEventServer.IncomingEvent) {
        let eventID = evt.id ?? "evt-\(evt.source ?? "hook")-\(evt.title ?? UUID().uuidString)"
        let kind = evt.event.lowercased()

        if kind == "clear" {
            workItems.removeAll { $0.source != "t3" }
            return
        }

        if kind == "resolved" {
            workItems.removeAll { $0.id == eventID }
            return
        }

        let mappedState: WorkStateKind
        switch kind {
        case "waiting_input", "waiting", "approval":
            mappedState = .waitingForHuman
        case "error", "failed":
            mappedState = .actionableError
        case "completed", "done":
            mappedState = .completed
        case "running", "started":
            mappedState = .running
        default:
            // Ignore unknown event types
            return
        }

        // Validate routeURL at ingest
        let validatedRoute: String?
        if let rawRoute = evt.routeURL, let parsed = URL(string: rawRoute), RoutingService.shared.isSafeWebOrAppURL(parsed) {
            validatedRoute = parsed.absoluteString
        } else {
            validatedRoute = nil
        }

        let item = WorkItem(
            id: String(eventID.prefix(120)),
            source: String((evt.source ?? "hook").prefix(32)),
            appBundleID: evt.appBundleID.map { String($0.prefix(120)) },
            appDisplayName: String((evt.appName ?? "AI Agent").prefix(48)),
            title: String((evt.title ?? "Agent 通知").prefix(140)),
            subtitle: String((evt.subtitle ?? (mappedState == .waitingForHuman ? "等你回覆 / 批准" : "狀態更新")).prefix(180)),
            environmentName: String((evt.environment ?? "Local").prefix(48)),
            state: mappedState,
            routeURL: validatedRoute,
            outputFilePath: evt.outputFilePath.map { String($0.prefix(512)) },
            isWatched: evt.watched ?? false,
            updatedAt: Date()
        )

        if let idx = workItems.firstIndex(where: { $0.id == item.id }) {
            workItems[idx] = item
        } else {
            workItems.insert(item, at: 0)
            // Bound total inbox items to prevent unbounded memory growth
            if workItems.count > 100 {
                workItems.removeLast(workItems.count - 100)
            }
        }
    }

    public func dismissWorkItem(_ id: String) {
        workItems.removeAll { $0.id == id }
    }

    public func toggleWatchWorkItem(_ id: String) {
        if let idx = config.watchedWorkIDs.firstIndex(of: id) {
            config.watchedWorkIDs.remove(at: idx)
        } else {
            config.watchedWorkIDs.append(id)
        }
        if let wIdx = workItems.firstIndex(where: { $0.id == id }) {
            workItems[wIdx].isWatched = config.watchedWorkIDs.contains(id)
        }
        persist()
    }

    /// Sends a local demo event so the user can immediately test the Attention Diamond, Inbox, and Follow-the-Result UX.
    public func injectDemoAttentionEvent() {
        let firstAgent = railAgentSlots.first
        ingestExternalEvent(AgentEventServer.IncomingEvent(
            id: "demo-attention-1",
            source: "demo",
            appBundleID: firstAgent?.destination.bundleIdentifier,
            appName: firstAgent?.displayLabel ?? "AI Agent",
            title: "示範任務 · 等待你的審核確認",
            subtitle: "點擊可即刻跳轉或按 ✕ 清除此測試項目",
            environment: "Local",
            event: "waiting_input",
            routeURL: nil,
            outputFilePath: nil,
            watched: true
        ))
        showToast("已加入測試待處理項目（可隨時清除）")
    }

    public func showToast(_ message: String) {
        toastMessage = message
        toastTimer?.invalidate()
        let t = Timer(timeInterval: 3.2, repeats: false) { [weak self] _ in
            Task { @MainActor in
                self?.toastMessage = nil
            }
        }
        RunLoop.main.add(t, forMode: .common)
        toastTimer = t
    }
}
