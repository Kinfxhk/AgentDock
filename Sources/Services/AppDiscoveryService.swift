import AppKit
import Foundation

public struct InstalledAppInfo: Identifiable, Hashable, Sendable {
    public var id: String { bundleID.isEmpty ? path : bundleID }
    public var name: String
    public var bundleID: String
    public var path: String
    public var suggestedGroup: DockGroup
    public var isKnownAIApp: Bool
}

/// 100% generic, privacy-clean local AI/Agent application & CLI discovery.
/// Contains zero personal paths, hostnames, or private software names.
public final class AppDiscoveryService: @unchecked Sendable {
    public static let shared = AppDiscoveryService()

    // Public catalog of well-known AI Agent / IDE / LLM macOS bundle identifiers
    private let knownAgentBundleIDs: Set<String> = [
        "com.t3tools.t3code",
        "com.nousresearch.hermes",
        "com.google.antigravity",
        "com.todesktop.230313mzl4w4u92",   // Cursor / forks
        "com.anysphere.sand",              // Grok Bot / Sand
        "com.meta.endo",                   // Muse
        "com.anthropic.claudefordesktop",
        "com.openai.chat",
        "com.openai.codex",
        "com.exafunction.windsurf",
        "dev.zed.Zed",
        "ai.elementlabs.lmstudio",
        "com.electron.ollama",
        "com.jan.app",
        "ai.perplexity.mac",
        "com.quora.poe.electron",
        "com.trycua.driver",
        "com.github.copilot"
    ]

    private let knownStudioKeywords: [String] = [
        "prompt", "whisper", "comfy", "draw things", "diffusion", "raycast"
    ]

    private let genericAIKeywords: [String] = [
        "agent", "claude", "codex", "gemini", "antigravity", "cursor", "windsurf",
        "hermes", "grok", "chatgpt", "openai", "ollama", "lm studio", "perplexity",
        "copilot", "opencode", "muse", "cua", "prompt", "whisper", "llm", "t3 code"
    ]

    private init() {}

    /// Reads the user's current macOS native Dock apps (read-only) to preserve their muscle-memory ordering.
    public func readNativeDockEntries() -> [NativeDockEntry] {
        let dockPlist = URL(fileURLWithPath: NSHomeDirectory())
            .appendingPathComponent("Library/Preferences/com.apple.dock.plist")
        guard let data = try? Data(contentsOf: dockPlist),
              let plist = try? PropertyListSerialization.propertyList(from: data, format: nil) as? [String: Any],
              let apps = plist["persistent-apps"] as? [[String: Any]] else {
            return []
        }

        var entries: [NativeDockEntry] = []
        for (idx, item) in apps.enumerated() {
            guard let tileData = item["tile-data"] as? [String: Any] else { continue }
            let label = (tileData["file-label"] as? String) ?? "App"
            let bid = (tileData["bundle-identifier"] as? String) ?? ""
            var path = ""
            if let fileData = tileData["file-data"] as? [String: Any],
               let urlStr = fileData["_CFURLString"] as? String,
               let url = URL(string: urlStr) {
                path = url.path
            }
            let isAI = isRecognizedAIApp(name: label, bundleID: bid)
            entries.append(NativeDockEntry(
                index: idx + 1,
                label: label,
                bundleID: bid,
                appPath: path,
                isAIAgentApp: isAI
            ))
        }
        return entries
    }

    /// Scans `/Applications` and `~/Applications` for all installed macOS `.app` bundles.
    public func scanInstalledApplications() -> [InstalledAppInfo] {
        let fm = FileManager.default
        let searchDirs = [
            URL(fileURLWithPath: "/Applications"),
            URL(fileURLWithPath: "/Applications/Utilities"),
            URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Applications")
        ]
        var results: [InstalledAppInfo] = []
        var seen = Set<String>()

        for dir in searchDirs {
            guard let contents = try? fm.contentsOfDirectory(
                at: dir,
                includingPropertiesForKeys: nil,
                options: [.skipsHiddenFiles]
            ) else { continue }

            for url in contents where url.pathExtension == "app" {
                let infoURL = url.appendingPathComponent("Contents/Info.plist")
                var bid = ""
                var displayName = url.deletingPathExtension().lastPathComponent
                if let data = try? Data(contentsOf: infoURL),
                   let pl = try? PropertyListSerialization.propertyList(from: data, format: nil) as? [String: Any] {
                    bid = (pl["CFBundleIdentifier"] as? String) ?? ""
                    if let d = pl["CFBundleDisplayName"] as? String, !d.isEmpty {
                        displayName = d
                    }
                }
                // Keep folder filename if bundle rebrands display name (e.g. Grok Build.app)
                let fileBase = url.deletingPathExtension().lastPathComponent
                let finalName = fileBase
                let key = bid.isEmpty ? url.path : bid
                guard !seen.contains(key), key != Bundle.main.bundleIdentifier else { continue }
                seen.insert(key)

                let isAI = isRecognizedAIApp(name: "\(finalName) \(displayName)", bundleID: bid)
                let group = suggestedGroup(name: finalName, bundleID: bid)
                results.append(InstalledAppInfo(
                    name: finalName,
                    bundleID: bid,
                    path: url.path,
                    suggestedGroup: group,
                    isKnownAIApp: isAI
                ))
            }
        }
        return results.sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    /// Generates an initial, clean list of DockSlots honoring existing native Dock ordering.
    public func discoverInitialSlots() -> (slots: [DockSlot], dockSnapshot: [NativeDockEntry]) {
        let nativeEntries = readNativeDockEntries()
        let installed = scanInstalledApplications()
        let installedByBid = Dictionary(uniqueKeysWithValues: installed.filter { !$0.bundleID.isEmpty }.map { ($0.bundleID, $0) })

        var slots: [DockSlot] = []
        var addedBids = Set<String>()

        // 1. First preserve exact order of AI apps already pinned in the native macOS Dock!
        for entry in nativeEntries where entry.isAIAgentApp {
            let appInfo = installedByBid[entry.bundleID]
            let appPath = appInfo?.path ?? entry.appPath
            guard !appPath.isEmpty, FileManager.default.fileExists(atPath: appPath) else { continue }
            guard !addedBids.contains(entry.bundleID) else { continue }
            addedBids.insert(entry.bundleID)

            let cleanName = cleanDisplayName(entry.label)
            let group = suggestedGroup(name: cleanName, bundleID: entry.bundleID)
            slots.append(DockSlot(
                id: "app-\(entry.bundleID)",
                canonicalName: cleanName,
                customAlias: nil,
                group: group,
                destination: DockDestination(
                    kind: .nativeApp,
                    bundleIdentifier: entry.bundleID,
                    appPath: appPath
                ),
                originalNativeDockIndex: entry.index,
                isPinnedToRail: true
            ))
        }

        // 2. Also add other installed AI apps into the library (not pinned if rail already has 8+)
        for info in installed where info.isKnownAIApp {
            guard !addedBids.contains(info.bundleID) else { continue }
            // Keep Raycast & CuaDriver in library ("更多") by default unless rail is sparse
            let lower = info.name.lowercased()
            let defaultPin = slots.filter(\.isPinnedToRail).count < 8 && !lower.contains("raycast") && !lower.contains("cua")
            addedBids.insert(info.bundleID)
            slots.append(DockSlot(
                id: "app-\(info.bundleID)",
                canonicalName: cleanDisplayName(info.name),
                customAlias: nil,
                group: info.suggestedGroup,
                destination: DockDestination(
                    kind: .nativeApp,
                    bundleIdentifier: info.bundleID,
                    appPath: info.path
                ),
                originalNativeDockIndex: nil,
                isPinnedToRail: defaultPin
            ))
        }

        // 3. Discover installed AI CLIs into the "更多" library (one-click promote to rail!)
        let cliSlots = discoverCLISlots()
        slots.append(contentsOf: cliSlots)

        return (slots, nativeEntries)
    }

    /// Scans common local binary paths for installed open-source / public AI CLI agents.
    public func discoverCLISlots() -> [DockSlot] {
        let fm = FileManager.default
        let home = NSHomeDirectory()
        let binDirs = [
            "\(home)/.local/bin",
            "\(home)/.grok/bin",
            "/opt/homebrew/bin",
            "/usr/local/bin"
        ]
        let catalog: [(bin: String, title: String, monogram: String, command: String)] = [
            ("codex", "Codex CLI", "CX", "codex"),
            ("claude", "Claude Code", "CL", "claude"),
            ("agy", "Antigravity CLI", "AG", "agy"),
            ("hermes", "Hermes CLI", "HM", "hermes"),
            ("opencode", "OpenCode", "OC", "opencode"),
            ("aider", "Aider", "AI", "aider"),
            ("ollama", "Ollama", "OL", "ollama list"),
            ("higgsfield", "Higgsfield CLI", "HF", "higgsfield --help"),
            ("cua-driver", "Cua Driver CLI", "CU", "cua-driver --help")
        ]

        var found: [DockSlot] = []
        var seen = Set<String>()

        for entry in catalog {
            for dir in binDirs {
                let full = "\(dir)/\(entry.bin)"
                if fm.isExecutableFile(atPath: full), !seen.contains(entry.bin) {
                    seen.insert(entry.bin)
                    let quotedBin = "'\(full.replacingOccurrences(of: "'", with: "'\\''"))'"
                    let finalCmd: String
                    if entry.command.contains(" ") {
                        let args = entry.command.split(separator: " ", maxSplits: 1).dropFirst().joined()
                        finalCmd = "\(quotedBin) \(args)"
                    } else {
                        finalCmd = quotedBin
                    }
                    found.append(DockSlot(
                        id: "cli-\(entry.bin)",
                        canonicalName: entry.title,
                        group: .custom,
                        destination: DockDestination(
                            kind: .cliSession,
                            cliCommand: finalCmd,
                            badgeGlyph: "terminal",
                            badgeMonogram: entry.monogram
                        ),
                        isPinnedToRail: false
                    ))
                    break
                }
            }
        }

        // Dynamically discover any local `hermes-acp-*` specialist wrappers with strict name validation & shell quoting
        let localBin = "\(home)/.local/bin"
        let safeRoleChars = CharacterSet.alphanumerics.union(CharacterSet(charactersIn: "-_"))
        if let items = try? fm.contentsOfDirectory(atPath: localBin) {
            let specialists = items.filter { $0.hasPrefix("hermes-acp-") && $0 != "hermes-acp-default" }.sorted()
            for sp in specialists.prefix(12) {
                let role = String(sp.dropFirst("hermes-acp-".count))
                guard !role.isEmpty, role.unicodeScalars.allSatisfy({ safeRoleChars.contains($0) }) else { continue }
                let quotedHermes = "'\("\(localBin)/hermes".replacingOccurrences(of: "'", with: "'\\''"))'"
                let quotedRole = "'\(role)'"
                let niceName = "Hermes · \(role)"
                let mono = String(role.prefix(2)).uppercased()
                found.append(DockSlot(
                    id: "cli-hermes-\(role)",
                    canonicalName: niceName,
                    group: .custom,
                    destination: DockDestination(
                        kind: .cliSession,
                        cliCommand: "\(quotedHermes) --profile \(quotedRole)",
                        badgeGlyph: "sparkles",
                        badgeMonogram: mono
                    ),
                    isPinnedToRail: false
                ))
            }
        }

        return found
    }

    private func isRecognizedAIApp(name: String, bundleID: String) -> Bool {
        if knownAgentBundleIDs.contains(bundleID) { return true }
        let hay = "\(name) \(bundleID)".lowercased()
        // Exclude generic web browsers & system utilities
        let blocked = ["safari", "chrome", "zen", "helium", "firefox", "arc", "xcode", "apple.", "whatsapp", "telegram"]
        if blocked.contains(where: { hay.contains($0) }) { return false }
        return genericAIKeywords.contains(where: { hay.contains($0) })
    }

    private func suggestedGroup(name: String, bundleID: String) -> DockGroup {
        let hay = "\(name) \(bundleID)".lowercased()
        if knownStudioKeywords.contains(where: { hay.contains($0) }) {
            return .studio
        }
        return .agents
    }

    private func cleanDisplayName(_ raw: String) -> String {
        raw.replacingOccurrences(of: " (Beta)", with: "")
            .trimmingCharacters(in: .whitespacesAndNewlines)
    }
}
