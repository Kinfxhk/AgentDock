import Foundation

// MARK: - Polymorphic Dock Slot & Destination Architecture

public enum DockGroup: String, Codable, CaseIterable, Identifiable, Sendable {
    case agents = "agents"
    case studio = "studio"
    case custom = "custom"

    public var id: String { rawValue }
    public var displayName: String {
        switch self {
        case .agents: return "AI Agents & IDEs"
        case .studio: return "AI 工具與創作"
        case .custom: return "自訂捷徑"
        }
    }
    public var shortName: String {
        switch self {
        case .agents: return "Agents"
        case .studio: return "工具"
        case .custom: return "自訂"
        }
    }
}

public enum DestinationKind: String, Codable, Sendable {
    case nativeApp
    case cliSession
    case webWorkspace
    case pinnedWork
}

public struct DockDestination: Codable, Equatable, Hashable, Sendable {
    public var kind: DestinationKind
    public var bundleIdentifier: String?
    public var appPath: String?
    public var cliCommand: String?
    public var workingDirectory: String?
    public var webURL: String?
    public var preferredBrowserBundleID: String?
    public var badgeGlyph: String?
    public var badgeMonogram: String?

    public init(
        kind: DestinationKind,
        bundleIdentifier: String? = nil,
        appPath: String? = nil,
        cliCommand: String? = nil,
        workingDirectory: String? = nil,
        webURL: String? = nil,
        preferredBrowserBundleID: String? = nil,
        badgeGlyph: String? = nil,
        badgeMonogram: String? = nil
    ) {
        self.kind = kind
        self.bundleIdentifier = bundleIdentifier
        self.appPath = appPath
        self.cliCommand = cliCommand
        self.workingDirectory = workingDirectory
        self.webURL = webURL
        self.preferredBrowserBundleID = preferredBrowserBundleID
        self.badgeGlyph = badgeGlyph
        self.badgeMonogram = badgeMonogram
    }
}

public struct DockSlot: Identifiable, Codable, Equatable, Hashable, Sendable {
    public var id: String
    public var canonicalName: String
    public var customAlias: String?
    public var group: DockGroup
    public var destination: DockDestination
    public var originalNativeDockIndex: Int?
    public var isPinnedToRail: Bool

    public var displayLabel: String {
        if let alias = customAlias?.trimmingCharacters(in: .whitespacesAndNewlines), !alias.isEmpty {
            return alias
        }
        return canonicalName
    }

    public init(
        id: String = UUID().uuidString,
        canonicalName: String,
        customAlias: String? = nil,
        group: DockGroup = .agents,
        destination: DockDestination,
        originalNativeDockIndex: Int? = nil,
        isPinnedToRail: Bool = true
    ) {
        self.id = id
        self.canonicalName = canonicalName
        self.customAlias = customAlias
        self.group = group
        self.destination = destination
        self.originalNativeDockIndex = originalNativeDockIndex
        self.isPinnedToRail = isPinnedToRail
    }
}

// MARK: - Work Sessions, Attention Queue & Follow Results

public enum WorkStateKind: String, Codable, Sendable {
    case waitingForHuman
    case actionableError
    case completed
    case running
    case unverified
}

public struct WorkItem: Identifiable, Codable, Equatable, Sendable {
    public var id: String
    public var source: String
    public var appBundleID: String?
    public var appDisplayName: String
    public var title: String
    public var subtitle: String
    public var environmentName: String
    public var state: WorkStateKind
    public var routeURL: String?
    public var outputFilePath: String?
    public var isWatched: Bool
    public var updatedAt: Date

    public init(
        id: String,
        source: String,
        appBundleID: String? = nil,
        appDisplayName: String,
        title: String,
        subtitle: String,
        environmentName: String = "Local",
        state: WorkStateKind,
        routeURL: String? = nil,
        outputFilePath: String? = nil,
        isWatched: Bool = false,
        updatedAt: Date = Date()
    ) {
        self.id = id
        self.source = source
        self.appBundleID = appBundleID
        self.appDisplayName = appDisplayName
        self.title = title
        self.subtitle = subtitle
        self.environmentName = environmentName
        self.state = state
        self.routeURL = routeURL
        self.outputFilePath = outputFilePath
        self.isWatched = isWatched
        self.updatedAt = updatedAt
    }
}

public struct PinnedWorkDestination: Identifiable, Codable, Equatable, Sendable {
    public var id: String
    public var slotID: String
    public var title: String
    public var subtitle: String
    public var environmentName: String
    public var routeURL: String?
    public var folderPath: String?

    public init(
        id: String = UUID().uuidString,
        slotID: String,
        title: String,
        subtitle: String,
        environmentName: String = "Local",
        routeURL: String? = nil,
        folderPath: String? = nil
    ) {
        self.id = id
        self.slotID = slotID
        self.title = title
        self.subtitle = subtitle
        self.environmentName = environmentName
        self.routeURL = routeURL
        self.folderPath = folderPath
    }
}

// MARK: - Local AI Service Diagnostics & Remote Nodes

public enum ServiceHealthState: String, Codable, Sendable {
    case healthy
    case reachableAuthRequired
    case stopped
    case unreachable
}

public struct LocalServiceEndpoint: Identifiable, Codable, Equatable, Sendable {
    public var id: String
    public var name: String
    public var host: String
    public var port: Int
    public var healthPath: String
    public var isOptional: Bool

    public init(id: String = UUID().uuidString, name: String, host: String = "127.0.0.1", port: Int, healthPath: String = "/health", isOptional: Bool = true) {
        self.id = id
        self.name = name
        self.host = host
        self.port = port
        self.healthPath = healthPath
        self.isOptional = isOptional
    }
}

public struct LocalServiceStatus: Identifiable, Equatable, Sendable {
    public var id: String { endpoint.id }
    public var endpoint: LocalServiceEndpoint
    public var state: ServiceHealthState
    public var detail: String
    public var checkedAt: Date
}

public struct RemoteEnvironmentInfo: Identifiable, Equatable, Sendable {
    public var id: String
    public var label: String
    public var status: String
    public var isReachable: Bool
}

// MARK: - Safe Drag-and-Drop Staging

public struct StagedDropItem: Identifiable, Equatable, Sendable {
    public var id: String = UUID().uuidString
    public var targetSlot: DockSlot
    public var fileURLs: [URL]
    public var droppedText: String?
    public var promptNote: String
    public var canOpenDirectly: Bool
    public var warningMessage: String?

    public var primaryFilename: String {
        if let first = fileURLs.first {
            return first.lastPathComponent
        }
        return "文字片段"
    }
}

// MARK: - Native Dock Snapshot (Guided Migration)

public struct NativeDockEntry: Identifiable, Codable, Equatable, Sendable {
    public var id: String { "\(index)-\(bundleID)" }
    public var index: Int
    public var label: String
    public var bundleID: String
    public var appPath: String
    public var isAIAgentApp: Bool
}

// MARK: - Size Presets, Animation Speed & App Configuration

public enum RailSizePreset: String, Codable, CaseIterable, Identifiable, Sendable {
    case standard
    case large

    public var id: String { rawValue }
    public var displayName: String {
        switch self {
        case .standard: return "標準 (94pt)"
        case .large: return "大尺寸 (102pt)"
        }
    }

    public var railWidth: CGFloat { self == .standard ? 94 : 102 }
    public var iconBox: CGFloat { self == .standard ? 54 : 60 }
    public var rowHeight: CGFloat { self == .standard ? 76 : 84 }
    public var labelSize: CGFloat { self == .standard ? 11.5 : 12.0 }
    public var outerCornerRadius: CGFloat { self == .standard ? 28 : 30 }
    public var innerCornerRadius: CGFloat { self == .standard ? 18 : 20 }
}

public enum AnimationSpeedPreset: String, Codable, CaseIterable, Identifiable, Sendable {
    case snappy
    case standard
    case gentle

    public var id: String { rawValue }
    public var displayName: String {
        switch self {
        case .snappy: return "俐落"
        case .standard: return "原生標準"
        case .gentle: return "柔和"
        }
    }

    public var durationMultiplier: Double {
        switch self {
        case .snappy: return 0.72
        case .standard: return 1.0
        case .gentle: return 1.35
        }
    }
}

public enum TerminalPreference: String, Codable, CaseIterable, Identifiable, Sendable {
    case terminal = "Terminal"
    case ghostty = "Ghostty"
    case iterm = "iTerm"
    case warp = "Warp"

    public var id: String { rawValue }
}

public struct AgentDockConfig: Codable, Equatable, Sendable {
    public var themeID: String = DockThemeID.nativeLiquidGlass.rawValue
    public var sizePreset: RailSizePreset = .standard
    public var showLabels: Bool = true
    public var enableWaveMagnification: Bool = false
    public var enableHoverNudge: Bool = true
    public var enableLaunchBounce: Bool = true
    public var seamInset: CGFloat = 8
    public var glassScrimScale: Double = 1.0
    public var cornerRadiusDelta: CGFloat = 0
    public var animationSpeed: AnimationSpeedPreset = .standard
    public var preferredDisplayUUID: String? = nil
    public var allowFullScreenOverlay: Bool = false
    public var enableT3Connector: Bool = true
    public var enableLocalSocketServer: Bool = true
    public var disabledHotKeys: [UInt32] = []
    public var preferredTerminal: TerminalPreference = .terminal
    public var slots: [DockSlot] = []
    public var pinnedWork: [PinnedWorkDestination] = []
    public var watchedWorkIDs: [String] = []
    public var customServiceEndpoints: [LocalServiceEndpoint] = []
    public var capturedNativeDockOrder: [NativeDockEntry] = []
    public var hasCompletedInitialDiscovery: Bool = false

    public init() {}

    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        themeID = try c.decodeIfPresent(String.self, forKey: .themeID) ?? DockThemeID.nativeLiquidGlass.rawValue
        sizePreset = try c.decodeIfPresent(RailSizePreset.self, forKey: .sizePreset) ?? .standard
        showLabels = try c.decodeIfPresent(Bool.self, forKey: .showLabels) ?? true
        enableWaveMagnification = try c.decodeIfPresent(Bool.self, forKey: .enableWaveMagnification) ?? false
        enableHoverNudge = try c.decodeIfPresent(Bool.self, forKey: .enableHoverNudge) ?? true
        enableLaunchBounce = try c.decodeIfPresent(Bool.self, forKey: .enableLaunchBounce) ?? true
        seamInset = try c.decodeIfPresent(CGFloat.self, forKey: .seamInset) ?? 8
        glassScrimScale = try c.decodeIfPresent(Double.self, forKey: .glassScrimScale) ?? 1.0
        cornerRadiusDelta = try c.decodeIfPresent(CGFloat.self, forKey: .cornerRadiusDelta) ?? 0
        animationSpeed = try c.decodeIfPresent(AnimationSpeedPreset.self, forKey: .animationSpeed) ?? .standard
        preferredDisplayUUID = try c.decodeIfPresent(String.self, forKey: .preferredDisplayUUID)
        allowFullScreenOverlay = try c.decodeIfPresent(Bool.self, forKey: .allowFullScreenOverlay) ?? false
        enableT3Connector = try c.decodeIfPresent(Bool.self, forKey: .enableT3Connector) ?? true
        enableLocalSocketServer = try c.decodeIfPresent(Bool.self, forKey: .enableLocalSocketServer) ?? true
        disabledHotKeys = try c.decodeIfPresent([UInt32].self, forKey: .disabledHotKeys) ?? []
        preferredTerminal = try c.decodeIfPresent(TerminalPreference.self, forKey: .preferredTerminal) ?? .terminal
        slots = try c.decodeIfPresent([DockSlot].self, forKey: .slots) ?? []
        pinnedWork = try c.decodeIfPresent([PinnedWorkDestination].self, forKey: .pinnedWork) ?? []
        watchedWorkIDs = try c.decodeIfPresent([String].self, forKey: .watchedWorkIDs) ?? []
        customServiceEndpoints = try c.decodeIfPresent([LocalServiceEndpoint].self, forKey: .customServiceEndpoints) ?? []
        capturedNativeDockOrder = try c.decodeIfPresent([NativeDockEntry].self, forKey: .capturedNativeDockOrder) ?? []
        hasCompletedInitialDiscovery = try c.decodeIfPresent(Bool.self, forKey: .hasCompletedInitialDiscovery) ?? false
    }
}

// MARK: - Active Drawer State

public enum ActiveDrawer: Equatable {
    case none
    case inbox
    case resume(slotID: String)
    case dropStaging
    case more
    case quickPalette
}
