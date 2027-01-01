import AppKit
import SwiftUI

@main
struct AgentDockApp: App {
    @NSApplicationDelegateAdaptor(AgentDockAppDelegate.self) var appDelegate

    var body: some Scene {
        Settings {
            EmptyView()
        }
    }
}

@MainActor
final class AgentDockAppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var viewModel: DockViewModel!
    private var railController: RailWindowController!
    private var statusItem: NSStatusItem?
    private var settingsWindow: NSWindow?

    func applicationDidFinishLaunching(_ notification: Notification) {
        // Run as accessory app so AgentDock itself never clutters the native bottom macOS Dock
        NSApp.setActivationPolicy(.accessory)

        viewModel = DockViewModel()
        railController = RailWindowController(viewModel: viewModel)
        viewModel.windowController = railController
        viewModel.onOpenSettings = { [weak self] in
            self?.showSettingsWindow()
        }

        setupMenuBarItem()
        viewModel.startServices()
        railController.start()

        // Optional scripting launch flags (--open-inbox, --open-more, --open-palette, --open-settings)
        let args = Set(CommandLine.arguments)
        Task { @MainActor in
            try? await Task.sleep(for: .milliseconds(250))
            if args.contains("--open-inbox") {
                self.viewModel.toggleDrawer(.inbox, anchorNormalizedY: 0.08)
            } else if args.contains("--open-more") {
                self.viewModel.toggleDrawer(.more, anchorNormalizedY: 0.92)
            } else if args.contains("--open-palette") {
                self.viewModel.toggleDrawer(.quickPalette, anchorNormalizedY: 0.5)
            } else if args.contains("--open-settings-tools") {
                self.showSettingsWindow(initialTab: .tools)
            } else if args.contains("--open-settings") {
                self.showSettingsWindow(initialTab: .appearance)
            }
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        viewModel?.stopServices()
        railController?.stop()
    }

    private func setupMenuBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let button = item.button {
            let img = NSImage(systemSymbolName: "sidebar.left", accessibilityDescription: "AgentDock")
            img?.isTemplate = true
            button.image = img
        }
        let menu = buildStatusMenu()
        menu.delegate = self
        item.menu = menu
        self.statusItem = item
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        for item in menu.items {
            if let sub = item.submenu {
                for subItem in sub.items {
                    if let raw = subItem.representedObject as? String {
                        if raw == viewModel.theme.rawValue || raw == viewModel.sizePreset.rawValue {
                            subItem.state = .on
                        } else {
                            subItem.state = .off
                        }
                    }
                }
            }
        }
    }

    private func buildStatusMenu() -> NSMenu {
        let menu = NSMenu()

        let openInbox = NSMenuItem(title: "打開工作匣 / 待處理 (⌃⇧⌘J)", action: #selector(menuOpenInbox), keyEquivalent: "")
        openInbox.target = self
        menu.addItem(openInbox)

        let openPalette = NSMenuItem(title: "快速搜尋面板 (⌃⇧⌘K)", action: #selector(menuOpenPalette), keyEquivalent: "")
        openPalette.target = self
        menu.addItem(openPalette)

        let giveWay = NSMenuItem(title: "暫時讓位 5 秒 (⌃⇧⌘L)", action: #selector(menuGiveWay), keyEquivalent: "")
        giveWay.target = self
        menu.addItem(giveWay)

        let fitWin = NSMenuItem(title: "將目前視窗貼齊側欄 (⌃⇧⌘F)", action: #selector(menuFitWindow), keyEquivalent: "")
        fitWin.target = self
        menu.addItem(fitWin)

        let undoFit = NSMenuItem(title: "還原上次視窗位置", action: #selector(menuUndoFit), keyEquivalent: "")
        undoFit.target = self
        menu.addItem(undoFit)

        menu.addItem(.separator())

        // Quick Theme Submenu
        let themeItem = NSMenuItem(title: "切換液態玻璃主題", action: nil, keyEquivalent: "")
        let themeMenu = NSMenu()
        for theme in DockThemeID.allCases {
            let tItem = NSMenuItem(title: theme.displayName, action: #selector(menuSelectTheme(_:)), keyEquivalent: "")
            tItem.target = self
            tItem.representedObject = theme.rawValue
            themeMenu.addItem(tItem)
        }
        themeItem.submenu = themeMenu
        menu.addItem(themeItem)

        // Quick Size Submenu
        let sizeItem = NSMenuItem(title: "側欄尺寸", action: nil, keyEquivalent: "")
        let sizeMenu = NSMenu()
        for preset in RailSizePreset.allCases {
            let sItem = NSMenuItem(title: preset.displayName, action: #selector(menuSelectSize(_:)), keyEquivalent: "")
            sItem.target = self
            sItem.representedObject = preset.rawValue
            sizeMenu.addItem(sItem)
        }
        sizeItem.submenu = sizeMenu
        menu.addItem(sizeItem)

        menu.addItem(.separator())

        let settings = NSMenuItem(title: "偏好設定與原生 Dock 整理…", action: #selector(menuOpenSettings), keyEquivalent: ",")
        settings.target = self
        menu.addItem(settings)

        let quit = NSMenuItem(title: "結束 AgentDock", action: #selector(menuQuit), keyEquivalent: "q")
        quit.target = self
        menu.addItem(quit)

        return menu
    }

    @objc private func menuOpenInbox() {
        viewModel.toggleDrawer(.inbox, anchorNormalizedY: 0.08)
    }

    @objc private func menuOpenPalette() {
        viewModel.toggleDrawer(.quickPalette, anchorNormalizedY: 0.5)
    }

    @objc private func menuGiveWay() {
        railController.triggerGiveWay(seconds: 5)
    }

    @objc private func menuFitWindow() {
        viewModel.fitFrontWindowBesideRail()
    }

    @objc private func menuUndoFit() {
        viewModel.undoWindowFit()
    }

    @objc private func menuSelectTheme(_ sender: NSMenuItem) {
        if let raw = sender.representedObject as? String, let theme = DockThemeID(rawValue: raw) {
            viewModel.setTheme(theme)
        }
    }

    @objc private func menuSelectSize(_ sender: NSMenuItem) {
        if let raw = sender.representedObject as? String, let preset = RailSizePreset(rawValue: raw) {
            viewModel.setSizePreset(preset)
        }
    }

    @objc private func menuOpenSettings() {
        showSettingsWindow()
    }

    @objc private func menuQuit() {
        NSApp.terminate(nil)
    }

    func showSettingsWindow(initialTab: SettingsTab = .appearance) {
        viewModel.closeDrawerImmediately()
        viewModel.selectedSettingsTab = initialTab.rawValue

        if let existing = settingsWindow {
            NSRunningApplication.current.activate(options: [.activateAllWindows])
            NSApp.activate()
            existing.makeKeyAndOrderFront(nil)
            return
        }

        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 700, height: 570),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        window.title = "AgentDock 設定"
        window.isReleasedWhenClosed = false
        window.center()
        window.contentView = NSHostingView(rootView: SettingsView(viewModel: viewModel))
        NSRunningApplication.current.activate(options: [.activateAllWindows])
        NSApp.activate()
        window.makeKeyAndOrderFront(nil)
        self.settingsWindow = window
    }
}
