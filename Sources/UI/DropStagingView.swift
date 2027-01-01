import SwiftUI

public struct DropStagingView: View {
    @Bindable var viewModel: DockViewModel

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }

    public var body: some View {
        if let drop = viewModel.stagedDrop {
            VStack(alignment: .leading, spacing: 0) {
                HStack(spacing: 10) {
                    if let img = AppIconCache.shared.icon(for: drop.targetSlot) {
                        Image(nsImage: img)
                            .resizable()
                            .frame(width: 28, height: 28)
                    }
                    Text("交畀 \(drop.targetSlot.displayLabel)")
                        .font(.system(size: 15.5, weight: .semibold))
                        .foregroundStyle(palette.primaryText)
                    Spacer()
                    Button {
                        viewModel.stagedDrop = nil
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

                VStack(alignment: .leading, spacing: 12) {
                    // File / Text summary chip
                    HStack(spacing: 10) {
                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                            .fill(palette.focus.opacity(0.16))
                            .frame(width: 36, height: 36)
                            .overlay(
                                Image(systemName: drop.fileURLs.isEmpty ? "text.alignleft" : "doc.text.fill")
                                    .font(.system(size: 15, weight: .semibold))
                                    .foregroundStyle(palette.focus)
                            )

                        VStack(alignment: .leading, spacing: 2) {
                            Text(drop.fileURLs.count > 1 ? "\(drop.primaryFilename) 等 \(drop.fileURLs.count) 個項目" : drop.primaryFilename)
                                .font(.system(size: 13, weight: .semibold, design: .monospaced))
                                .foregroundStyle(palette.primaryText)
                                .lineLimit(1)
                            if let first = drop.fileURLs.first {
                                Text(first.deletingLastPathComponent().path)
                                    .font(.system(size: 10.5))
                                    .foregroundStyle(palette.secondaryText)
                                    .lineLimit(1)
                                    .truncationMode(.middle)
                            }
                        }
                    }
                    .padding(10)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(
                        RoundedRectangle(cornerRadius: 14, style: .continuous)
                            .fill(palette.subSurface)
                            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).strokeBorder(palette.hairline, lineWidth: 1))
                    )

                    // Optional instruction note
                    VStack(alignment: .leading, spacing: 5) {
                        Text("附加指示（可選，會連同路徑複製到剪貼簿）")
                            .font(.system(size: 11, weight: .medium))
                            .foregroundStyle(palette.secondaryText)

                        TextEditor(text: Binding(
                            get: { viewModel.stagedDrop?.promptNote ?? "" },
                            set: { viewModel.stagedDrop?.promptNote = $0 }
                        ))
                        .font(.system(size: 12.5))
                        .scrollContentBackground(.hidden)
                        .padding(8)
                        .frame(height: 82)
                        .background(
                            RoundedRectangle(cornerRadius: 12, style: .continuous)
                                .fill(palette.subSurface)
                                .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(palette.hairline, lineWidth: 1))
                        )
                    }

                    // Explicit privacy & cross-machine guardrail
                    if let warning = drop.warningMessage {
                        HStack(alignment: .top, spacing: 8) {
                            Image(systemName: "shield.lefthalf.filled")
                                .font(.system(size: 13))
                                .foregroundStyle(palette.attention)
                                .padding(.top, 1)
                            Text(warning)
                                .font(.system(size: 11))
                                .foregroundStyle(palette.secondaryText)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        .padding(10)
                        .background(
                            RoundedRectangle(cornerRadius: 12, style: .continuous)
                                .fill(palette.attention.opacity(0.12))
                        )
                    }

                    Spacer(minLength: 0)

                    HStack(spacing: 8) {
                        Button("取消") {
                            viewModel.stagedDrop = nil
                            viewModel.closeDrawer()
                        }
                        .buttonStyle(.plain)
                        .font(.system(size: 12, weight: .medium))
                        .foregroundStyle(palette.secondaryText)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 7)

                        Spacer()

                        if drop.canOpenDirectly {
                            Button("直接開啟檔案") {
                                viewModel.confirmDropOpenDirectly()
                            }
                            .buttonStyle(.plain)
                            .font(.system(size: 12, weight: .semibold))
                            .foregroundStyle(palette.primaryText)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 7)
                            .background(
                                RoundedRectangle(cornerRadius: 10, style: .continuous)
                                    .fill(palette.hoverSurface)
                                    .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(palette.hairline, lineWidth: 1))
                            )
                        }

                        Button("複製草稿並切換") {
                            viewModel.confirmDropCopyDraftAndSwitch()
                        }
                        .buttonStyle(.plain)
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(palette.focusInk)
                        .padding(.horizontal, 13)
                        .padding(.vertical, 7)
                        .background(
                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                .fill(palette.focus)
                        )
                    }
                }
                .padding(16)
            }
        }
    }
}
