import SwiftUI

/// The simpler parts of a kanji side by side, "日 sun + 月 moon", and below them the line that joins them.
struct KanjiBreakdownView: View {
    let breakdown: KanjiBreakdown

    var body: some View {
        VStack(spacing: 8) {
            CenteredFlowLayout(spacing: 12, lineSpacing: 6) {
                ForEach(Array(breakdown.parts.enumerated()), id: \.offset) { index, part in
                    PartWithPlusSign(part: part, isFirst: index == 0)
                }
            }

            if !breakdown.explanation.isEmpty {
                MutedText(breakdown.explanation)
                    .multilineTextAlignment(.center)
            }
        }
    }
}

/// One part with its name under it. Every part but the first follows a plus sign, which stays on its line.
private struct PartWithPlusSign: View {
    @Environment(\.akarui) private var akarui
    let part: KanjiPartName
    let isFirst: Bool

    var body: some View {
        HStack(spacing: 12) {
            if !isFirst {
                MutedText("+")
            }

            VStack(spacing: 0) {
                JapaneseText(part.symbol, size: 22, color: akarui.colors.accent)

                if !part.name.isEmpty {
                    MutedText(part.name, size: 13)
                }
            }
        }
    }
}
