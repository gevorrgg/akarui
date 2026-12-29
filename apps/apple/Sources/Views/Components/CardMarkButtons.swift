import SwiftUI

/// The same two actions on a question, its feedback, a dictionary card and a collection row.
/// Neither the visible labels nor VoiceOver tell the learner what the question is asking for.
struct CardMarkButtons: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.colorScheme) private var scheme
    let mark: CardMark
    // Mac draws the full 44-point background. Mobile glass is inset inside the same target.
    #if os(macOS)
    var spacing: CGFloat = 8
    #else
    var spacing: CGFloat = 0
    #endif
    @State private var observedRevision: Int?

    var body: some View {
        let current = state.marks.current(mark)
        HStack(spacing: spacing) {
            action(.difficult, active: current.difficult, icon: "flag",
                   color: scheme == .dark ? .orange : Color(red: 0.77, green: 0.33, blue: 0.02),
                   label: "Mark as difficult", removal: "Remove difficult mark")
            action(.saved, active: current.saved, icon: "bookmark",
                   color: scheme == .dark ? Color(red: 0.40, green: 0.70, blue: 1) : Color(red: 0.06, green: 0.37, blue: 0.81),
                   label: "Save", removal: "Remove bookmark")
        }
        .mobileGlassGroup()
        .fixedSize()
        .task(id: state.marks.externalRevision) {
            // Newly loaded rows have current snapshots. Only controls that were already
            // mounted when an external change arrived need a follow-up engine read.
            let previous = observedRevision
            observedRevision = state.marks.externalRevision
            guard let previous, previous != observedRevision else { return }
            await state.attempt("Refreshing card marks") {
                try await state.marks.refreshIfNeeded(mark, using: state.engine)
            }
        }
    }

    private func action(_ field: CardMark.Field, active: Bool, icon: String, color: Color,
                        label: String, removal: String) -> some View {
        Button {
            state.toggleMark(field, on: mark)
        } label: {
            Image(systemName: active ? icon + ".fill" : icon)
                .font(.body.weight(.medium))
                .dynamicTypeSize(...DynamicTypeSize.xxxLarge)
                .foregroundStyle(active ? color : akarui.colors.ink)
                .frame(width: 38, height: 38)
                .mobileGlass(in: Circle(), tint: active ? color.opacity(0.14) : nil) {
                    $0.frame(width: 44, height: 44).hoverHighlight(radius: 22)
                }
                .frame(width: 44, height: 44)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel(Text(label))
        .accessibilityValue(active ? "On" : "Off")
        .accessibilityAddTraits(active ? .isSelected : [])
        .help(active ? removal : label)
    }
}
