import Darwin
import Foundation

public enum ConfigLoadResult: Sendable {
    case missing
    case loaded(AgentDockConfig)
    case corrupt(String)
}

public final class ConfigStore: @unchecked Sendable {
    public static let shared = ConfigStore()

    private let fileManager = FileManager.default
    public let appSupportDirectory: URL
    public let configURL: URL

    private init() {
        if let overrideDir = ProcessInfo.processInfo.environment["AGENTDOCK_CONFIG_DIR"], !overrideDir.isEmpty {
            self.appSupportDirectory = URL(fileURLWithPath: overrideDir, isDirectory: true)
        } else {
            let base = fileManager.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
                ?? URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Library/Application Support")
            self.appSupportDirectory = base.appendingPathComponent("AgentDock", isDirectory: true)
        }
        self.configURL = appSupportDirectory.appendingPathComponent("config.json")
    }

    public func loadDetailed() -> ConfigLoadResult {
        guard fileManager.fileExists(atPath: configURL.path) else {
            return .missing
        }
        do {
            let data = try Data(contentsOf: configURL)
            let decoder = JSONDecoder()
            decoder.dateDecodingStrategy = .iso8601
            let config = try decoder.decode(AgentDockConfig.self, from: data)
            return .loaded(config)
        } catch {
            return .corrupt(error.localizedDescription)
        }
    }

    public func save(_ config: AgentDockConfig) {
        do {
            try fileManager.createDirectory(
                at: appSupportDirectory,
                withIntermediateDirectories: true,
                attributes: [.posixPermissions: 0o700]
            )
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
            encoder.dateEncodingStrategy = .iso8601
            let data = try encoder.encode(config)
            try data.write(to: configURL, options: .atomic)
            _ = chmod(configURL.path, 0o600)
        } catch {
            // Silently keep running if disk write transiently fails
        }
    }
}
