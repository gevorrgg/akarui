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
                isExam: context.step.isExam,
                color: context.isRight ? akarui.colors.good : akarui.colors.ink
            )
            if !context.step.isExam, !question.reading.isEmpty { reading }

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

/// Never put a submitted exam character in the view tree, even for VoiceOver.
/// Its neutral line indicates only that an attempt has been submitted.
enum WrittenPartLabel: Equatable {
    case text(String)
    case blank(submitted: Bool)

    init(part: WordPart, submitted: Bool, isExam: Bool, answered: Bool) {
        if part.isDrawn && !answered && (isExam || !submitted) {
            self = .blank(submitted: submitted)
        } else {
            self = .text(part.text)
        }
    }
}

/// The kana and the kanji written so far, with a blank for each kanji still to write.
private struct WordSoFar: View {
    @Environment(\.akarui) private var akarui
    let parts: [WordPart]
    let writtenCount: Int
    let isWhole: Bool
    let isExam: Bool
    let color: Color

    var body: some View {
        HStack(alignment: .bottom, spacing: 4) {
            ForEach(Array(parts.enumerated()), id: \.offset) { index, part in
                let submitted = parts.prefix(index).count(where: \.isDrawn) < writtenCount
                switch WrittenPartLabel(part: part, submitted: submitted, isExam: isExam, answered: isWhole) {
                case .text(let text):
                    JapaneseText(text, size: 40, color: color)
                case .blank(let submitted):
                    Rectangle().fill(akarui.colors.muted.opacity(submitted ? 0.35 : 1))
                        .frame(width: 40, height: 2)
                        .accessibilityElement(children: .ignore)
                        .accessibilityLabel(submitted ? "Character submitted" : "Blank character")
                }
            }
        }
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
        guard let prepared = await context.openWritingPad(position: position), !Task.isCancelled else { return }
        drawing = prepared

        // On a small screen the pad would start below the edge, and drawing on it does not scroll the
        // page. The pad has to be laid out before it can be scrolled to.
        try? await Task.sleep(for: .milliseconds(50))
        if !Task.isCancelled { revealInSession(Self.writingArea) }
    }
}
