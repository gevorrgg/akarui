import SwiftUI

/// The card of a new word, before it is asked: the word with its reading, its sound, its meaning and,
/// where there is one, an example sentence.
struct WordCard: View {
    @Environment(\.akarui) private var akarui
    let word: WordPresentation
    /// Nil when the device has no Japanese voice: then no speaker button is offered.
    let speak: ((String) -> Void)?
    var openCharacter: ((String) -> Void)?
    var compact = false

    private var showsReading: Bool { word.reading != word.text && !word.reading.isEmpty }

    var body: some View {
        VStack(spacing: compact ? 6 : 10) {
            if openCharacter != nil {
                JapaneseText(word.text, size: compact ? 42 : 48)
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                if showsReading { MutedText(word.reading, size: 18) }
            } else {
                introductionTitle
            }
            HStack(spacing: 8) {
                SpeakerButton(text: word.reading, speak: speak)
                // Introductions already have marks in their session bar.
                if openCharacter != nil, let mark = word.mark {
                    CardMarkButtons(mark: mark, spacing: 8)
                }
            }

            Text(word.meanings.isEmpty ? word.meaning : word.meanings.joined(separator: " · "))
                .scaledFont(22, weight: .semibold)
                .foregroundStyle(akarui.colors.ink)
                .multilineTextAlignment(.center)

            if !word.kanji.isEmpty { components }
            if let example = word.example {
                HairlineDivider()
                Furigana(segments: example.segments, size: 22, wraps: true)
                if !example.translation.isEmpty { MutedText(example.translation).multilineTextAlignment(.center) }
            }
        }
        .frame(maxWidth: .infinity)
    }

    private var introductionTitle: some View {
        ViewThatFits(in: .horizontal) {
            if showsReading {
                Furigana(segments: word.shownSegments, size: 48).fixedSize()
            } else {
                JapaneseText(word.text, size: 48).fixedSize()
            }
            VStack(spacing: 2) {
                if showsReading { MutedText(word.reading, size: 18) }
                JapaneseText(word.text, size: 34)
            }
            .multilineTextAlignment(.center)
            .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var components: some View {
        WrappingRow(spacing: 14, lineSpacing: 6) {
            ForEach(word.kanji, id: \.symbol) { part in
                let label = "\(part.symbol) · \(part.meaning)"
                if let openCharacter {
                    Button(label) { openCharacter(part.symbol) }
                        .buttonStyle(.textAction)
                        .help("Open \(part.symbol)")
                } else {
                    Text(label).foregroundStyle(.secondary)
                }
            }
        }
    }
}
