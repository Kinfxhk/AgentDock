import AppKit

@MainActor
public final class AppIconCache {
    public static let shared = AppIconCache()
    private var cache: [String: NSImage] = [:]

    private init() {}

    public func icon(for slot: DockSlot) -> NSImage? {
        if let appPath = slot.destination.appPath, FileManager.default.fileExists(atPath: appPath) {
            return icon(forPath: appPath)
        }
        if let bid = slot.destination.bundleIdentifier,
           let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid) {
            return icon(forPath: url.path)
        }
        return nil
    }

    public func icon(forBundleID bundleID: String) -> NSImage? {
        if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) {
            return icon(forPath: url.path)
        }
        return nil
    }

    public func icon(forPath path: String) -> NSImage {
        if let existing = cache[path] {
            return existing
        }
        let sharedIcon = NSWorkspace.shared.icon(forFile: path)
        // Always copy before mutating size so we never alter NSWorkspace's shared image instance
        let copy = (sharedIcon.copy() as? NSImage) ?? sharedIcon
        copy.size = NSSize(width: 128, height: 128)
        cache[path] = copy
        return copy
    }

    public func clear() {
        cache.removeAll()
    }
}
