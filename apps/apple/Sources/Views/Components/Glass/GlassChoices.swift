import SwiftUI

/// Adjacent icon filters use the same glass surface and selected inset.
struct GlassChoiceSize: DynamicProperty {
    static let inset: CGFloat = 4
    @ScaledMetric(relativeTo: .subheadline) private var scaledMenu: CGFloat = 34
    @ScaledMetric(relativeTo: .footnote) var compactMenu: CGFloat = 29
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
            #if os(iOS)
            // The row must own its glass. A separate clear glass sibling inside a
            // GlassEffectContainer can sample and refract the labels as backdrop.
            choicesRow
                .padding(.horizontal, GlassChoiceSize.inset)
                .frame(height: size.capsule)
                .mobileGlass(in: Capsule(), interactive: false) { $0.glassBackground(in: Capsule()) }
                .frame(minHeight: 44)
            #else
            choicesRow
                .padding(GlassChoiceSize.inset)
                .glassBackground(in: Capsule())
            #endif
        }
        .fixedSize()
        .accessibilityElement(children: .contain)
        .accessibilityLabel(label)
    }

    private var choicesRow: some View {
        HStack(spacing: 2) {
            ForEach(choices, id: \.valueText) { choice in
                choiceButton(choice, isChosen: choice.valueText == chosenValue)
            }
        }
    }

    #if os(iOS)
    private let labelFont = Font.subheadline
    #else
    private let labelFont = Font.callout
    #endif

    private func choiceButton(_ choice: Choice, isChosen: Bool) -> some View {
        Button {
            withAnimation(reduceMotion ? nil : akarui.animation(.snappy(duration: 0.25))) { choose(choice.valueText) }
        } label: {
            // Reserve the selected weight even when unselected. Moving the highlight must
            // never change the width or hit target of a neighbouring segment.
            ZStack {
                Text(choice.label).font(labelFont.weight(.semibold)).hidden()
                Text(choice.label).font(labelFont.weight(isChosen ? .semibold : .regular))
            }
                .foregroundStyle(isChosen ? akarui.colors.filterSelectionText : akarui.colors.ink.opacity(isEnabled ? 0.85 : 0.4))
                .padding(.horizontal, 8)
                .frame(height: size.segment)
                .background {
                    if isChosen {
                        Capsule()
                            .fill(akarui.colors.filterSelectionFill)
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
        .buttonStyle(.plain)
        .accessibilityLabel(choice.label)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}

extension AkaruiColors {
    /// Tint the glass without obscuring it, including for palettes with a separate button fill.
    var filterSelectionFill: Color {
        #if os(iOS)
        if isDark { return accent.opacity(0.32) }
        #endif
        return accentSoft
    }

    var filterSelectionText: Color {
        #if os(iOS)
        if isDark { return ink }
        #endif
        return accent
    }
}

/// The smaller glass face leaves the full 44 pt tap target to the native menu.
/// A long selection can wrap without clipping the label or its glass background.
struct CompactGlassMenu<Options: View>: View {
    @Environment(\.akarui) private var akarui
    private var size = GlassChoiceSize()
    let title: String
    var weight: Font.Weight = .medium
    @ViewBuilder let options: () -> Options

    var body: some View {
        Menu(content: options) {
            HStack(spacing: 4) {
                Text(title)
                    .font(.footnote.weight(weight))
                    .foregroundStyle(akarui.colors.accent)
                Image(systemName: "chevron.down")
                    .font(.caption2.weight(.semibold))
                    .foregroundStyle(akarui.colors.muted)
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 5)
            .frame(minHeight: max(44, size.compactMenu))
            .contentShape(Rectangle())
        }
        .menuStyle(.button)
        .buttonStyle(.plain)
        .fixedSize(horizontal: false, vertical: true)
        .background {
            Color.clear
                .mobileGlass(in: Capsule(), interactive: false) { $0.glassBackground(in: Capsule()) }
                .padding(.vertical, max(0, (44 - size.compactMenu) / 2))
                .allowsHitTesting(false)
        }
    }
}

/// The same choices where there is little room: a small glass button showing the choice made,
/// which opens a menu of the others.
struct GlassChoiceMenu: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.controlSize) private var controlSize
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
        if controlSize == .small {
            CompactGlassMenu(title: chosenLabel, weight: .semibold) { picker }
                .accessibilityLabel(label)
                .accessibilityValue(chosenLabel)
        } else {
            standardMenu
        }
    }

    private var picker: some View {
        Picker(label, selection: Binding(get: { chosenValue }, set: { choose($0) })) {
            ForEach(choices, id: \.valueText) { choice in
                Text(choice.label).tag(choice.valueText)
            }
        }
        .pickerStyle(.inline)
    }

    private var standardMenu: some View {
        Menu { picker } label: {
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

/// Keep phone filters compact in either orientation. In wider iPad windows
/// measure the whole group, including Saved, before offering all the segments.
struct LibraryFilter<Accessory: View>: View {
    let choice: PageChoice
    @ViewBuilder var accessory: (_ expanded: Bool) -> Accessory
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var widthClass
    #else
    @Environment(\.dynamicTypeSize) private var textSize
    #endif

    var body: some View {
        #if os(iOS)
        if UIDevice.current.userInterfaceIdiom == .phone || widthClass == .compact {
            group(expanded: false).controlSize(.small)
        } else {
            automatic
        }
        #else
        if textSize > .large {
            group(expanded: false)
        } else {
            automatic
        }
        #endif
    }

    private var automatic: some View {
        ViewThatFits(in: .horizontal) {
            group(expanded: true)
            group(expanded: false)
        }
    }

    private func group(expanded: Bool) -> some View {
        HStack(spacing: 8) {
            if expanded { choice.asGlassChoice } else { choice.asMenu }
            accessory(expanded)
        }
    }
}
