import SwiftUI

/// "Write it in Japanese": an English word and a sentence with a gap for it. The learner draws the
/// word one kanji at a time; its kana already stands in place. The reading is shown on request.
struct WordDrawingView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let question: Question.WordDrawing
    @State private var finishedDrawings: [JSONValue] = []
    @State private var hasSeenReading = false

    private var drawnPartCount: Int { question.parts.count(where: \.isDrawn) }

    private var isStillWriting: Bool { !context.isAnswered && finishedDrawings.count < drawnPartCount }

    var body: some View {
        VStack(spacing: 12) {
            Text(question.meaning)
                .scaledFont(26, weight: .semibold)
                .foregroundStyle(akarui.colors.ink)
                .multilineTextAlignment(.center)

            PromptView(context: context, prompt: question.prompt)
            WordSoFar(
                parts: question.parts,
                writtenCount: finishedDrawings.count,
                isWhole: context.isAnswered,
                color: context.isRight ? akarui.colors.good : akarui.colors.ink
            )
            reading

            if isStillWriting {
                // Each kanji gets a pad of its own, so that nothing of the last one stays on it.
                KanjiPad(context: context, position: finishedDrawings.count, finished: finishKanji)
                    .id(finishedDrawings.count)
            }
        }
        .frame(maxWidth: .infinity)
    }

    @ViewBuilder private var reading: some View {
        if hasSeenReading {
            JapaneseText(question.reading, size: 22, color: akarui.colors.muted)
        } else if !context.isAnswered {
            Button("Show the reading") { hasSeenReading = true }
                .buttonStyle(.textAction)
        }
    }

    private func finishKanji(_ judgedDrawing: JSONValue) {
        finishedDrawings.append(judgedDrawing)
        let isWordFinished = finishedDrawings.count == drawnPartCount

        if isWordFinished {
            context.answer(Answers.wordDrawing(finishedDrawings, hasSeenReading: hasSeenReading))
        }
    }
}

/// The kana and the kanji written so far, with a blank for each kanji still to write.
private struct WordSoFar: View {
    @Environment(\.akarui) private var akarui
    let parts: [WordPart]
    let writtenCount: Int
    let isWhole: Bool
    let color: Color

    var body: some View {
        HStack(alignment: .bottom, spacing: 4) {
            ForEach(Array(parts.enumerated()), id: \.offset) { index, part in
                if isStillToWrite(part, at: index) {
                    Rectangle().fill(akarui.colors.muted).frame(width: 40, height: 2)
                } else {
                    JapaneseText(part.text, size: 40, color: color)
                }
            }
        }
    }

    private func isStillToWrite(_ part: WordPart, at index: Int) -> Bool {
        let kanjiBefore = parts.prefix(index).count(where: \.isDrawn)
        return part.isDrawn && kanjiBefore >= writtenCount && !isWhole
    }
}

/// The pad for one kanji of the word.
private struct KanjiPad: View {
    @Environment(\.revealInSession) private var revealInSession
    let context: QuestionContext
    /// Counts only the kanji that are drawn, from 0.
    let position: Int
    let finished: (JSONValue) -> Void
    @State private var drawing: DrawingState?

    private static let writingArea = "word-writing-area"

    var body: some View {
        // A stack, not a Group, so that the task starts before there is a drawing to show.
        VStack {
            if let drawing {
                DrawingPad(drawing: drawing) { judgedDrawing in
                    finished(judgedDrawing)
                }
            } else {
                WritingPaper()
            }
        }
        .frame(maxWidth: .infinity)
        .id(Self.writingArea)
        .task {
            await openPad()
        }
    }

    private func openPad() async {
        drawing = await context.state.attempt("Opening the writing pad") {
            try await context.state.engine.send("drawing.start", ["position": JSONValue(position)], as: DrawingState.self)
        }

        // On a small screen the pad would start below the edge, and drawing on it does not scroll the
        // page. The pad has to be laid out before it can be scrolled to.
        try? await Task.sleep(for: .milliseconds(50))
        revealInSession(Self.writingArea)
    }
}
