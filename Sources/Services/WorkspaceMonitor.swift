import AppKit
import Combine

@MainActor
public final class WorkspaceMonitor {
    public var onChange: ((_ runningBundleIDs: Set<String>, _ frontmostBundleID: String?) -> Void)?

    private var observers: [NSObjectProtocol] = []

    public init() {}

    public func start() {
        stop()
        let nc = NSWorkspace.shared.notificationCenter
        let names: [NSNotification.Name] = [
            NSWorkspace.didLaunchApplicationNotification,
            NSWorkspace.didTerminateApplicationNotification,
            NSWorkspace.didActivateApplicationNotification,
            NSWorkspace.didHideApplicationNotification,
            NSWorkspace.didUnhideApplicationNotification
        ]
        for name in names {
            let obs = nc.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
                Task { @MainActor in
                    self?.emitSnapshot()
                }
            }
            observers.append(obs)
        }
        emitSnapshot()
    }

    public func stop() {
        let nc = NSWorkspace.shared.notificationCenter
        for obs in observers {
            nc.removeObserver(obs)
        }
        observers.removeAll()
    }

    public func emitSnapshot() {
        let running = Set(
            NSWorkspace.shared.runningApplications
                .filter { $0.activationPolicy == .regular || $0.activationPolicy == .accessory }
                .compactMap(\.bundleIdentifier)
        )
        let front = NSWorkspace.shared.frontmostApplication?.bundleIdentifier
        onChange?(running, front)
    }
}
