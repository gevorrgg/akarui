import SwiftUI

/// A row of joined buttons of which exactly one is chosen, as for Kanji · Hiragana · Katakana. The
/// chosen mark slides between them.
struct SegmentedChoice: View {
    @Environment(\.akarui) private var akarui
    @Namespace private var chosenMark
    let choices: [Choice]
    let chosenValue: String
    let choose: (String) -> Void

    var body: some View {
        ScrollView(.horizontal) {
            HStack(spacing: 2) {
                ForEach(choices, id: \.valueText) { choice in
                    segment(choice)
                }
            }
            .padding(3)
            .background(RoundedRectangle(cornerRadius: Radius.control + 3, style: .continuous).fill(akarui.colors.accentSoft))
        }
        .scrollIndicators(.hidden)
    }

    private func segment(_ choice: Choice) -> some View {
        let isChosen = choice.valueText == chosenValue

        return Button {
            choose(choice.valueText)
        } label: {
            Text(choice.label)
                .font(.system(size: 14, weight: isChosen ? .semibold : .regular))
                .foregroundStyle(isChosen ? akarui.colors.ink : akarui.colors.muted)
                .padding(.horizontal, 14)
                .padding(.vertical, 7)
                .background {
                    if isChosen {
                        RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                            .fill(akarui.colors.surface)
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
