import SwiftUI

/// Spring-animated Liquid Glass Drawer container hosting Inbox, Resume Work, Safe Drop Staging,
/// More + Engine Room, and the Quick Search Palette (`⌃⇧⌘K`).
public struct DrawerHostView: View {
    @Bindable var viewModel: DockViewModel

    public init(viewModel: DockViewModel) {
        self.viewModel = viewModel
    }

    private var palette: DockThemePalette { viewModel.palette }

    public var body: some View {
        ZStack(alignment: .bottom) {
            RoundedRectangle(cornerRadius: viewModel.effectiveDrawerCornerRadius, style: .continuous)
                .fill(viewModel.effectiveScrimColor)

            Group {
                switch viewModel.activeDrawer {
                case .inbox:
                    InboxDrawerView(viewModel: viewModel)
                case .resume(let slotID):
                    ResumeDrawerView(viewModel: viewModel, slotID: slotID)
                case .dropStaging:
                    DropStagingView(viewModel: viewModel)
                case .more:
                    MoreDrawerView(viewModel: viewModel)
                case .quickPalette:
                    QuickPaletteView(viewModel: viewModel)
                case .none:
                    Color.clear
                }
            }
            .id(drawerTransitionKey)
            .transition(
                .asymmetric(
                    insertion: .opacity
                        .combined(with: .scale(scale: 0.97, anchor: .leading))
                        .combined(with: .offset(x: -8)),
                    removal: .opacity
                )
            )
            .animation(.spring(response: 0.26 * viewModel.config.animationSpeed.durationMultiplier, dampingFraction: 0.84), value: drawerTransitionKey)

            if let toast = viewModel.toastMessage {
                Text(toast)
                    .font(.system(size: 11.5, weight: .medium))
                    .foregroundStyle(palette.focusInk)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 7)
                    .background(
                        Capsule()
                            .fill(palette.focus)
                            .shadow(color: .black.opacity(0.28), radius: 8, x: 0, y: 4)
                    )
                    .padding(.bottom, 12)
                    .transition(.move(edge: .bottom).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .clipShape(RoundedRectangle(cornerRadius: viewModel.effectiveDrawerCornerRadius, style: .continuous))
        .animation(.spring(response: 0.24, dampingFraction: 0.86), value: viewModel.toastMessage)
    }

    private var drawerTransitionKey: String {
        switch viewModel.activeDrawer {
        case .none: return "none"
        case .inbox: return "inbox"
        case .resume(let id): return "resume-\(id)"
        case .dropStaging: return "drop"
        case .more: return "more"
        case .quickPalette: return "palette"
        }
    }
}
