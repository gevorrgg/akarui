import SwiftUI

/// iPad keeps separate capsules even in a compact window. Phone filters use
/// the same sliding, palette-aware glass selection in either orientation.
struct TabletFilterFace: ViewModifier {
    static var isPreferred: Bool {
        #if os(iOS)
        UIDevice.current.userInterfaceIdiom == .pad
        #else
        false
        #endif
    }

    @Environment(\.akarui) private var akarui
    @ScaledMetric(relativeTo: .subheadline) private var height: CGFloat = 36
    let active: Bool
    var iconOnly = false

    func body(content: Content) -> some View {
        let colors = akarui.colors
        let blue = colors.isDark ? Color(red: 0.46, green: 0.77, blue: 1) : Color(red: 0, green: 0.396, blue: 0.788)
        let sky = colors.isDark ? Color(red: 0.09, green: 0.22, blue: 0.33) : Color(red: 0.886, green: 0.945, blue: 1)
        let side = max(36, height)
        content
            .foregroundStyle(active ? blue : colors.muted)
            .padding(.horizontal, iconOnly ? 0 : 9)
            .frame(minWidth: iconOnly ? side : 44, minHeight: side)
            .background(active ? sky : colors.surface, in: Capsule())
            .overlay { if active { Capsule().strokeBorder(blue.opacity(0.24), lineWidth: 1) } }
            .frame(minWidth: 44, minHeight: 44)
            .contentShape(Rectangle())
    }
}

/// Adjacent icon filters use the same glass surface and selected inset.
struct GlassChoiceSize: DynamicProperty {
    static let inset: CGFloat = 4
    @ScaledMetric(relativeTo: .subheadline) private var scaledMenu: CGFloat = 34
    #if os(iOS)
    @ScaledMetric(relativeTo: .callout) private var scaledSegment: CGFloat = 30
    var segment: CGFloat { max(30, scaledSegment) }
    #else
    let segment: CGFloat = 30
    #endif

    var capsule: CGFloat { segment + 2 * Self.inset }
    var menu: CGFloat { max(34, scaledMenu) }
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
    private var size = GlassChoiceSize()

    var body: some View {
        Group {
            if TabletFilterFace.isPreferred {
                choicesRow
            } else {
                #if os(iOS)
                // Keep the glass aligned with Saved without clipping the larger touch targets.
                choicesRow
                    .padding(.horizontal, GlassChoiceSize.inset)
                    .background {
                        Color.clear
                            .frame(height: size.capsule)
                            .glassBackground(in: Capsule())
                    }
                #else
                choicesRow
                    .padding(GlassChoiceSize.inset)
                    .glassBackground(in: Capsule())
                #endif
            }
        }
        .fixedSize()
        .accessibilityElement(children: .contain)
        .accessibilityLabel(label)
    }

    private var choicesRow: some View {
        HStack(spacing: TabletFilterFace.isPreferred ? 5 : 2) {
            ForEach(choices, id: \.valueText) { choice in
                choiceButton(choice, isChosen: choice.valueText == chosenValue)
            }
        }
    }

    private func choiceButton(_ choice: Choice, isChosen: Bool) -> some View {
        Button {
            withAnimation(reduceMotion ? nil : akarui.animation(.snappy(duration: 0.25))) { choose(choice.valueText) }
        } label: {
            if TabletFilterFace.isPreferred {
                Text(choice.label)
                    .scaledFont(14, weight: .medium)
                    .modifier(TabletFilterFace(active: isChosen))
            } else {
                // Reserve the selected weight even when unselected. Moving the highlight must
                // never change the width or hit target of a neighbouring segment.
                ZStack {
                    Text(choice.label).font(.callout.weight(.semibold)).hidden()
                    Text(choice.label).font(.callout.weight(isChosen ? .semibold : .regular))
                }
                    .foregroundStyle(isChosen ? akarui.colors.accent : akarui.colors.ink.opacity(isEnabled ? 0.85 : 0.4))
                    .padding(.horizontal, 8)
                    .frame(height: size.segment)
                    .background {
                        if isChosen {
                            Capsule()
                                .fill(akarui.colors.accentSoft)
                                .matchedGeometryEffect(id: "chosen", in: highlight)
                        }
                    }
                    #if os(iOS)
                    .frame(minHeight: max(44, size.capsule))
                    .contentShape(Rectangle())
                    #else
                    .contentShape(Capsule())
                    #endif
            }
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

    private var size = GlassChoiceSize()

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
            if TabletFilterFace.isPreferred {
                menuLabel.modifier(TabletFilterFace(active: true))
            } else {
                menuLabel
                    .foregroundStyle(akarui.colors.accent)
                    .padding(.horizontal, 14)
                    .frame(minHeight: size.menu)
                    .glassBackground(in: Capsule())
                    #if os(iOS)
                    .frame(minHeight: 44)
                    .contentShape(Rectangle())
                    #else
                    .contentShape(Capsule())
                    #endif
            }
        }
        .menuStyle(.button)
        .buttonStyle(.plain)
        .fixedSize()
        .accessibilityLabel(label)
        .accessibilityValue(chosenLabel)
    }

    private var menuLabel: some View {
        HStack(spacing: 4) {
            Text(chosenLabel)
                .font(.subheadline.weight(.semibold))
            Image(systemName: "chevron.down")
                .font(.caption2.weight(.bold))
                .foregroundStyle(akarui.colors.muted)
        }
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
