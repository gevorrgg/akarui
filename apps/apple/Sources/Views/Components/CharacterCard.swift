import SwiftUI

/// The card of one character: the character large, its meaning, one on'yomi and one kun'yomi (or
/// the kana's sound), each with a speaker, and real words that use it.
struct CharacterCard: View {
    @Environment(\.akarui) private var akarui
    let card: CardPresentation
    /// Nil when the device has no Japanese voice: then no speaker buttons are offered.
    let speak: ((String) -> Void)?

    var body: some View {
        VStack(spacing: 10) {
            symbolOrPicture

            if showsMeaning {
                Text(card.meaning)
                    .scaledFont(22, weight: .semibold)
                    .foregroundStyle(akarui.colors.ink)
            }

            if let picture = card.picture {
                MutedText(picture.hint)
                    .multilineTextAlignment(.center)
            }

            if let breakdown = card.breakdown {
                KanjiBreakdownView(breakdown: breakdown)
            }

            if let kana = card.kana {
                MutedText("\(kana.romaji) · \(kana.counterpartLabel) \(kana.counterpart)")
            }

            if card.showsReadings {
                VStack(spacing: 0) {
                    ForEach(card.readings, id: \.self) { reading in
                        ReadingRow(reading: reading, showsRomaji: card.showsRomaji, speak: speak)
                    }
                }
                .padding(.top, 8)
            }

            if !card.words.isEmpty {
                HairlineDivider()

                ForEach(card.words, id: \.self) { word in
                    WordRow(word: word, speak: speak)
                }
            }
        }
        .frame(maxWidth: .infinity)
    }

    /// The character large. A picture already has the character drawn on it, so it takes the place of the plain one.
    @ViewBuilder
    private var symbolOrPicture: some View {
        if let picture = card.picture {
            KanjiPictureView(symbol: card.symbol, picture: picture, size: akarui.characterSize)
        } else {
            JapaneseText(card.symbol, size: akarui.characterSize)
        }
    }

    private var showsMeaning: Bool {
        card.showsMeaning && !card.meaning.isEmpty
    }
}

private struct ReadingRow: View {
    @Environment(\.akarui) private var akarui
    let reading: ReadingPresentation
    let showsRomaji: Bool
    let speak: ((String) -> Void)?
    @Environment(\.dynamicTypeSize) private var typeSize
    /// The label column grows with the text, so “Kun'yomi” never breaks.
    @ScaledMetric(relativeTo: .subheadline) private var labelWidth: CGFloat = 96

    var body: some View {
        // At accessibility text sizes the label goes above the reading, which then has the whole width.
        let isStacked = typeSize.isAccessibilitySize
        let layout = isStacked ? AnyLayout(VStackLayout(alignment: .leading, spacing: 2)) : AnyLayout(HStackLayout())

        HStack {
            layout {
                MutedText(reading.label)
                    .frame(width: isStacked ? nil : labelWidth, alignment: .leading)

                VStack(alignment: .leading, spacing: 2) {
                    readingText.font(akarui.characterFont(size: 22))

                    if showsRomaji && !reading.romaji.isEmpty {
                        MutedText(reading.romaji, size: 13)
                    }
                }
            }

            Spacer()
            SpeakerButton(text: reading.spoken, speak: speak)
        }
        .padding(.vertical, 6)
    }

    /// The stem, and the okurigana after it in a quieter colour, as dictionaries show it.
    private var readingText: Text {
        let stem = Text(reading.stem).foregroundStyle(akarui.colors.ink)
        let okurigana = Text(reading.okurigana).foregroundStyle(akarui.colors.muted)

        return Text("\(stem)\(okurigana)")
    }
}

struct WordRow: View {
    let word: WordPresentation
    let speak: ((String) -> Void)?

    var body: some View {
        HStack(spacing: 14) {
            Furigana(segments: word.shownSegments, size: 22)
            MutedText(word.meaning).frame(maxWidth: .infinity, alignment: .leading)
            SpeakerButton(text: word.speech, speak: speak)
        }
        .padding(.vertical, 4)
    }
}

/// A speaker for one reading; hidden when the device has no Japanese voice.
struct SpeakerButton: View {
    @Environment(\.akarui) private var akarui
    let text: String
    let speak: ((String) -> Void)?

    var body: some View {
        if let speak {
            Button {
                speak(text)
            } label: {
                Image(systemName: "speaker.wave.2")
                    .scaledFont(17)
                    .foregroundStyle(akarui.colors.accent)
                    .frame(width: 40, height: 40)
                    .hoverHighlight(radius: 20)
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Listen to \(SpeechName.reading(of: text))")
        }
    }
}
