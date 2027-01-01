import AppKit
import SwiftUI
import UniformTypeIdentifiers

public struct RailView: View {
    @Bindable var viewModel: DockViewModel

    @State private var hoveredIndex: Int?
    @State private var hoverTargetSlotID: String?
    @State private var dropTargetedSlotID: String?
    @State private var renameSlotTarget: DockSlot?

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }
    private var preset: RailSizePreset { viewModel.sizePreset }

    private var orderedRailSlots: [DockSlot] {
        viewModel.railAgentSlots + viewModel.railStudioSlots + viewModel.railCustomSlots
    }

    public var body: some View {
        ZStack {
            // Optional smoked/paper contrast scrim inside NSGlassEffectView
            // (0 opacity in Native Liquid Glass so macOS 27 glass shines purely!)
            // Native NSGlassEffectView already renders Apple's concentric specular edge rim.
            RoundedRectangle(cornerRadius: viewModel.effectiveOuterCornerRadius, style: .continuous)
                .fill(viewModel.effectiveScrimColor)

            VStack(spacing: 0) {
                // Top Zone: Attention Inbox Capsule
                inboxCapsule
                    .padding(.top, 10)

                railSeparator

                // Scroll-safe middle slot stack (zero clipping on compact laptop screens)
                ScrollView(.vertical, showsIndicators: false) {
                    VStack(spacing: 0) {
                        // Group 1: AI Agents & IDEs
                        ForEach(Array(viewModel.railAgentSlots.enumerated()), id: \.element.id) { idx, slot in
                            slotTile(slot, globalIndex: idx, totalCount: max(orderedRailSlots.count, 1))
                        }

                        // Group 2: Studio & Prompt Tools
                        if !viewModel.railStudioSlots.isEmpty {
                            if !viewModel.railAgentSlots.isEmpty {
                                railSeparator
                            }
                            let offset = viewModel.railAgentSlots.count
                            ForEach(Array(viewModel.railStudioSlots.enumerated()), id: \.element.id) { idx, slot in
                                slotTile(slot, globalIndex: offset + idx, totalCount: max(orderedRailSlots.count, 1))
                            }
                        }

                        // Group 3: Promoted CLI / Web / Custom Tools
                        if !viewModel.railCustomSlots.isEmpty {
                            if !viewModel.railAgentSlots.isEmpty || !viewModel.railStudioSlots.isEmpty {
                                railSeparator
                            }
                            let offset = viewModel.railAgentSlots.count + viewModel.railStudioSlots.count
                            ForEach(Array(viewModel.railCustomSlots.enumerated()), id: \.element.id) { idx, slot in
                                slotTile(slot, globalIndex: offset + idx, totalCount: max(orderedRailSlots.count, 1))
                            }
                        }
                    }
                    .frame(maxWidth: .infinity)
                }

                railSeparator

                // Bottom Zone: More Tools & Engine Room
                moreCapsule
                    .padding(.bottom, 10)
            }
        }
        .frame(width: preset.railWidth)
        .frame(maxHeight: .infinity)
        .clipShape(RoundedRectangle(cornerRadius: viewModel.effectiveOuterCornerRadius, style: .continuous))
        .onHover { inside in
            if !inside {
                withAnimation(.spring(response: 0.24, dampingFraction: 0.85)) {
                    hoveredIndex = nil
                    hoverTargetSlotID = nil
                }
            }
        }
    }

    // MARK: - Top Inbox Capsule

    private var inboxCapsule: some View {
        let count = viewModel.attentionCount
        let isOpen = viewModel.activeDrawer == .inbox
        let isHovered = hoverTargetSlotID == "__inbox__"

        return Button {
            viewModel.toggleDrawer(.inbox, anchorNormalizedY: 0.08)
        } label: {
            VStack(spacing: 3) {
                HStack(spacing: 4) {
                    Image(systemName: count > 0 ? "tray.full.fill" : "tray")
                        .font(.system(size: 16, weight: .semibold))
                    if count > 0 {
                        Text("\(count)")
                            .font(.system(size: 16, weight: .bold, design: .monospaced))
                            .monospacedDigit()
                    }
                }
                Text(count > 0 ? "待處理" : "工作匣")
                    .font(.system(size: 10.5, weight: .semibold))
                    .lineLimit(1)
            }
            .foregroundStyle(count > 0 ? palette.attention : (isOpen ? palette.focus : palette.primaryText))
            .frame(width: preset.railWidth - 14, height: 56)
            .background(
                RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous)
                    .fill(
                        isOpen
                            ? (count > 0 ? palette.attention.opacity(0.18) : palette.focus.opacity(0.16))
                            : (isHovered ? palette.hoverSurface : Color.clear)
                    )
            )
            .contentShape(RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous))
        }
        .buttonStyle(DockTactileButtonStyle())
        .onHover { hovering in
            withAnimation(.easeOut(duration: 0.14)) {
                hoverTargetSlotID = hovering ? "__inbox__" : (hoverTargetSlotID == "__inbox__" ? nil : hoverTargetSlotID)
            }
        }
        .help("工作匣 / 待處理（⌃⇧⌘J）")
    }

    // MARK: - Bottom More Capsule

    private var moreCapsule: some View {
        let isOpen = viewModel.activeDrawer == .more
        let isHovered = hoverTargetSlotID == "__more__"

        return Button {
            viewModel.toggleDrawer(.more, anchorNormalizedY: 0.92)
        } label: {
            VStack(spacing: 3) {
                Image(systemName: "square.grid.2x2")
                    .font(.system(size: 16, weight: .semibold))
                Text("更多")
                    .font(.system(size: 10.5, weight: .semibold))
                    .lineLimit(1)
            }
            .foregroundStyle(isOpen ? palette.focus : palette.primaryText)
            .frame(width: preset.railWidth - 14, height: 54)
            .background(
                RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous)
                    .fill(
                        isOpen
                            ? palette.focus.opacity(0.16)
                            : (isHovered ? palette.hoverSurface : Color.clear)
                    )
            )
            .contentShape(RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous))
        }
        .buttonStyle(DockTactileButtonStyle())
        .onHover { hovering in
            withAnimation(.easeOut(duration: 0.14)) {
                hoverTargetSlotID = hovering ? "__more__" : (hoverTargetSlotID == "__more__" ? nil : hoverTargetSlotID)
            }
        }
        .help("更多工具、CLI 專家、本機服務與設定（⌃⇧⌘K 快速搜尋）")
    }

    // MARK: - Rail Slot Tile

    private func slotTile(_ slot: DockSlot, globalIndex: Int, totalCount: Int) -> some View {
        let isRunning = viewModel.isRunning(slot)
        let isFocused = viewModel.isForeground(slot)
        let needsAttention = viewModel.hasAttention(for: slot)
        let hasError = viewModel.hasError(for: slot)
        let isHovered = hoverTargetSlotID == slot.id
        let isDropTargeted = dropTargetedSlotID == slot.id
        let isBouncing = viewModel.bouncingSlotID == slot.id
        let isResumeOpen = viewModel.activeDrawer == .resume(slotID: slot.id)

        let normY = CGFloat(globalIndex + 1) / CGFloat(totalCount + 2)
        let waveScale = magnificationScale(for: globalIndex)
        let hoverNudgeX: CGFloat = (isHovered && viewModel.config.enableHoverNudge && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion) ? 2.5 : 0

        return Button {
            viewModel.handleSlotPrimaryClick(slot, anchorNormalizedY: normY)
        } label: {
            ZStack {
                // Slot background highlight (concentric continuous rounded rect)
                RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous)
                    .fill(
                        isDropTargeted
                            ? palette.focus.opacity(0.24)
                            : (isFocused
                                ? palette.focus.opacity(0.15)
                                : ((isHovered || isResumeOpen) ? palette.hoverSurface : Color.clear))
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous)
                            .strokeBorder(
                                isDropTargeted ? palette.focus : Color.clear,
                                lineWidth: 1.5
                            )
                    )

                // Left Edge Running Dot OR Warm Focus Vertical Bar
                HStack {
                    if isFocused {
                        Capsule()
                            .fill(palette.focus)
                            .frame(width: 3, height: 16)
                            .padding(.leading, 3)
                    } else if isRunning {
                        Circle()
                            .fill(palette.runningDot.opacity(0.85))
                            .frame(width: 4.5, height: 4.5)
                            .padding(.leading, 3)
                    }
                    Spacer()
                }

                // Icon + Optional Crisp Label
                VStack(spacing: viewModel.config.showLabels ? 2 : 0) {
                    slotArtwork(slot)
                        .frame(width: preset.iconBox, height: preset.iconBox)
                        .scaleEffect(waveScale)
                        .offset(x: hoverNudgeX, y: isBouncing ? -6 : 0)
                        .animation(
                            isBouncing
                                ? .interpolatingSpring(stiffness: 320, damping: 10).repeatCount(2, autoreverses: true)
                                : .spring(response: 0.24, dampingFraction: 0.8),
                            value: isBouncing
                        )
                        .animation(.spring(response: 0.22, dampingFraction: 0.82), value: waveScale)
                        .animation(.spring(response: 0.20, dampingFraction: 0.84), value: hoverNudgeX)

                    if viewModel.config.showLabels {
                        Text(slot.displayLabel)
                            .font(.system(size: preset.labelSize, weight: isFocused ? .semibold : .medium))
                            .foregroundStyle(isFocused ? palette.focus : palette.primaryText)
                            .lineLimit(1)
                            .truncationMode(.tail)
                            .padding(.horizontal, 4)
                    }
                }

                // Upper-Right Confirmed Human Attention Diamond (Amber) OR Confirmed Error Badge (Red)
                if needsAttention || hasError {
                    VStack {
                        HStack {
                            Spacer()
                            if hasError {
                                Circle()
                                    .fill(palette.failure)
                                    .frame(width: 10, height: 10)
                                    .overlay(
                                        Circle().stroke(palette.badgeCutoutColor, lineWidth: 2)
                                    )
                                    .padding(.top, 7)
                                    .padding(.trailing, 8)
                            } else {
                                RoundedRectangle(cornerRadius: 2.5, style: .continuous)
                                    .fill(palette.attention)
                                    .frame(width: 9, height: 9)
                                    .rotationEffect(.degrees(45))
                                    .overlay(
                                        RoundedRectangle(cornerRadius: 2.5, style: .continuous)
                                            .stroke(palette.badgeCutoutColor, lineWidth: 1.8)
                                            .rotationEffect(.degrees(45))
                                    )
                                    .padding(.top, 8)
                                    .padding(.trailing, 9)
                            }
                        }
                        Spacer()
                    }
                }
            }
            .frame(width: preset.railWidth - 12, height: preset.rowHeight - 2)
            .contentShape(RoundedRectangle(cornerRadius: viewModel.effectiveInnerCornerRadius, style: .continuous))
        }
        .buttonStyle(DockTactileButtonStyle())
        .frame(height: preset.rowHeight)
        .onHover { hovering in
            withAnimation(.spring(response: 0.22, dampingFraction: 0.82)) {
                if hovering {
                    hoveredIndex = globalIndex
                    hoverTargetSlotID = slot.id
                } else if hoverTargetSlotID == slot.id {
                    hoverTargetSlotID = nil
                }
            }
        }
        .onDrop(of: [.fileURL, .utf8PlainText], isTargeted: Binding(
            get: { dropTargetedSlotID == slot.id },
            set: { targeted in
                withAnimation(.easeOut(duration: 0.14)) {
                    dropTargetedSlotID = targeted ? slot.id : (dropTargetedSlotID == slot.id ? nil : dropTargetedSlotID)
                }
            }
        )) { providers in
            handleDrop(providers: providers, onto: slot, anchorNormalizedY: normY)
            return true
        }
        .contextMenu {
            Button("開啟 / 切換到 \(slot.displayLabel)") {
                RoutingService.shared.open(slot: slot, terminal: viewModel.config.preferredTerminal)
            }
            Button("接續工作與釘選專案…") {
                viewModel.openResumeDrawer(for: slot, anchorNormalizedY: normY)
            }
            Divider()
            Button("喺 Finder 顯示") {
                RoutingService.shared.revealInFinder(slot: slot)
            }
            Button("向上移動") {
                viewModel.moveSlotUp(slot.id)
            }
            Button("向下移動") {
                viewModel.moveSlotDown(slot.id)
            }
            Divider()
            Button("移去「更多」工具庫") {
                viewModel.togglePinToRail(slot.id)
            }
            Button("打開外觀與設定…") {
                viewModel.onOpenSettings?()
            }
        }
        .help(tooltipText(for: slot, isRunning: isRunning, needsAttention: needsAttention))
    }

    @ViewBuilder
    private func slotArtwork(_ slot: DockSlot) -> some View {
        if slot.destination.kind == .nativeApp, let nsImage = AppIconCache.shared.icon(for: slot) {
            Image(nsImage: nsImage)
                .resizable()
                .interpolation(.high)
                .aspectRatio(contentMode: .fit)
                .shadow(color: .black.opacity(0.24), radius: 3, x: 0, y: 2)
        } else {
            // Cohesive obsidian squircle badge for CLI / Web / Pinned Work destinations
            let mono = slot.destination.badgeMonogram ?? String(slot.displayLabel.prefix(2)).uppercased()
            let glyph = slot.destination.badgeGlyph ?? "terminal"
            ZStack {
                RoundedRectangle(cornerRadius: preset.iconBox * 0.24, style: .continuous)
                    .fill(
                        LinearGradient(
                            colors: [Color(hex: "#252D3A"), Color(hex: "#121720")],
                            startPoint: .topLeading,
                            endPoint: .bottomTrailing
                        )
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: preset.iconBox * 0.24, style: .continuous)
                            .strokeBorder(Color.white.opacity(0.20), lineWidth: 1)
                    )
                VStack(spacing: 1) {
                    Image(systemName: glyph)
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(palette.focus)
                    Text(mono)
                        .font(.system(size: 11, weight: .bold, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.92))
                }
            }
            .padding(4)
            .shadow(color: .black.opacity(0.28), radius: 3, x: 0, y: 2)
        }
    }

    private var railSeparator: some View {
        Rectangle()
            .fill(palette.hairline)
            .frame(width: preset.railWidth - 34, height: 1)
            .padding(.vertical, 5)
    }

    private func magnificationScale(for index: Int) -> CGFloat {
        guard viewModel.config.enableWaveMagnification,
              !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion,
              let hovered = hoveredIndex else { return 1.0 }
        let dist = abs(index - hovered)
        switch dist {
        case 0: return 1.15
        case 1: return 1.06
        default: return 1.0
        }
    }

    private func tooltipText(for slot: DockSlot, isRunning: Bool, needsAttention: Bool) -> String {
        var parts = [slot.canonicalName]
        if let alias = slot.customAlias, !alias.isEmpty, alias != slot.canonicalName {
            parts = ["\(alias) (\(slot.canonicalName))"]
        }
        if needsAttention { parts.append("等你回覆") }
        else if isRunning { parts.append("運行中") }
        return parts.joined(separator: " · ")
    }

    private func handleDrop(providers: [NSItemProvider], onto slot: DockSlot, anchorNormalizedY: CGFloat) {
        final class DropCollector: @unchecked Sendable {
            private let lock = NSLock()
            var urls: [URL] = []
            var text: String?
            func appendURL(_ url: URL) { lock.lock(); urls.append(url); lock.unlock() }
            func setText(_ str: String) { lock.lock(); text = str; lock.unlock() }
        }

        let collector = DropCollector()
        let group = DispatchGroup()

        for provider in providers {
            if provider.hasItemConformingToTypeIdentifier(UTType.fileURL.identifier) {
                group.enter()
                provider.loadItem(forTypeIdentifier: UTType.fileURL.identifier, options: nil) { item, _ in
                    defer { group.leave() }
                    if let data = item as? Data, let url = URL(dataRepresentation: data, relativeTo: nil) {
                        collector.appendURL(url)
                    } else if let url = item as? URL {
                        collector.appendURL(url)
                    }
                }
            } else if provider.hasItemConformingToTypeIdentifier(UTType.utf8PlainText.identifier) {
                group.enter()
                provider.loadItem(forTypeIdentifier: UTType.utf8PlainText.identifier, options: nil) { item, _ in
                    defer { group.leave() }
                    if let data = item as? Data, let str = String(data: data, encoding: .utf8) {
                        collector.setText(str)
                    } else if let str = item as? String {
                        collector.setText(str)
                    }
                }
            }
        }

        group.notify(queue: .main) {
            let urls = collector.urls
            let text = collector.text
            guard !urls.isEmpty || text != nil else { return }
            Task { @MainActor in
                viewModel.stageDrop(
                    fileURLs: urls,
                    droppedText: text,
                    onto: slot,
                    anchorNormalizedY: anchorNormalizedY
                )
            }
        }
    }
}

/// Restrained macOS tactile press feedback (`0.95x` compression on press).
public struct DockTactileButtonStyle: ButtonStyle {
    public init() {}
    public func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .scaleEffect(configuration.isPressed ? 0.95 : 1.0)
            .animation(.spring(response: 0.18, dampingFraction: 0.78), value: configuration.isPressed)
    }
}
