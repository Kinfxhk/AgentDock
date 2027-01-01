import Carbon.HIToolbox
import Foundation

public enum DockHotKeyAction: UInt32, CaseIterable, Sendable {
    case jumpInbox = 1       // ⌃⇧⌘J
    case quickPalette = 2    // ⌃⇧⌘K
    case giveWay = 3         // ⌃⇧⌘L
    case fitWindow = 4       // ⌃⇧⌘F

    public var keyCode: UInt32 {
        switch self {
        case .jumpInbox: return UInt32(kVK_ANSI_J)
        case .quickPalette: return UInt32(kVK_ANSI_K)
        case .giveWay: return UInt32(kVK_ANSI_L)
        case .fitWindow: return UInt32(kVK_ANSI_F)
        }
    }

    public var modifiers: UInt32 {
        UInt32(cmdKey | shiftKey | controlKey)
    }

    public var shortcutLabel: String {
        switch self {
        case .jumpInbox: return "⌃⇧⌘J"
        case .quickPalette: return "⌃⇧⌘K"
        case .giveWay: return "⌃⇧⌘L"
        case .fitWindow: return "⌃⇧⌘F"
        }
    }

    public var title: String {
        switch self {
        case .jumpInbox: return "工作匣 / 跳去下一個待處理"
        case .quickPalette: return "快速搜尋面板"
        case .giveWay: return "暫時讓位 5 秒"
        case .fitWindow: return "貼齊側欄（並支援還原）"
        }
    }
}

@MainActor
public final class GlobalHotKeyManager {
    public static let shared = GlobalHotKeyManager()

    private var eventHandlerRef: EventHandlerRef?
    private var hotKeyRefs: [DockHotKeyAction: EventHotKeyRef] = [:]
    public private(set) var registrationErrors: [DockHotKeyAction: OSStatus] = [:]
    public var onAction: ((DockHotKeyAction) -> Void)?

    private let signature: OSType = 0x4147444B // 'AGDK'

    private init() {}

    public func registerDefaults(disabledActions: Set<DockHotKeyAction> = []) {
        unregisterAll()
        installHandlerIfNeeded()

        for action in DockHotKeyAction.allCases {
            if disabledActions.contains(action) { continue }
            var ref: EventHotKeyRef?
            let hotKeyID = EventHotKeyID(signature: signature, id: action.rawValue)
            let status = RegisterEventHotKey(
                action.keyCode,
                action.modifiers,
                hotKeyID,
                GetApplicationEventTarget(),
                0,
                &ref
            )
            if status == noErr, let ref {
                hotKeyRefs[action] = ref
            } else {
                registrationErrors[action] = status
            }
        }
    }

    public func unregisterAll() {
        for (_, ref) in hotKeyRefs {
            UnregisterEventHotKey(ref)
        }
        hotKeyRefs.removeAll()
        registrationErrors.removeAll()
    }

    private func installHandlerIfNeeded() {
        guard eventHandlerRef == nil else { return }
        var eventType = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        let selfPtr = Unmanaged.passUnretained(self).toOpaque()
        let status = InstallEventHandler(
            GetApplicationEventTarget(),
            { _, event, userData -> OSStatus in
                guard let event, let userData else { return OSStatus(eventNotHandledErr) }
                var hotKeyID = EventHotKeyID()
                let err = GetEventParameter(
                    event,
                    EventParamName(kEventParamDirectObject),
                    EventParamType(typeEventHotKeyID),
                    nil,
                    MemoryLayout<EventHotKeyID>.size,
                    nil,
                    &hotKeyID
                )
                guard err == noErr else { return err }
                let manager = Unmanaged<GlobalHotKeyManager>.fromOpaque(userData).takeUnretainedValue()
                if let action = DockHotKeyAction(rawValue: hotKeyID.id) {
                    Task { @MainActor in
                        manager.onAction?(action)
                    }
                }
                return noErr
            },
            1,
            &eventType,
            selfPtr,
            &eventHandlerRef
        )
        if status != noErr {
            eventHandlerRef = nil
        }
    }
}
