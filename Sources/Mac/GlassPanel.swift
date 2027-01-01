import AppKit
import SwiftUI

/// Borderless, non-activating floating panel for the permanent Left Rail.
/// Uses native macOS 26/27 `NSGlassEffectView` as its root surface for authentic Liquid Glass.
@MainActor
public final class RailGlassPanel: NSPanel {
    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        self.isFloatingPanel = true
        self.level = .floating
        self.hidesOnDeactivate = false
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false // NSGlassEffectView renders native Liquid Glass shadow & refraction
        self.isMovableByWindowBackground = false
        self.titleVisibility = .hidden
        self.titlebarAppearsTransparent = true
        self.acceptsMouseMovedEvents = true
        self.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle, .transient]
    }

    public override var canBecomeKey: Bool { false }
    public override var canBecomeMain: Bool { false }
}

/// Key-capable Liquid Glass floating panel for Drawers, Quick Palette, and Drag-and-Drop Staging.
/// Separate from the non-activating rail so normal clicks never steal editor focus, while drawers accept typing & 1-9 shortcuts.
@MainActor
public final class DrawerGlassPanel: NSPanel {
    public var onEscape: (() -> Void)?

    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        self.isFloatingPanel = true
        self.level = .floating
        self.hidesOnDeactivate = false
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.isMovableByWindowBackground = false
        self.titleVisibility = .hidden
        self.titlebarAppearsTransparent = true
        self.becomesKeyOnlyIfNeeded = false
        self.collectionBehavior = [.canJoinAllSpaces, .ignoresCycle, .transient]
    }

    public override var canBecomeKey: Bool { true }
    public override var canBecomeMain: Bool { false }

    public override func cancelOperation(_ sender: Any?) {
        onEscape?()
    }
}

/// Root NSView container pairing macOS 26/27 `NSGlassEffectView` with a SwiftUI `NSHostingView`.
@MainActor
public final class GlassHostContainerView<Content: View>: NSView {
    private let glassView: NSGlassEffectView
    private let hostingView: NSHostingView<Content>
    private var currentCornerRadius: CGFloat

    public init(rootView: Content, cornerRadius: CGFloat, palette: DockThemePalette, interactive: Bool = true) {
        self.currentCornerRadius = cornerRadius
        self.glassView = NSGlassEffectView()
        self.hostingView = NSHostingView(rootView: rootView)
        super.init(frame: .zero)

        self.wantsLayer = true
        self.layer?.backgroundColor = NSColor.clear.cgColor

        glassView.translatesAutoresizingMaskIntoConstraints = false
        hostingView.translatesAutoresizingMaskIntoConstraints = false
        hostingView.wantsLayer = true
        hostingView.layer?.backgroundColor = NSColor.clear.cgColor

        glassView.contentView = hostingView
        addSubview(glassView)

        NSLayoutConstraint.activate([
            glassView.leadingAnchor.constraint(equalTo: leadingAnchor),
            glassView.trailingAnchor.constraint(equalTo: trailingAnchor),
            glassView.topAnchor.constraint(equalTo: topAnchor),
            glassView.bottomAnchor.constraint(equalTo: bottomAnchor),
        ])

        apply(palette: palette, cornerRadius: cornerRadius, interactive: interactive)
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    public func updateRootView(_ rootView: Content) {
        hostingView.rootView = rootView
    }

    public func apply(palette: DockThemePalette, cornerRadius: CGFloat, interactive: Bool = true) {
        self.currentCornerRadius = cornerRadius
        let reduceTransparency = NSWorkspace.shared.accessibilityDisplayShouldReduceTransparency

        self.wantsLayer = true
        self.layer?.cornerRadius = cornerRadius
        self.layer?.cornerCurve = .continuous
        self.layer?.masksToBounds = true

        glassView.cornerRadius = cornerRadius
        glassView.style = palette.glassStyle
        glassView.appearance = palette.nsAppearance

        hostingView.wantsLayer = true
        hostingView.layer?.cornerRadius = cornerRadius
        hostingView.layer?.cornerCurve = .continuous
        hostingView.layer?.masksToBounds = true

        if reduceTransparency {
            glassView.tintColor = NSColor(palette.opaqueFallback)
        } else {
            glassView.tintColor = palette.glassTintNSColor
        }

        if #available(macOS 27.0, *) {
            glassView.effectIsInteractive = interactive && !reduceTransparency
        }
    }
}
