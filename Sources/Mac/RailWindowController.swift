import AppKit
import SwiftUI

/// Orchestrates the permanent Left Rail `RailGlassPanel` and the spring-animated `DrawerGlassPanel`.
/// Respects dual-monitor seams (configurable clearance), display UUID memory, Give-Way 5s click-through fade,
/// and generation-safe anchor-aligned drawer expansion.
@MainActor
public final class RailWindowController {
    private let viewModel: DockViewModel
    private var railPanel: RailGlassPanel?
    private var railHost: GlassHostContainerView<RailView>?

    private var drawerPanel: DrawerGlassPanel?
    private var drawerHost: GlassHostContainerView<DrawerHostView>?

    private var screenObserver: NSObjectProtocol?
    private var accessibilityObserver: NSObjectProtocol?
    private var clickOutsideGlobalMonitor: Any?
    private var clickOutsideLocalMonitor: Any?
    private var localKeyMonitor: Any?
    private var giveWayTimer: Timer?
    private var giveWayTickTimer: Timer?

    private var lastDrawerAnchorY: CGFloat?
    private var drawerPresentationToken: UInt64 = 0

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    public func start() {
        createRailIfNeeded()
        createDrawerIfNeeded()
        installObservers()
        updateRailLayout(animated: false)
        railPanel?.orderFrontRegardless()
    }

    public func stop() {
        if let screenObserver {
            NotificationCenter.default.removeObserver(screenObserver)
        }
        if let accessibilityObserver {
            NSWorkspace.shared.notificationCenter.removeObserver(accessibilityObserver)
        }
        removeDrawerEventMonitors()
        giveWayTimer?.invalidate()
        giveWayTickTimer?.invalidate()
        drawerPanel?.orderOut(nil)
        railPanel?.orderOut(nil)
    }

    // MARK: - Display Resolution & Identity

    public func availableDisplays() -> [(uuid: String, name: String, frame: CGRect, isMain: Bool)] {
        let primary = NSScreen.screens.first(where: { $0.frame.origin == .zero }) ?? NSScreen.screens.first
        let mainID = primary.map { displayUUID(for: $0) }
        return NSScreen.screens.map { screen in
            let uuid = displayUUID(for: screen)
            let name = screen.localizedName
            return (uuid: uuid, name: name, frame: screen.frame, isMain: uuid == mainID)
        }
    }

    public func activeTargetScreen() -> NSScreen? {
        if let preferred = viewModel.config.preferredDisplayUUID,
           let matched = NSScreen.screens.first(where: { displayUUID(for: $0) == preferred }) {
            return matched
        }
        // Default to primary main display (origin 0,0)
        return NSScreen.screens.first(where: { $0.frame.origin == .zero }) ?? NSScreen.screens.first ?? NSScreen.main
    }

    public func displayUUID(for screen: NSScreen) -> String {
        guard let num = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber else {
            return screen.localizedName
        }
        let cgID = CGDirectDisplayID(num.uint32Value)
        if let cfUUID = CGDisplayCreateUUIDFromDisplayID(cgID)?.takeRetainedValue() {
            return CFUUIDCreateString(nil, cfUUID) as String
        }
        return "\(cgID)"
    }

    // MARK: - Rail Creation & Geometry

    private func createRailIfNeeded() {
        guard railPanel == nil else { return }
        let panel = RailGlassPanel(contentRect: NSRect(x: 8, y: 200, width: 94, height: 760))
        let root = RailView(viewModel: viewModel)
        let host = GlassHostContainerView(
            rootView: root,
            cornerRadius: viewModel.effectiveOuterCornerRadius,
            palette: viewModel.theme.palette,
            interactive: true
        )
        panel.contentView = host
        self.railPanel = panel
        self.railHost = host
    }

    private func createDrawerIfNeeded() {
        guard drawerPanel == nil else { return }
        let panel = DrawerGlassPanel(contentRect: NSRect(x: 114, y: 200, width: 380, height: 420))
        panel.onEscape = { [weak self] in
            self?.viewModel.closeDrawer()
        }
        let root = DrawerHostView(viewModel: viewModel)
        let host = GlassHostContainerView(
            rootView: root,
            cornerRadius: viewModel.effectiveDrawerCornerRadius,
            palette: viewModel.theme.palette,
            interactive: true
        )
        panel.contentView = host
        self.drawerPanel = panel
        self.drawerHost = host
    }

    public func applyAppearanceAndGeometry(animated: Bool = true) {
        let palette = viewModel.theme.palette

        railHost?.apply(palette: palette, cornerRadius: viewModel.effectiveOuterCornerRadius, interactive: true)
        drawerHost?.apply(palette: palette, cornerRadius: viewModel.effectiveDrawerCornerRadius, interactive: true)

        if let railPanel {
            var behavior: NSWindow.CollectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle, .transient]
            if viewModel.config.allowFullScreenOverlay {
                behavior.insert(.fullScreenAuxiliary)
            }
            railPanel.collectionBehavior = behavior
        }

        updateRailLayout(animated: animated)
        if viewModel.activeDrawer != .none {
            updateDrawerFrame(animated: animated)
        }
    }

    /// Computes a rock-steady screen rectangle that ignores dynamic macOS native Dock auto-hide shifts.
    /// Uses physical `screen.frame` minus only the fixed top menu bar height so the left rail NEVER jumps
    /// when macOS's native bottom/side Dock slides in or out.
    private func stableWorkBounds(on screen: NSScreen) -> NSRect {
        let full = screen.frame
        let vis = screen.visibleFrame
        // Menu bar sits at the top edge and does not shift when the bottom Dock auto-hides.
        let topBarHeight = min(max(full.maxY - vis.maxY, 0), 48)
        return NSRect(
            x: full.minX,
            y: full.minY,
            width: full.width,
            height: max(320, full.height - topBarHeight)
        )
    }

    public func computeRailHeight(on screen: NSScreen) -> CGFloat {
        let preset = viewModel.sizePreset
        let agentCount = viewModel.railAgentSlots.count
        let studioCount = viewModel.railStudioSlots.count
        let customCount = viewModel.railCustomSlots.count
        let totalSlots = agentCount + studioCount + customCount

        let topPad: CGFloat = 10
        let bottomPad: CGFloat = 10
        let inboxHeight: CGFloat = 60
        let moreHeight: CGFloat = 58
        var separators = 2
        if agentCount > 0 && studioCount > 0 { separators += 1 }
        if (agentCount > 0 || studioCount > 0) && customCount > 0 { separators += 1 }

        let sepHeight: CGFloat = 12
        let rawHeight = topPad + bottomPad + inboxHeight + moreHeight
            + CGFloat(separators) * sepHeight
            + CGFloat(totalSlots) * preset.rowHeight

        // Leave generous static vertical clearance (~96pt total) so a popped-up bottom Dock doesn't collide
        // while keeping the rail height completely invariant to Dock auto-hide transitions.
        let stable = stableWorkBounds(on: screen)
        let maxAllowed = max(260, stable.height - 96)
        return min(max(rawHeight, 260), maxAllowed)
    }

    public func updateRailLayout(animated: Bool) {
        guard let railPanel, let screen = activeTargetScreen() else { return }
        let stable = stableWorkBounds(on: screen)
        let preset = viewModel.sizePreset

        let width = preset.railWidth
        let height = computeRailHeight(on: screen)
        let x = stable.minX + viewModel.effectiveSeamInset
        let y = round(stable.minY + (stable.height - height) / 2.0)

        let targetFrame = NSRect(x: x, y: y, width: width, height: height)

        // Ignore sub-pixel no-op updates (such as macOS firing didChangeScreenParameters when native Dock auto-hides)
        let cur = railPanel.frame
        if abs(cur.origin.x - targetFrame.origin.x) < 0.5 &&
           abs(cur.origin.y - targetFrame.origin.y) < 0.5 &&
           abs(cur.size.width - targetFrame.size.width) < 0.5 &&
           abs(cur.size.height - targetFrame.size.height) < 0.5 {
            return
        }

        if animated && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
            NSAnimationContext.runAnimationGroup { ctx in
                ctx.duration = 0.24 * viewModel.config.animationSpeed.durationMultiplier
                ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.2, 0.8, 0.2, 1.0)
                railPanel.animator().setFrame(targetFrame, display: true)
            }
        } else {
            railPanel.setFrame(targetFrame, display: true)
        }
    }

    // MARK: - Spring Drawer Expansion & Morph Choreography (`展開特效`)

    public func syncDrawerPresentation(drawer: ActiveDrawer, anchorNormalizedY: CGFloat? = nil) {
        guard let drawerPanel else { return }
        drawerPresentationToken &+= 1
        let token = drawerPresentationToken

        if drawer == .none {
            removeDrawerEventMonitors()
            guard drawerPanel.isVisible else { return }
            let reduceMotion = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
            if reduceMotion {
                drawerPanel.orderOut(nil)
            } else {
                let current = drawerPanel.frame
                let retracted = NSRect(x: current.origin.x - 14, y: current.origin.y, width: current.width, height: current.height)
                NSAnimationContext.runAnimationGroup({ ctx in
                    ctx.duration = 0.17 * viewModel.config.animationSpeed.durationMultiplier
                    ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.4, 0.0, 0.8, 1.0)
                    drawerPanel.animator().alphaValue = 0.0
                    drawerPanel.animator().setFrame(retracted, display: true)
                }, completionHandler: { [weak self, weak drawerPanel] in
                    Task { @MainActor in
                        guard let self, self.drawerPresentationToken == token else { return }
                        drawerPanel?.orderOut(nil)
                        drawerPanel?.alphaValue = 1.0
                    }
                })
            }
            return
        }

        if let anchorNormalizedY {
            lastDrawerAnchorY = anchorNormalizedY
        }

        guard let targetFrame = computeDrawerFrame(for: drawer, anchorNormalizedY: lastDrawerAnchorY) else { return }
        let wasVisible = drawerPanel.isVisible && drawerPanel.alphaValue > 0.5
        let reduceMotion = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion

        drawerHost?.apply(palette: viewModel.theme.palette, cornerRadius: viewModel.effectiveDrawerCornerRadius, interactive: true)

        if !wasVisible {
            if reduceMotion {
                drawerPanel.setFrame(targetFrame, display: true)
                drawerPanel.alphaValue = 1.0
                presentDrawerPanel(drawerPanel, for: drawer)
            } else {
                let startFrame = NSRect(
                    x: targetFrame.origin.x - 18,
                    y: targetFrame.origin.y,
                    width: targetFrame.width,
                    height: targetFrame.height
                )
                drawerPanel.setFrame(startFrame, display: true)
                drawerPanel.alphaValue = 0.0
                presentDrawerPanel(drawerPanel, for: drawer)

                NSAnimationContext.runAnimationGroup { ctx in
                    ctx.duration = 0.28 * viewModel.config.animationSpeed.durationMultiplier
                    ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.18, 0.92, 0.24, 1.0)
                    drawerPanel.animator().setFrame(targetFrame, display: true)
                    drawerPanel.animator().alphaValue = 1.0
                }
            }
        } else {
            drawerPanel.alphaValue = 1.0
            presentDrawerPanel(drawerPanel, for: drawer)
            if reduceMotion {
                drawerPanel.setFrame(targetFrame, display: true)
            } else {
                NSAnimationContext.runAnimationGroup { ctx in
                    ctx.duration = 0.24 * viewModel.config.animationSpeed.durationMultiplier
                    ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.2, 0.85, 0.25, 1.0)
                    drawerPanel.animator().setFrame(targetFrame, display: true)
                }
            }
        }

        installDrawerEventMonitors()
    }

    /// Synchronously closes the drawer with zero animation delay (used before opening Settings so no delayed orderOut steals key focus).
    public func closeDrawerImmediately() {
        drawerPresentationToken &+= 1
        removeDrawerEventMonitors()
        if let drawerPanel, drawerPanel.isVisible {
            drawerPanel.orderOut(nil)
            drawerPanel.alphaValue = 1.0
        }
    }

    /// Reliably orders a floating panel above other apps and grants proper key/IME focus for interactive drawers.
    private func presentDrawerPanel(_ panel: DrawerGlassPanel, for drawer: ActiveDrawer) {
        panel.orderFrontRegardless()
        switch drawer {
        case .quickPalette, .dropStaging, .resume, .more, .inbox:
            NSRunningApplication.current.activate(options: [.activateAllWindows])
            NSApp.activate()
            panel.makeKeyAndOrderFront(nil)
        case .none:
            break
        }
    }

    public func updateDrawerFrame(animated: Bool) {
        guard let drawerPanel, drawerPanel.isVisible, viewModel.activeDrawer != .none,
              let targetFrame = computeDrawerFrame(for: viewModel.activeDrawer, anchorNormalizedY: lastDrawerAnchorY) else { return }
        if animated && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
            NSAnimationContext.runAnimationGroup { ctx in
                ctx.duration = 0.22 * viewModel.config.animationSpeed.durationMultiplier
                ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.2, 0.85, 0.25, 1.0)
                drawerPanel.animator().setFrame(targetFrame, display: true)
            }
        } else {
            drawerPanel.setFrame(targetFrame, display: true)
        }
    }

    private func computeDrawerFrame(for drawer: ActiveDrawer, anchorNormalizedY: CGFloat?) -> NSRect? {
        guard let screen = activeTargetScreen() else { return nil }
        let stable = stableWorkBounds(on: screen)
        let railFrame = railPanel?.frame ?? NSRect(x: stable.minX + 8, y: stable.minY + 120, width: viewModel.sizePreset.railWidth, height: 760)

        let rawSize: NSSize
        switch drawer {
        case .inbox:
            rawSize = NSSize(width: 386, height: 470)
        case .resume:
            rawSize = NSSize(width: 376, height: 430)
        case .dropStaging:
            rawSize = NSSize(width: 396, height: 420)
        case .more:
            rawSize = NSSize(width: 416, height: 590)
        case .quickPalette:
            rawSize = NSSize(width: 440, height: 480)
        case .none:
            rawSize = NSSize(width: 380, height: 420)
        }

        let maxW = max(280, stable.maxX - railFrame.maxX - 24)
        let width = min(rawSize.width, maxW)
        let height = min(rawSize.height, max(240, stable.height - 48))

        let desiredX = railFrame.maxX + 12
        let clampedX = min(max(desiredX, stable.minX + 8), stable.maxX - width - 12)

        let desiredY: CGFloat
        switch drawer {
        case .inbox:
            desiredY = railFrame.maxY - height
        case .more:
            desiredY = railFrame.minY
        case .quickPalette:
            desiredY = railFrame.midY - height / 2
        case .resume, .dropStaging:
            let norm = anchorNormalizedY ?? 0.5
            let anchorY = railFrame.maxY - norm * railFrame.height
            desiredY = anchorY - height / 2
        case .none:
            desiredY = railFrame.midY - height / 2
        }

        let clampedY = min(max(desiredY, stable.minY + 24), stable.maxY - height - 16)
        return NSRect(x: round(clampedX), y: round(clampedY), width: width, height: height)
    }

    // MARK: - Temporary Give-Way (`暫時讓位` 5s Click-Through Fade)

    public func triggerGiveWay(seconds: Int = 5) {
        guard let railPanel, let screen = activeTargetScreen() else { return }
        if viewModel.isGivingWay {
            cancelGiveWay()
            return
        }

        viewModel.closeDrawer()
        viewModel.isGivingWay = true
        viewModel.giveWaySecondsRemaining = seconds
        railPanel.ignoresMouseEvents = true

        let reduceMotion = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
        let stable = stableWorkBounds(on: screen)
        let tuckedX = max(stable.minX, railPanel.frame.origin.x - 4)
        let tuckedFrame = NSRect(
            x: tuckedX,
            y: railPanel.frame.origin.y,
            width: railPanel.frame.width,
            height: railPanel.frame.height
        )

        if reduceMotion {
            railPanel.alphaValue = 0.14
        } else {
            NSAnimationContext.runAnimationGroup { ctx in
                ctx.duration = 0.22
                ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.2, 0.7, 0.2, 1.0)
                railPanel.animator().alphaValue = 0.14
                railPanel.animator().setFrame(tuckedFrame, display: true)
            }
        }

        giveWayTickTimer?.invalidate()
        let tick = Timer(timeInterval: 1.0, repeats: true) { [weak self] _ in
            Task { @MainActor in
                guard let self else { return }
                if self.viewModel.giveWaySecondsRemaining > 1 {
                    self.viewModel.giveWaySecondsRemaining -= 1
                }
            }
        }
        RunLoop.main.add(tick, forMode: .common)
        giveWayTickTimer = tick

        giveWayTimer?.invalidate()
        let restore = Timer(timeInterval: TimeInterval(seconds), repeats: false) { [weak self] _ in
            Task { @MainActor in
                self?.cancelGiveWay()
            }
        }
        RunLoop.main.add(restore, forMode: .common)
        giveWayTimer = restore
    }

    public func cancelGiveWay() {
        giveWayTimer?.invalidate()
        giveWayTimer = nil
        giveWayTickTimer?.invalidate()
        giveWayTickTimer = nil

        guard let railPanel else { return }
        viewModel.isGivingWay = false
        viewModel.giveWaySecondsRemaining = 0
        railPanel.ignoresMouseEvents = false

        let reduceMotion = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
        if reduceMotion {
            railPanel.alphaValue = 1.0
            updateRailLayout(animated: false)
        } else {
            NSAnimationContext.runAnimationGroup { ctx in
                ctx.duration = 0.24
                ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.2, 0.85, 0.25, 1.0)
                railPanel.animator().alphaValue = 1.0
            }
            updateRailLayout(animated: true)
        }
    }

    // MARK: - Observers & Dismissal Monitors

    private func installObservers() {
        screenObserver = NotificationCenter.default.addObserver(
            forName: NSApplication.didChangeScreenParametersNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            Task { @MainActor in
                // Keep rail rock-steady without animation jitter if only native Dock auto-hide fired
                self?.updateRailLayout(animated: false)
                self?.updateDrawerFrame(animated: false)
            }
        }

        accessibilityObserver = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.accessibilityDisplayOptionsDidChangeNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            Task { @MainActor in
                self?.applyAppearanceAndGeometry(animated: false)
            }
        }
    }

    private func installDrawerEventMonitors() {
        removeDrawerEventMonitors()

        // Global monitor for clicks on other apps
        clickOutsideGlobalMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] _ in
            Task { @MainActor in
                self?.dismissIfClickOutside()
            }
        }

        // Local monitor for clicks on other AgentDock windows (e.g. Settings)
        clickOutsideLocalMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] event in
            self?.dismissIfClickOutside()
            return event
        }

        // Escape & 1-9 quick jump when not editing text / composing IME
        localKeyMonitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown]) { [weak self] event in
            guard let self, self.viewModel.activeDrawer != .none else { return event }
            if event.keyCode == 53 { // Escape
                self.viewModel.closeDrawer()
                return nil
            }
            if let responder = self.drawerPanel?.firstResponder, responder is NSTextView {
                return event
            }
            if let chars = event.charactersIgnoringModifiers,
               chars.count == 1,
               let digit = Int(chars), (1...9).contains(digit),
               event.modifierFlags.intersection([.command, .option, .control]).isEmpty {
                if self.viewModel.handleNumericShortcut(digit) {
                    return nil
                }
            }
            return event
        }
    }

    private func dismissIfClickOutside() {
        let loc = NSEvent.mouseLocation
        let inRail = railPanel?.frame.contains(loc) ?? false
        let inDrawer = drawerPanel?.frame.contains(loc) ?? false
        if !inRail && !inDrawer {
            viewModel.closeDrawer()
        }
    }

    private func removeDrawerEventMonitors() {
        if let m = clickOutsideGlobalMonitor {
            NSEvent.removeMonitor(m)
            clickOutsideGlobalMonitor = nil
        }
        if let m = clickOutsideLocalMonitor {
            NSEvent.removeMonitor(m)
            clickOutsideLocalMonitor = nil
        }
        if let m = localKeyMonitor {
            NSEvent.removeMonitor(m)
            localKeyMonitor = nil
        }
    }
}
