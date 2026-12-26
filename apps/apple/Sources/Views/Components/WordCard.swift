import SwiftUI

/// The card of a new word, before it is asked: the word with its reading, its sound, its meaning and,
/// where there is one, an example sentence.
struct WordCard: View {
    @Environment(\.akarui) private var akarui
    let word: WordPresentation
    /// Nil when the device has no Japanese voice: then no speaker button is offered.
    let speak: ((String) -> Void)?

    var body: some View {
        VStack(spacing: 10) {
            Furigana(segments: word.shownSegments, size: 48)
            SpeakerButton(text: word.reading, speak: speak)

            Text(word.meaning)
                .scaledFont(22, weight: .semibold)
                .foregroundStyle(akarui.colors.ink)
                .multilineTextAlignment(.center)

            if !word.kanji.isEmpty {
                WrappingRow(spacing: 14, lineSpacing: 6) {
                    ForEach(word.kanji, id: \.symbol) { part in
                        Text("\(part.symbol) · \(part.meaning)").foregroundStyle(.secondary)
                    }
                }
            }
            if let example = word.example {
                HairlineDivider()
                Furigana(segments: example.segments, size: 22, wraps: true)
                MutedText(example.translation).multilineTextAlignment(.center)
            }
        }
        .frame(maxWidth: .infinity)
    }
}
