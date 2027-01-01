import AppKit
import SwiftUI

public enum DockThemeID: String, Codable, CaseIterable, Identifiable, Sendable {
    case nativeLiquidGlass = "native_glass"
    case obsidianGold = "obsidian_gold"
    case graphiteIce = "graphite_ice"
    case midnightVolt = "midnight_volt"
    case warmPaper = "warm_paper"

    public var id: String { rawValue }

    public var displayName: String {
        switch self {
        case .nativeLiquidGlass: return "原生液態玻璃"
        case .obsidianGold: return "曜石金 Obsidian"
        case .graphiteIce: return "冷鉛藍 Graphite"
        case .midnightVolt: return "深夜青檸 Volt"
        case .warmPaper: return "暖紙白 Paper"
        }
    }

    public var shortTag: String {
        switch self {
        case .nativeLiquidGlass: return "Native"
        case .obsidianGold: return "Obsidian"
        case .graphiteIce: return "Ice"
        case .midnightVolt: return "Volt"
        case .warmPaper: return "Paper"
        }
    }

    public var palette: DockThemePalette {
        switch self {
        case .nativeLiquidGlass:
            return DockThemePalette(
                id: self,
                usesSystemAppearance: true,
                prefersDarkAppearance: false,
                glassTintNSColor: nil,
                glassStyle: .regular,
                contentScrimOpacity: 0.0,
                scrimHex: nil,
                opaqueFallbackHex: "#1C1F26",
                primaryTextHex: "#FFFFFF",
                secondaryTextHex: "#D8E0EB",
                tertiaryTextHex: "#B0BAC9",
                focusHex: "#4DA3FF",
                focusInkHex: "#FFFFFF",
                attentionHex: "#FF9F0A",
                successHex: "#30D158",
                failureHex: "#FF453A",
                runningDotHex: "#FFFFFF",
                hairlineHex: "#FFFFFF",
                hairlineOpacity: 0.24
            )

        case .obsidianGold:
            return DockThemePalette(
                id: self,
                usesSystemAppearance: false,
                prefersDarkAppearance: true,
                glassTintNSColor: NSColor(srgbRed: 0.055, green: 0.070, blue: 0.095, alpha: 0.58),
                glassStyle: .regular,
                contentScrimOpacity: 0.34,
                scrimHex: "#0D1117",
                opaqueFallbackHex: "#10141A",
                primaryTextHex: "#F2F4F7",
                secondaryTextHex: "#A7B0BC",
                tertiaryTextHex: "#7E8898",
                focusHex: "#F6B93B",
                focusInkHex: "#1A1200",
                attentionHex: "#F2A24A",
                successHex: "#36D896",
                failureHex: "#FF6F6F",
                runningDotHex: "#E3E7EE",
                hairlineHex: "#FFFFFF",
                hairlineOpacity: 0.16
            )

        case .graphiteIce:
            return DockThemePalette(
                id: self,
                usesSystemAppearance: false,
                prefersDarkAppearance: true,
                glassTintNSColor: NSColor(srgbRed: 0.055, green: 0.088, blue: 0.130, alpha: 0.56),
                glassStyle: .regular,
                contentScrimOpacity: 0.32,
                scrimHex: "#0E1621",
                opaqueFallbackHex: "#121B28",
                primaryTextHex: "#F2F6FB",
                secondaryTextHex: "#A9B8CB",
                tertiaryTextHex: "#7E90A8",
                focusHex: "#6FC9FF",
                focusInkHex: "#061522",
                attentionHex: "#F4AE52",
                successHex: "#36D896",
                failureHex: "#FF7272",
                runningDotHex: "#DCE8F7",
                hairlineHex: "#CFE6FF",
                hairlineOpacity: 0.18
            )

        case .midnightVolt:
            return DockThemePalette(
                id: self,
                usesSystemAppearance: false,
                prefersDarkAppearance: true,
                glassTintNSColor: NSColor(srgbRed: 0.060, green: 0.072, blue: 0.072, alpha: 0.60),
                glassStyle: .regular,
                contentScrimOpacity: 0.35,
                scrimHex: "#0E1213",
                opaqueFallbackHex: "#131719",
                primaryTextHex: "#F3F6F4",
                secondaryTextHex: "#A6B2AD",
                tertiaryTextHex: "#7C8A84",
                focusHex: "#C9F24B",
                focusInkHex: "#131B00",
                attentionHex: "#F2A24A",
                successHex: "#36D896",
                failureHex: "#FF6F6F",
                runningDotHex: "#E6EFEA",
                hairlineHex: "#FFFFFF",
                hairlineOpacity: 0.15
            )

        case .warmPaper:
            return DockThemePalette(
                id: self,
                usesSystemAppearance: false,
                prefersDarkAppearance: false,
                glassTintNSColor: NSColor(srgbRed: 0.968, green: 0.953, blue: 0.922, alpha: 0.64),
                glassStyle: .regular,
                contentScrimOpacity: 0.42,
                scrimHex: "#F7F3EB",
                opaqueFallbackHex: "#F4EFE6",
                primaryTextHex: "#25221E",
                secondaryTextHex: "#57524A",
                tertiaryTextHex: "#7A7369",
                focusHex: "#805300",
                focusInkHex: "#FFFFFF",
                attentionHex: "#994B05",
                successHex: "#116348",
                failureHex: "#AD2D3B",
                runningDotHex: "#3C3832",
                hairlineHex: "#25221E",
                hairlineOpacity: 0.14
            )
        }
    }
}

public struct DockThemePalette {
    public let id: DockThemeID
    public let usesSystemAppearance: Bool
    public let prefersDarkAppearance: Bool
    public let glassTintNSColor: NSColor?
    public let glassStyle: NSGlassEffectView.Style
    public let contentScrimOpacity: Double
    public let scrimHex: String?
    public let opaqueFallbackHex: String
    public let primaryTextHex: String
    public let secondaryTextHex: String
    public let tertiaryTextHex: String
    public let focusHex: String
    public let focusInkHex: String
    public let attentionHex: String
    public let successHex: String
    public let failureHex: String
    public let runningDotHex: String
    public let hairlineHex: String
    public let hairlineOpacity: Double

    public var primaryText: Color {
        usesSystemAppearance ? Color.primary : Color(hex: primaryTextHex)
    }
    public var secondaryText: Color {
        usesSystemAppearance ? Color.secondary : Color(hex: secondaryTextHex)
    }
    public var tertiaryText: Color {
        usesSystemAppearance ? Color.secondary.opacity(0.75) : Color(hex: tertiaryTextHex)
    }
    public var focus: Color { Color(hex: focusHex) }
    public var focusInk: Color { Color(hex: focusInkHex) }
    public var attention: Color { Color(hex: attentionHex) }
    public var success: Color { Color(hex: successHex) }
    public var failure: Color { Color(hex: failureHex) }
    public var runningDot: Color {
        usesSystemAppearance ? Color.primary.opacity(0.78) : Color(hex: runningDotHex)
    }
    public var hairline: Color {
        usesSystemAppearance ? Color.primary.opacity(0.16) : Color(hex: hairlineHex).opacity(hairlineOpacity)
    }
    public var subSurface: Color {
        if usesSystemAppearance {
            return Color.primary.opacity(0.075)
        }
        return prefersDarkAppearance ? Color.white.opacity(0.065) : Color.black.opacity(0.05)
    }
    public var hoverSurface: Color {
        if usesSystemAppearance {
            return Color.primary.opacity(0.11)
        }
        return prefersDarkAppearance ? Color.white.opacity(0.105) : Color.black.opacity(0.08)
    }
    public var scrimColor: Color {
        guard let hex = scrimHex else { return .clear }
        return Color(hex: hex).opacity(contentScrimOpacity)
    }
    public var opaqueFallback: Color {
        usesSystemAppearance ? Color(nsColor: .windowBackgroundColor) : Color(hex: opaqueFallbackHex)
    }
    public var badgeCutoutColor: Color {
        usesSystemAppearance ? Color(nsColor: .windowBackgroundColor) : Color(hex: opaqueFallbackHex)
    }

    public var nsAppearance: NSAppearance? {
        if usesSystemAppearance { return nil }
        return NSAppearance(named: prefersDarkAppearance ? .darkAqua : .aqua)
    }
}

public extension Color {
    init(hex: String) {
        let cleaned = hex.trimmingCharacters(in: CharacterSet.alphanumerics.inverted)
        var int: UInt64 = 0
        Scanner(string: cleaned).scanHexInt64(&int)
        let r = Double((int >> 16) & 0xFF) / 255.0
        let g = Double((int >> 8) & 0xFF) / 255.0
        let b = Double(int & 0xFF) / 255.0
        self.init(.sRGB, red: r, green: g, blue: b, opacity: 1.0)
    }
}
