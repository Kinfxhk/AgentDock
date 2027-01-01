import AppKit
import ApplicationServices

/// Optional Accessibility-powered one-shot "Fit Beside Rail" (`貼齊側欄`) with safe single-window Undo.
/// Never auto-resizes windows continuously; only runs when explicitly invoked by the user.
@MainActor
public final class WindowFitController {
    public static let shared = WindowFitController()

    private struct SavedWindowFrame {
        let pid: pid_t
        let windowElement: AXUIElement
        let previousPosition: CGPoint
        let previousSize: CGSize
    }

    private var lastSaved: SavedWindowFrame?

    private init() {}

    public var isAccessibilityGranted: Bool {
        AXIsProcessTrusted()
    }

    public var canUndo: Bool {
        lastSaved != nil
    }

    @discardableResult
    public func requestAccessibilityPermissionIfNeeded() -> Bool {
        if AXIsProcessTrusted() { return true }
        let options: NSDictionary = ["AXTrustedCheckOptionPrompt": true]
        return AXIsProcessTrustedWithOptions(options)
    }

    /// Fits the current frontmost regular application's focused window cleanly beside the left rail.
    public func fitFrontmostWindow(besideRailOn railScreen: NSScreen, fitMargin: CGFloat) -> String {
        guard requestAccessibilityPermissionIfNeeded() else {
            return "請喺「系統設定 → 隱私權與安全性 → 輔助使用」授權 AgentDock 後再試。"
        }
        guard let frontApp = NSWorkspace.shared.frontmostApplication,
              frontApp.bundleIdentifier != Bundle.main.bundleIdentifier else {
            return "請先切換去你想調整嘅工作視窗。"
        }

        let appElement = AXUIElementCreateApplication(frontApp.processIdentifier)
        var focusedWindowRef: CFTypeRef?
        let winErr = AXUIElementCopyAttributeValue(appElement, kAXFocusedWindowAttribute as CFString, &focusedWindowRef)
        guard winErr == .success,
              let ref = focusedWindowRef,
              CFGetTypeID(ref) == AXUIElementGetTypeID() else {
            return "未能讀取 \(frontApp.localizedName ?? "該 App") 嘅目前視窗。"
        }
        let windowElement = unsafeDowncast(ref, to: AXUIElement.self)

        var posRef: CFTypeRef?
        var sizeRef: CFTypeRef?
        guard AXUIElementCopyAttributeValue(windowElement, kAXPositionAttribute as CFString, &posRef) == .success,
              AXUIElementCopyAttributeValue(windowElement, kAXSizeAttribute as CFString, &sizeRef) == .success,
              let pRef = posRef, CFGetTypeID(pRef) == AXValueGetTypeID(),
              let sRef = sizeRef, CFGetTypeID(sRef) == AXValueGetTypeID() else {
            return "該視窗唔支援讀取位置與尺寸。"
        }

        let axPosVal = unsafeDowncast(pRef, to: AXValue.self)
        let axSizeVal = unsafeDowncast(sRef, to: AXValue.self)
        var oldPos = CGPoint.zero
        var oldSize = CGSize.zero
        guard AXValueGetValue(axPosVal, .cgPoint, &oldPos),
              AXValueGetValue(axSizeVal, .cgSize, &oldSize) else {
            return "無法解析視窗幾何座標。"
        }

        // Primary display (origin 0,0) defines Quartz top-left Y origin for all screens
        let primaryScreen = NSScreen.screens.first(where: { $0.frame.origin == .zero }) ?? NSScreen.screens.first ?? railScreen
        let primaryHeight = primaryScreen.frame.height

        // Ensure the focused window is actually on the rail's screen before moving it
        let winMidAppKitX = oldPos.x + oldSize.width / 2.0
        let winMidAppKitY = primaryHeight - (oldPos.y + oldSize.height / 2.0)
        let winMidPoint = NSPoint(x: winMidAppKitX, y: winMidAppKitY)
        if !railScreen.frame.contains(winMidPoint) {
            return "目前視窗唔喺側欄所在嘅螢幕上，已跳過調整。"
        }

        let vis = railScreen.visibleFrame
        let targetX = vis.minX + fitMargin
        let targetY = primaryHeight - vis.maxY + 6
        let targetWidth = max(600, vis.width - fitMargin - 8)
        let targetHeight = max(480, vis.height - 12)

        lastSaved = SavedWindowFrame(
            pid: frontApp.processIdentifier,
            windowElement: windowElement,
            previousPosition: oldPos,
            previousSize: oldSize
        )

        var newPos = CGPoint(x: targetX, y: targetY)
        var newSize = CGSize(width: targetWidth, height: targetHeight)
        if let axPos = AXValueCreate(.cgPoint, &newPos) {
            AXUIElementSetAttributeValue(windowElement, kAXPositionAttribute as CFString, axPos)
        }
        if let axSize = AXValueCreate(.cgSize, &newSize) {
            AXUIElementSetAttributeValue(windowElement, kAXSizeAttribute as CFString, axSize)
        }

        return "已將 \(frontApp.localizedName ?? "視窗") 貼齊側欄（可用寬度 \(Int(targetWidth))pt）"
    }

    public func undoLastFit() -> String {
        guard let saved = lastSaved else {
            return "暫時無可還原嘅視窗位置。"
        }
        var pos = saved.previousPosition
        var size = saved.previousSize
        if let axPos = AXValueCreate(.cgPoint, &pos) {
            AXUIElementSetAttributeValue(saved.windowElement, kAXPositionAttribute as CFString, axPos)
        }
        if let axSize = AXValueCreate(.cgSize, &size) {
            AXUIElementSetAttributeValue(saved.windowElement, kAXSizeAttribute as CFString, axSize)
        }
        lastSaved = nil
        return "已還原視窗原本位置與大小。"
    }
}
