import AppKit
import SwiftUI

public struct ResumeDrawerView: View {
    @Bindable var viewModel: DockViewModel
    let slotID: String

    @State private var isEditingAlias = false
    @State private var aliasDraft = ""

    public init(viewModel: DockViewModel, slotID: String) {
        self.viewModel = viewModel
        self.slotID = slotID
    }

    private var palette: DockThemePalette { viewModel.palette }
    private var slot: DockSlot? { viewModel.config.slots.first(where: { $0.id == slotID }) }

    public var body: some View {
        if let slot {
            let resume = viewModel.resumeDestinations(for: slotID)
            VStack(alignment: .leading, spacing: 0) {
                // Header with real icon
                HStack(spacing: 10) {
                    if let img = AppIconCache.shared.icon(for: slot) {
                        Image(nsImage: img)
                            .resizable()
                            .frame(width: 30, height: 30)
                    }
                    VStack(alignment: .leading, spacing: 1) {
                        Text("\(slot.displayLabel) · 接續工作")
                            .font(.system(size: 15.5, weight: .semibold))
                            .foregroundStyle(palette.primaryText)
                        if slot.customAlias != nil {
                            Text(slot.canonicalName)
                                .font(.system(size: 11))
                                .foregroundStyle(palette.tertiaryText)
                        }
                    }
                    Spacer()
                    Button {
                        viewModel.closeDrawer()
                    } label: {
                        Image(systemName: "xmark")
                            .font(.system(size: 11, weight: .semibold))
                            .foregroundStyle(palette.secondaryText)
                            .frame(width: 26, height: 26)
                            .background(Circle().fill(palette.subSurface))
                    }
                    .buttonStyle(.plain)
                }
                .padding(.horizontal, 18)
                .padding(.top, 16)
                .padding(.bottom, 12)

                Divider().overlay(palette.hairline)

                ScrollView {
                    VStack(alignment: .leading, spacing: 12) {
                        // Pinned Workspaces / Folders
                        HStack {
                            Text("釘選工作目的地")
                                .font(.system(size: 11, weight: .semibold))
                                .foregroundStyle(palette.tertiaryText)
                            Spacer()
                            Button {
                                pickFolderToPin(for: slot.id)
                            } label: {
                                Label("釘選資料夾", systemImage: "folder.badge.plus")
                                    .font(.system(size: 11, weight: .medium))
                                    .foregroundStyle(palette.focus)
                            }
                            .buttonStyle(.plain)
                        }

                        if resume.pins.isEmpty {
                            Text("未有釘選工作。你可以釘選常用專案資料夾，之後一按即用 \(slot.displayLabel) 打開。")
                                .font(.system(size: 11.5))
                                .foregroundStyle(palette.secondaryText)
                                .padding(12)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
                        } else {
                            ForEach(Array(resume.pins.enumerated()), id: \.element.id) { idx, pin in
                                HStack(spacing: 10) {
                                    Image(systemName: "folder.fill")
                                        .font(.system(size: 14))
                                        .foregroundStyle(palette.focus)
                                    VStack(alignment: .leading, spacing: 2) {
                                        Text(pin.title)
                                            .font(.system(size: 13, weight: .medium))
                                            .foregroundStyle(palette.primaryText)
                                        Text("\(pin.environmentName) · \(pin.subtitle)")
                                            .font(.system(size: 11))
                                            .foregroundStyle(palette.secondaryText)
                                    }
                                    Spacer()
                                    if idx < 9 {
                                        Text("\(idx + 1)")
                                            .font(.system(size: 10.5, weight: .semibold, design: .monospaced))
                                            .foregroundStyle(palette.secondaryText)
                                            .frame(width: 20, height: 20)
                                            .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(palette.hoverSurface))
                                    }
                                    Button {
                                        viewModel.removePinnedWork(pin.id)
                                    } label: {
                                        Image(systemName: "trash")
                                            .font(.system(size: 10.5))
                                            .foregroundStyle(palette.tertiaryText)
                                    }
                                    .buttonStyle(.plain)
                                }
                                .padding(.horizontal, 12)
                                .padding(.vertical, 9)
                                .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
                                .contentShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                                .onTapGesture {
                                    viewModel.closeDrawer()
                                    RoutingService.shared.openPinnedWork(pin, slot: slot)
                                }
                            }
                        }

                        // Live Work Sessions for this App
                        if !resume.liveWork.isEmpty {
                            Text("進行中 / 最近工作")
                                .font(.system(size: 11, weight: .semibold))
                                .foregroundStyle(palette.tertiaryText)
                                .padding(.top, 4)

                            ForEach(Array(resume.liveWork.enumerated()), id: \.element.id) { idx, item in
                                let num = resume.pins.count + idx + 1
                                HStack(spacing: 10) {
                                    Circle()
                                        .fill(item.state == .waitingForHuman ? palette.attention : (item.state == .completed ? palette.success : palette.secondaryText))
                                        .frame(width: 7, height: 7)
                                    VStack(alignment: .leading, spacing: 2) {
                                        Text(item.title)
                                            .font(.system(size: 13, weight: .medium))
                                            .foregroundStyle(palette.primaryText)
                                            .lineLimit(1)
                                        Text("\(item.environmentName) · \(item.subtitle)")
                                            .font(.system(size: 11))
                                            .foregroundStyle(palette.secondaryText)
                                    }
                                    Spacer()
                                    if num <= 9 {
                                        Text("\(num)")
                                            .font(.system(size: 10.5, weight: .semibold, design: .monospaced))
                                            .foregroundStyle(palette.secondaryText)
                                            .frame(width: 20, height: 20)
                                            .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(palette.hoverSurface))
                                    }
                                }
                                .padding(.horizontal, 12)
                                .padding(.vertical, 9)
                                .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(palette.subSurface))
                                .contentShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                                .onTapGesture {
                                    viewModel.closeDrawer()
                                    RoutingService.shared.openWorkItem(item)
                                }
                            }
                        }

                        // Custom Display Alias Editor (helps distinguish similar icons!)
                        VStack(alignment: .leading, spacing: 6) {
                            HStack {
                                Text("側欄顯示別名")
                                    .font(.system(size: 11, weight: .semibold))
                                    .foregroundStyle(palette.tertiaryText)
                                Spacer()
                                if !isEditingAlias {
                                    Button("修改別名") {
                                        aliasDraft = slot.customAlias ?? slot.canonicalName
                                        isEditingAlias = true
                                    }
                                    .buttonStyle(.plain)
                                    .font(.system(size: 11, weight: .medium))
                                    .foregroundStyle(palette.focus)
                                }
                            }
                            if isEditingAlias {
                                HStack(spacing: 6) {
                                    TextField("輸入短名（留空回復原名）", text: $aliasDraft)
                                        .textFieldStyle(.roundedBorder)
                                        .font(.system(size: 12))
                                    Button("儲存") {
                                        viewModel.updateAlias(slotID: slot.id, alias: aliasDraft)
                                        isEditingAlias = false
                                    }
                                    .buttonStyle(.borderedProminent)
                                    .tint(palette.focus)
                                    .controlSize(.small)
                                }
                            }
                        }
                        .padding(.top, 4)
                    }
                    .padding(16)
                }

                Divider().overlay(palette.hairline)

                HStack {
                    Button {
                        viewModel.closeDrawer()
                        RoutingService.shared.open(slot: slot, terminal: viewModel.config.preferredTerminal)
                    } label: {
                        Text("開啟 \(slot.displayLabel)")
                            .font(.system(size: 12, weight: .semibold))
                            .foregroundStyle(palette.focus)
                    }
                    .buttonStyle(.plain)

                    Spacer()

                    Button("Finder 顯示") {
                        RoutingService.shared.revealInFinder(slot: slot)
                    }
                    .buttonStyle(.plain)
                    .font(.system(size: 11.5))
                    .foregroundStyle(palette.secondaryText)
                }
                .padding(.horizontal, 18)
                .padding(.vertical, 12)
            }
        }
    }

    private func pickFolderToPin(for slotID: String) {
        let panel = NSOpenPanel()
        panel.canChooseFiles = false
        panel.canChooseDirectories = true
        panel.allowsMultipleSelection = false
        panel.prompt = "釘選工作資料夾"
        if panel.runModal() == .OK, let url = panel.url {
            viewModel.pinFolderDestination(for: slotID, folderURL: url)
        }
    }
}
