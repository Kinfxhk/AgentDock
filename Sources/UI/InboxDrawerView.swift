import AppKit
import SwiftUI

public struct InboxDrawerView: View {
    @Bindable var viewModel: DockViewModel

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            // Header
            HStack(spacing: 8) {
                Text("工作匣 · 待處理")
                    .font(.system(size: 16, weight: .semibold))
                    .foregroundStyle(palette.primaryText)

                if viewModel.attentionCount > 0 {
                    Text("\(viewModel.attentionCount) 個對話")
                        .font(.system(size: 11, weight: .semibold, design: .monospaced))
                        .foregroundStyle(palette.attention)
                        .padding(.horizontal, 8)
                        .padding(.vertical, 3)
                        .background(Capsule().fill(palette.attention.opacity(0.16)))
                }

                Spacer()

                Button {
                    Task { await viewModel.refreshLiveDiagnostics() }
                } label: {
                    Image(systemName: "arrow.clockwise")
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(palette.secondaryText)
                        .frame(width: 26, height: 26)
                        .background(Circle().fill(palette.subSurface))
                }
                .buttonStyle(.plain)
                .help("即時同步工作狀態")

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
                VStack(alignment: .leading, spacing: 14) {
                    if viewModel.humanAttentionItems.isEmpty
                        && viewModel.actionableErrorItems.isEmpty
                        && viewModel.recentCompletedItems.isEmpty
                        && viewModel.runningWorkItems.isEmpty {
                        emptyStateCard
                    } else {
                        // 1. 等你回覆
                        if !viewModel.humanAttentionItems.isEmpty {
                            sectionHeader("等你回覆", trailing: "數字鍵 1–9 直達")
                            ForEach(Array(viewModel.humanAttentionItems.enumerated()), id: \.element.id) { idx, item in
                                workItemRow(item, numberHint: idx + 1, accent: palette.attention)
                            }
                        }

                        // 2. 需要處理（錯誤）
                        if !viewModel.actionableErrorItems.isEmpty {
                            sectionHeader("需要處理", trailing: "已確認出錯")
                            let base = viewModel.humanAttentionItems.count
                            ForEach(Array(viewModel.actionableErrorItems.enumerated()), id: \.element.id) { idx, item in
                                workItemRow(item, numberHint: base + idx + 1, accent: palette.failure)
                            }
                        }

                        // 3. 剛完成（收件跟進）
                        if !viewModel.recentCompletedItems.isEmpty {
                            sectionHeader("剛完成 · 收件跟進", trailing: "唔會增加琥珀計數")
                            let base = viewModel.humanAttentionItems.count + viewModel.actionableErrorItems.count
                            ForEach(Array(viewModel.recentCompletedItems.enumerated()), id: \.element.id) { idx, item in
                                workItemRow(item, numberHint: base + idx + 1, accent: palette.success)
                            }
                        }

                        // 4. 執行中
                        if !viewModel.runningWorkItems.isEmpty {
                            sectionHeader("執行中（\(viewModel.runningWorkItems.count)）", trailing: "可點星號追蹤完成")
                            ForEach(viewModel.runningWorkItems) { item in
                                workItemRow(item, numberHint: nil, accent: palette.secondaryText)
                            }
                        }
                    }
                }
                .padding(.horizontal, 16)
                .padding(.vertical, 12)
            }

            Divider().overlay(palette.hairline)

            // Footer
            HStack(spacing: 8) {
                Circle()
                    .fill((viewModel.isT3Available || viewModel.isSocketListening) ? palette.success : palette.tertiaryText)
                    .frame(width: 7, height: 7)
                Text(footerStatusText)
                    .font(.system(size: 11))
                    .foregroundStyle(palette.secondaryText)
                Spacer()
                Button("發送測試提醒") {
                    viewModel.injectDemoAttentionEvent()
                }
                .buttonStyle(.plain)
                .font(.system(size: 11, weight: .medium))
                .foregroundStyle(palette.focus)
            }
            .padding(.horizontal, 18)
            .padding(.vertical, 11)
        }
    }

    private var footerStatusText: String {
        switch (viewModel.isT3Available, viewModel.isSocketListening) {
        case (true, true): return "T3 + 本機事件 Socket 運行中"
        case (true, false): return "T3 已連接 · Socket 已停用"
        case (false, true): return "本機事件 Socket 運行中"
        case (false, false): return "未連接外部事件來源"
        }
    }

    private var emptyStateCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: "checkmark.seal.fill")
                    .font(.system(size: 20))
                    .foregroundStyle(palette.success)
                VStack(alignment: .leading, spacing: 2) {
                    Text("目前無 Agent 等你回覆")
                        .font(.system(size: 13.5, weight: .semibold))
                        .foregroundStyle(palette.primaryText)
                    Text("所有工作平靜進行中。有 Agent 需要審批或完成追蹤任務時會出現喺呢度。")
                        .font(.system(size: 11.5))
                        .foregroundStyle(palette.secondaryText)
                }
            }
            .padding(14)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .fill(palette.subSurface)
            )

            Text("提示：你可以喺「設定 → Agent 整合」複製一行指令，接駁 Hermes `on_human_input_request` 或任何 CLI Agent Hook 實時推送狀態。")
                .font(.system(size: 11))
                .foregroundStyle(palette.tertiaryText)
                .padding(.horizontal, 4)
        }
    }

    private func sectionHeader(_ title: String, trailing: String) -> some View {
        HStack {
            Text(title)
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(palette.tertiaryText)
            Spacer()
            Text(trailing)
                .font(.system(size: 10.5))
                .foregroundStyle(palette.tertiaryText)
        }
    }

    private func workItemRow(_ item: WorkItem, numberHint: Int?, accent: Color) -> some View {
        HStack(spacing: 10) {
            if let bid = item.appBundleID, let img = AppIconCache.shared.icon(forBundleID: bid) {
                Image(nsImage: img)
                    .resizable()
                    .frame(width: 32, height: 32)
            } else {
                RoundedRectangle(cornerRadius: 9, style: .continuous)
                    .fill(accent.opacity(0.18))
                    .frame(width: 32, height: 32)
                    .overlay(
                        Image(systemName: "sparkles")
                            .font(.system(size: 14, weight: .semibold))
                            .foregroundStyle(accent)
                    )
            }

            VStack(alignment: .leading, spacing: 2) {
                Text(item.title)
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(palette.primaryText)
                    .lineLimit(1)
                HStack(spacing: 5) {
                    Text(item.appDisplayName)
                        .foregroundStyle(palette.secondaryText)
                    Text("·")
                        .foregroundStyle(palette.tertiaryText)
                    Text(item.environmentName)
                        .foregroundStyle(palette.secondaryText)
                    Text("·")
                        .foregroundStyle(palette.tertiaryText)
                    Text(item.subtitle)
                        .foregroundStyle(accent)
                        .lineLimit(1)
                }
                .font(.system(size: 11))
            }

            Spacer(minLength: 4)

            if let path = item.outputFilePath {
                Button {
                    RoutingService.shared.revealFileInFinder(path: path)
                } label: {
                    Image(systemName: "folder")
                        .font(.system(size: 11))
                        .foregroundStyle(palette.focus)
                        .padding(5)
                        .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(palette.subSurface))
                }
                .buttonStyle(.plain)
                .help("喺 Finder 顯示輸出檔案")
            }

            if item.state == .running {
                Button {
                    viewModel.toggleWatchWorkItem(item.id)
                } label: {
                    Image(systemName: item.isWatched ? "bell.fill" : "bell")
                        .font(.system(size: 11))
                        .foregroundStyle(item.isWatched ? palette.focus : palette.tertiaryText)
                }
                .buttonStyle(.plain)
                .help("完成時提醒我")
            }

            if let num = numberHint, num <= 9 {
                Text("\(num)")
                    .font(.system(size: 10.5, weight: .semibold, design: .monospaced))
                    .foregroundStyle(palette.secondaryText)
                    .frame(width: 20, height: 20)
                    .background(
                        RoundedRectangle(cornerRadius: 6, style: .continuous)
                            .fill(palette.subSurface)
                            .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).strokeBorder(palette.hairline, lineWidth: 1))
                    )
            }

            if item.source != "t3" {
                Button {
                    viewModel.dismissWorkItem(item.id)
                } label: {
                    Image(systemName: "xmark")
                        .font(.system(size: 10, weight: .semibold))
                        .foregroundStyle(palette.tertiaryText)
                }
                .buttonStyle(.plain)
            }
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 9)
        .background(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .fill(palette.subSurface)
        )
        .contentShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
        .onTapGesture {
            viewModel.closeDrawer()
            RoutingService.shared.openWorkItem(item)
        }
    }
}
