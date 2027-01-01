import AppKit
import Foundation

/// Safe, explicit routing for launching apps, opening validated URLs, launching CLI sessions in Terminal,
/// and executing user-confirmed file handoffs.
@MainActor
public final class RoutingService {
    public static let shared = RoutingService()

    private init() {}

    public static func shellQuote(_ value: String) -> String {
        "'\(value.replacingOccurrences(of: "'", with: "'\\''"))'"
    }

    /// Standard left-click launch or focus of a DockSlot. Returns an optional error message if launch failed.
    @discardableResult
    public func open(slot: DockSlot, terminal: TerminalPreference) -> String? {
        switch slot.destination.kind {
        case .nativeApp:
            openNativeApp(bundleID: slot.destination.bundleIdentifier, path: slot.destination.appPath)
            return nil
        case .cliSession:
            if let cmd = slot.destination.cliCommand {
                return launchCLICommand(cmd, in: terminal, workingDirectory: slot.destination.workingDirectory)
            }
            return "未設定執行指令。"
        case .webWorkspace:
            if let urlStr = slot.destination.webURL, let url = URL(string: urlStr), isSafeWebOrAppURL(url) {
                openURL(url, preferredBrowserBundleID: slot.destination.preferredBrowserBundleID)
                return nil
            }
            return "網址格式無效或不受支援。"
        case .pinnedWork:
            if let urlStr = slot.destination.webURL, let url = URL(string: urlStr), isSafeWebOrAppURL(url) {
                openURL(url, preferredBrowserBundleID: nil)
                return nil
            } else if let path = slot.destination.workingDirectory, FileManager.default.fileExists(atPath: path) {
                NSWorkspace.shared.open(URL(fileURLWithPath: path))
                return nil
            }
            return "找不到對應工作路徑。"
        }
    }

    public func openNativeApp(bundleID: String?, path: String?) {
        if let bid = bundleID,
           let running = NSWorkspace.shared.runningApplications.first(where: { $0.bundleIdentifier == bid }) {
            running.unhide()
            running.activate(options: [.activateAllWindows])
            if let appURL = running.bundleURL ?? resolvedAppURL(bundleID: bid, path: path) {
                let config = NSWorkspace.OpenConfiguration()
                config.activates = true
                NSWorkspace.shared.openApplication(at: appURL, configuration: config)
            }
            return
        }

        if let appURL = resolvedAppURL(bundleID: bundleID, path: path) {
            let config = NSWorkspace.OpenConfiguration()
            config.activates = true
            NSWorkspace.shared.openApplication(at: appURL, configuration: config)
        }
    }

    public func revealInFinder(slot: DockSlot) {
        if let url = resolvedAppURL(bundleID: slot.destination.bundleIdentifier, path: slot.destination.appPath) {
            NSWorkspace.shared.activateFileViewerSelecting([url])
        } else if let cmd = slot.destination.cliCommand {
            let cleaned = cmd.trimmingCharacters(in: CharacterSet(charactersIn: "'\" "))
            let binPath = cleaned.split(separator: " ").first.map(String.init) ?? cleaned
            if FileManager.default.fileExists(atPath: binPath) {
                NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: binPath)])
            }
        }
    }

    public func revealFileInFinder(path: String) {
        guard FileManager.default.fileExists(atPath: path) else { return }
        NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: path)])
    }

    public func openFiles(_ urls: [URL], with slot: DockSlot) -> Bool {
        let localFiles = urls.filter(\.isFileURL)
        guard !localFiles.isEmpty,
              let appURL = resolvedAppURL(bundleID: slot.destination.bundleIdentifier, path: slot.destination.appPath) else {
            return false
        }
        let config = NSWorkspace.OpenConfiguration()
        config.activates = true
        NSWorkspace.shared.open(localFiles, withApplicationAt: appURL, configuration: config)
        return true
    }

    public func openWorkItem(_ item: WorkItem) {
        if let bid = item.appBundleID {
            openNativeApp(bundleID: bid, path: nil)
        }
        if let route = item.routeURL, let url = URL(string: route), isSafeWebOrAppURL(url) {
            NSWorkspace.shared.open(url)
        }
    }

    public func openPinnedWork(_ pin: PinnedWorkDestination, slot: DockSlot?) {
        if let folder = pin.folderPath, FileManager.default.fileExists(atPath: folder) {
            if let slot, openFiles([URL(fileURLWithPath: folder)], with: slot) {
                return
            }
            NSWorkspace.shared.open(URL(fileURLWithPath: folder))
            return
        }
        if let route = pin.routeURL, let url = URL(string: route), isSafeWebOrAppURL(url) {
            NSWorkspace.shared.open(url)
            return
        }
        if let slot {
            openNativeApp(bundleID: slot.destination.bundleIdentifier, path: slot.destination.appPath)
        }
    }

    public func openURL(_ url: URL, preferredBrowserBundleID: String?) {
        guard isSafeWebOrAppURL(url) else { return }
        if let bid = preferredBrowserBundleID,
           let browserURL = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid) {
            let config = NSWorkspace.OpenConfiguration()
            config.activates = true
            NSWorkspace.shared.open([url], withApplicationAt: browserURL, configuration: config)
        } else {
            NSWorkspace.shared.open(url)
        }
    }

    public func openDesktopAndDockSettings() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.Desktop-Settings.extension") {
            NSWorkspace.shared.open(url)
        }
    }

    /// Launches a CLI command safely. Rejects/sanitizes all line breaks & control characters before AppleScript interpolation.
    @discardableResult
    public func launchCLICommand(_ command: String, in terminal: TerminalPreference, workingDirectory: String?) -> String? {
        let forbidden = CharacterSet.newlines
            .union(.controlCharacters)
            .union(CharacterSet(charactersIn: "\u{2028}\u{2029}"))

        guard command.rangeOfCharacter(from: forbidden) == nil else {
            return "指令包含唔安全嘅換行或控制字元，已拒絕執行。"
        }
        if let wd = workingDirectory, wd.rangeOfCharacter(from: forbidden) != nil {
            return "工作資料夾路徑包含無效控制字元。"
        }

        let cdPrefix = workingDirectory.map { "cd \(Self.shellQuote($0)) && " } ?? ""
        let fullCommand = cdPrefix + command

        // Ghostty native process launch (no AppleScript needed)
        if terminal == .ghostty,
           let ghosttyURL = NSWorkspace.shared.urlForApplication(withBundleIdentifier: "com.mitchellh.ghostty") {
            let config = NSWorkspace.OpenConfiguration()
            config.arguments = ["-e", "/bin/zsh", "-lc", "\(fullCommand); exec /bin/zsh"]
            config.activates = true
            NSWorkspace.shared.openApplication(at: ghosttyURL, configuration: config)
            return nil
        }

        let escaped = fullCommand
            .replacingOccurrences(of: "\\", with: "\\\\")
            .replacingOccurrences(of: "\"", with: "\\\"")

        let scriptSource: String
        switch terminal {
        case .iterm:
            scriptSource = """
            tell application "iTerm"
                activate
                create window with default profile command "\(escaped)"
            end tell
            """
        case .terminal, .ghostty, .warp:
            scriptSource = """
            tell application "Terminal"
                activate
                do script "\(escaped)"
            end tell
            """
        }

        guard let script = NSAppleScript(source: scriptSource) else {
            return "無法建立終端機啟動腳本。"
        }
        var err: NSDictionary?
        script.executeAndReturnError(&err)
        if let err {
            let msg = (err[NSAppleScript.errorBriefMessage] as? String) ?? "需要允許終端機自動化權限（Automation）"
            return "未能開啟終端機：\(msg)"
        }
        return nil
    }

    public func copyToPasteboard(_ text: String) {
        let pb = NSPasteboard.general
        pb.clearContents()
        pb.setString(text, forType: .string)
    }

    public func resolvedAppURL(bundleID: String?, path: String?) -> URL? {
        if let path, !path.isEmpty, FileManager.default.fileExists(atPath: path) {
            return URL(fileURLWithPath: path)
        }
        if let bid = bundleID, let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid) {
            return url
        }
        return nil
    }

    /// Strict HTTPS-only check used for unattended hotkey auto-jump.
    public func isAutoJumpSafeURL(_ url: URL) -> Bool {
        guard let scheme = url.scheme?.lowercased(), scheme == "https",
              let host = url.host, !host.isEmpty else {
            return false
        }
        return true
    }

    /// Validated web & known app schemes for deliberate user click actions.
    public func isSafeWebOrAppURL(_ url: URL) -> Bool {
        guard let scheme = url.scheme?.lowercased() else { return false }
        if scheme == "https" {
            return !(url.host?.isEmpty ?? true)
        }
        if scheme == "http" {
            // Allow plain HTTP only for loopback hosts
            let h = (url.host ?? "").lowercased()
            return h == "127.0.0.1" || h == "localhost" || h == "::1"
        }
        let allowedAppSchemes: Set<String> = ["t3code", "hermes", "cursor", "antigravity", "raycast"]
        return allowedAppSchemes.contains(scheme)
    }
}
