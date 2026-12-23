import SwiftUI

/// What a question shows above its answers, for every kind of prompt.
struct PromptView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let prompt: Prompt

    var body: some View {
        VStack(spacing: 10) {
            switch prompt {
            case .card(let card): CardPrompt(context: context, prompt: card)
            case .text(let text): TextPrompt(prompt: text)
            case .pair(let pair):
                BigCharacter(symbol: pair.symbol)
                Text(pair.text).font(.system(size: 22)).foregroundStyle(akarui.colors.ink).multilineTextAlignment(.center)
            case .flash(let flash): FlashPrompt(prompt: flash)
            case .audio(let audio): AudioPrompt(context: context, prompt: audio)
            case .word(let word): WordPrompt(context: context, prompt: word)
            case .sentence(let sentence): SentencePrompt(prompt: sentence, isAnswered: context.isAnswered)
            case .partialKanji(let partial): PartialKanjiPrompt(context: context, prompt: partial)
            case .family(let family):
                BigCharacter(symbol: family.symbol)
                JapaneseText(family.relatives.joined(separator: "  "), size: 22, color: akarui.colors.muted)
            }
        }
        .frame(maxWidth: .infinity)
    }
}

struct BigCharacter: View {
    @Environment(\.akarui) private var akarui
    let symbol: String

    var body: some View {
        JapaneseText(symbol, size: akarui.characterSize)
    }
}

private struct NoteText: View {
    let note: String?

    var body: some View {
        if let note, !note.isEmpty {
            MutedText(note).multilineTextAlignment(.center)
        }
    }
}

private struct CardPrompt: View {
    let context: QuestionContext
    let prompt: Prompt.Card

    var body: some View {
        if let card = context.findCard(prompt.symbol), prompt.showsRows {
            CharacterCard(card: withoutWords(card), speak: context.speak)
        } else {
            BigCharacter(symbol: prompt.symbol)
        }
    }

    private func withoutWords(_ card: CardPresentation) -> CardPresentation {
        var shownCard = card
        shownCard.words = []
        return shownCard
    }
}

private struct TextPrompt: View {
    @Environment(\.akarui) private var akarui
    let prompt: Prompt.Text

    var body: some View {
        if prompt.isJapanese ?? false {
            JapaneseText(prompt.text, size: 40)
        } else {
            Text(prompt.text).font(.system(size: 26)).foregroundStyle(akarui.colors.ink).multilineTextAlignment(.center)
        }

        NoteText(note: prompt.note)
    }
}

/// The character for a moment only, then gone: recall from a glimpse.
private struct FlashPrompt: View {
    @Environment(\.akarui) private var akarui
    let prompt: Prompt.Flash
    @State private var isVisible = true

    var body: some View {
        JapaneseText(prompt.symbol, size: akarui.characterSize)
            .opacity(isVisible ? 1 : 0)
            .task(id: prompt) {
                isVisible = true
                try? await Task.sleep(for: .milliseconds(prompt.visibleMilliseconds))
                withAnimation(akarui.animation(.easeIn(duration: 0.12))) { isVisible = false }
            }
    }
}

private struct AudioPrompt: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let prompt: Prompt.Audio

    var body: some View {
        Button {
            context.state.speak(prompt.speech)
        } label: {
            Image(systemName: "speaker.wave.2.fill")
                .font(.system(size: 22))
                .foregroundStyle(akarui.colors.accent)
                .frame(width: 64, height: 64)
                .background(Circle().fill(akarui.colors.accentSoft))
        }
        .buttonStyle(.plain)
        .accessibilityLabel("Listen again")

        if let shownWord {
            JapaneseText(shownWord, size: 36)
        }

        NoteText(note: prompt.note)
    }

    /// The word with its kanji blanked out, when the question asks which kanji it is.
    private var shownWord: String? {
        guard let wordText = prompt.wordText else {
            return nil
        }

        guard let hiddenKanji = prompt.hiddenKanji else {
            return wordText
        }

        return wordText.replacingOccurrences(of: hiddenKanji, with: "＿")
    }
}

private struct WordPrompt: View {
    let context: QuestionContext
    let prompt: Prompt.Word

    var body: some View {
        if let asKana = prompt.asKana {
            JapaneseText(asKana, size: 40)
        } else if let word = context.findWord(prompt.wordText) {
            let showsReading = (prompt.showsReading ?? false) || context.isAnswered

            Furigana(segments: shownSegments(of: word), size: 40, showsReadings: showsReading)

            if context.isAnswered {
                MutedText(word.meaning)
            }
        } else {
            JapaneseText(prompt.wordText, size: 40)
        }

        NoteText(note: prompt.note)
    }

    /// The word's segments with the asked part blanked out and the highlighted part marked.
    private func shownSegments(of word: WordPresentation) -> [FuriganaSegment] {
        word.segments.map { segment in
            let containsBlank = prompt.blank.map { segment.text.contains($0) } ?? false
            let isBlank = containsBlank && !context.isAnswered
            let isHighlighted = prompt.highlight.map { segment.text.contains($0) } ?? false
            let text = isBlank ? segment.text.replacingOccurrences(of: prompt.blank ?? "", with: "＿") : segment.text

            return FuriganaSegment(text: text, reading: segment.reading, isTarget: isHighlighted)
        }
    }
}

private struct SentencePrompt: View {
    let prompt: Prompt.Sentence
    let isAnswered: Bool

    var body: some View {
        Furigana(segments: prompt.segments, size: 26, hidesTargetReading: !isAnswered, wraps: true)

        let showsTranslation = !(prompt.hidesTranslation ?? false) || isAnswered

        if showsTranslation {
            MutedText(prompt.translation).multilineTextAlignment(.center)
        }

        NoteText(note: prompt.note)
    }
}

/// A kanji with some strokes missing: which character is it?
private struct PartialKanjiPrompt: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let prompt: Prompt.PartialKanji

    var body: some View {
        if let strokes = context.findStrokes(prompt.symbol) {
            StrokeCanvas(paths: StrokePaths(strokes.paths), scene: scene(strokeCount: strokes.paths.count), size: 200)
            MutedText(prompt.note).multilineTextAlignment(.center)
        } else {
            BigCharacter(symbol: prompt.symbol)
        }
    }

    /// Once answered, the missing strokes come back in the accent colour.
    private func scene(strokeCount: Int) -> StrokeScene {
        let hiddenStrokes = Set(prompt.hiddenStrokes)
        var shownStrokes: [ModelStroke] = []

        for index in 0..<strokeCount {
            let wasHidden = hiddenStrokes.contains(index)
            let isShown = context.isAnswered || !wasHidden

            if isShown {
                let color = wasHidden ? akarui.colors.accent : akarui.colors.ink
                shownStrokes.append(ModelStroke(index: index, color: color, width: DrawingMetrics.inkWidth))
            }
        }

        return StrokeScene(strokes: shownStrokes)
    }
}
