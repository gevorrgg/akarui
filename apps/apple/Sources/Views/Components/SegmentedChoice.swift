import SwiftUI

/// A row of joined buttons of which exactly one is chosen, as for Kanji · Hiragana · Katakana. The
/// chosen mark slides between them. As on the web: a faint neutral track, and the chosen one raised,
/// in the accent colour.
struct SegmentedChoice: View {
    @Environment(\.akarui) private var akarui
    @Namespace private var chosenMark
    let choices: [Choice]
    let chosenValue: String
    let choose: (String) -> Void

    var body: some View {
        ScrollView(.horizontal) {
            if TabletFilterFace.isPreferred {
                GlassChoice(choices: choices, chosenValue: chosenValue, label: "Filter", choose: choose)
            } else {
                HStack(spacing: 2) {
                    ForEach(choices, id: \.valueText) { choice in
                        segment(choice)
                    }
                }
                .padding(3)
                .background(RoundedRectangle(cornerRadius: Radius.control + 3, style: .continuous).fill(akarui.colors.ink.opacity(0.06)))
            }
        }
        .scrollIndicators(.hidden)
    }

    private func segment(_ choice: Choice) -> some View {
        let isChosen = choice.valueText == chosenValue

        return Button {
            choose(choice.valueText)
        } label: {
            Text(choice.label)
                .scaledFont(14, weight: isChosen ? .semibold : .regular)
                .foregroundStyle(isChosen ? akarui.colors.accent : akarui.colors.muted)
                .padding(.horizontal, 14)
                .padding(.vertical, 7)
                .background {
                    if isChosen {
                        RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                            .fill(akarui.colors.isDark ? akarui.colors.accentSoft : akarui.colors.surface)
                            .shadow(color: .black.opacity(0.16), radius: 2.5, y: 1)
                            .matchedGeometryEffect(id: "chosen", in: chosenMark)
                    }
                }
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .animation(akarui.animation(), value: chosenValue)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}
