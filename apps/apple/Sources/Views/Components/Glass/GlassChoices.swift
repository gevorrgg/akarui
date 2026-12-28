import SwiftUI

/// Adjacent icon filters use the same glass surface and selected inset.
enum GlassChoiceSize {
    static let inset: CGFloat = 4
    static let segment: CGFloat = 30
    static let capsule = segment + 2 * inset
    static let menu: CGFloat = 34
}

/// Choices in one glass capsule, as tall as the search field, the chosen one lit in the accent
/// colour; the highlight slides from one choice to the next. Each choice is a button, so the
/// keyboard and VoiceOver reach it like any other.
struct GlassChoice: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.isEnabled) private var isEnabled
    let choices: [Choice]
    let chosenValue: String
    /// What is being chosen, for VoiceOver.
    let label: String
    let choose: (String) -> Void
    @Namespace private var highlight

    var body: some View {
        HStack(spacing: 2) {
            ForEach(choices, id: \.valueText) { choice in
                choiceButton(choice, isChosen: choice.valueText == chosenValue)
            }
        }
        .padding(GlassChoiceSize.inset)
        .glassBackground(in: Capsule())
        .fixedSize()
        .accessibilityElement(children: .contain)
        .accessibilityLabel(label)
    }

    private func choiceButton(_ choice: Choice, isChosen: Bool) -> some View {
        Button {
            withAnimation(reduceMotion ? nil : akarui.animation(.snappy(duration: 0.25))) { choose(choice.valueText) }
        } label: {
            // Reserve the selected weight even when unselected. Moving the highlight must
            // never change the width or hit target of a neighbouring segment.
            ZStack {
                Text(choice.label).font(.callout.weight(.semibold)).hidden()
                Text(choice.label).font(.callout.weight(isChosen ? .semibold : .regular))
            }
                .foregroundStyle(isChosen ? akarui.colors.accent : akarui.colors.ink.opacity(isEnabled ? 0.85 : 0.4))
                .padding(.horizontal, 8)
                .frame(height: GlassChoiceSize.segment)
                .background {
                    if isChosen {
                        Capsule()
                            .fill(akarui.colors.accentSoft)
                            .matchedGeometryEffect(id: "chosen", in: highlight)
                    }
                }
                .contentShape(Capsule())
        }
        .buttonStyle(.plain)
        .accessibilityLabel(choice.label)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}

/// The same choices where there is little room: a small glass button showing the choice made,
/// which opens a menu of the others.
struct GlassChoiceMenu: View {
    @Environment(\.akarui) private var akarui
    let choices: [Choice]
    let chosenValue: String
    /// What is being chosen, for VoiceOver.
    let label: String
    let choose: (String) -> Void

    @ScaledMetric(relativeTo: .subheadline) private var compactHeight = GlassChoiceSize.menu

    private var chosenLabel: String {
        choices.first { $0.valueText == chosenValue }?.label ?? chosenValue
    }

    var body: some View {
        Menu {
            Picker(label, selection: Binding(get: { chosenValue }, set: { choose($0) })) {
                ForEach(choices, id: \.valueText) { choice in
                    Text(choice.label).tag(choice.valueText)
                }
            }
            .pickerStyle(.inline)
        } label: {
            HStack(spacing: 4) {
                Text(chosenLabel)
                    .font(.subheadline.weight(.semibold))
                Image(systemName: "chevron.down")
                    .font(.caption2.weight(.bold))
                    .foregroundStyle(akarui.colors.muted)
            }
            .foregroundStyle(akarui.colors.accent)
            .padding(.horizontal, 14)
            .frame(minHeight: max(compactHeight, GlassChoiceSize.menu))
            .glassBackground(in: Capsule())
            .contentShape(Capsule())
        }
        .menuStyle(.button)
        .buttonStyle(.plain)
        .fixedSize()
        .accessibilityLabel(label)
        .accessibilityValue(chosenLabel)
    }
}

/// One group of choices of a page (such as the script or the level), to be shown either as a
/// `GlassChoice` or, where there is little room, as a `GlassChoiceMenu`.
@MainActor
struct PageChoice: Identifiable {
    let label: String
    let choices: [Choice]
    let chosenValue: String
    let choose: (String) -> Void

    nonisolated var id: String { label }

    var asGlassChoice: GlassChoice {
        GlassChoice(choices: choices, chosenValue: chosenValue, label: label, choose: choose)
    }

    var asMenu: GlassChoiceMenu {
        GlassChoiceMenu(choices: choices, chosenValue: chosenValue, label: label, choose: choose)
    }

    /// The four Cards shelves, independent of Lessons and Start Learning.
    static func libraryScript(_ state: AppState) -> PageChoice {
        let choices = state.engine.libraryCategories
        return PageChoice(label: "Script", choices: choices, chosenValue: state.libraryScript) {
            state.libraryScript = $0
        }
    }

    /// Whether going from one choice to another moves forward in the list, so the new content can
    /// slide in from the matching side.
    static func isMovingForward(in choices: [Choice], from oldValue: String, to newValue: String) -> Bool {
        let values = choices.map(\.valueText)
        let oldPosition = values.firstIndex(of: oldValue) ?? 0
        let newPosition = values.firstIndex(of: newValue) ?? 0
        return newPosition >= oldPosition
    }
}
