import SwiftUI

/// What stands below an answered question. A right answer needs nothing but Continue: the question
/// itself shows it in green. After a miss: the correct answer with its sound, one line of
/// explanation, and for typed answers "I was right".
struct FeedbackPanel: View {
    let feedback: Feedback
    /// Nil when the device has no Japanese voice.
    let speak: ((String) -> Void)?
    /// Goes on; true when the learner says the typed answer was right after all.
    let goOn: (_ wasRight: Bool) -> Void

    var body: some View {
        if feedback.isPassed {
            ContinueButton(goOn: goOn)
        } else {
            MissPanel(feedback: feedback, speak: speak, goOn: goOn)
        }
    }
}

private struct MissPanel: View {
    @Environment(\.akarui) private var akarui
    let feedback: Feedback
    let speak: ((String) -> Void)?
    let goOn: (_ wasRight: Bool) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            CorrectAnswerRow(answer: feedback.correctAnswer, speak: speak)

            if !feedback.explanation.isEmpty {
                Text(feedback.explanation)
                    .scaledFont(16)
                    .foregroundStyle(akarui.colors.ink)
                    .fixedSize(horizontal: false, vertical: true)
            }

            WrappingRow(spacing: 8, lineSpacing: 8) {
                if feedback.canBeOverruled {
                    Button("I was right") { goOn(true) }
                        .buttonStyle(.quiet)
                }

                ContinueButton(goOn: goOn)
            }
            .frame(maxWidth: .infinity, alignment: .trailing)
        }
        .padding(.horizontal, 22)
        .padding(.vertical, 18)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: Radius.card, style: .continuous).fill(akarui.colors.surface))
    }
}

/// The word or character, its reading and meaning, and a speaker.
private struct CorrectAnswerRow: View {
    @Environment(\.akarui) private var akarui
    let answer: CorrectAnswer
    let speak: ((String) -> Void)?

    var body: some View {
        HStack(spacing: 14) {
            JapaneseText(answer.text, size: 36)

            VStack(alignment: .leading, spacing: 2) {
                if !answer.reading.isEmpty {
                    JapaneseText(answer.reading, size: 17)
                }

                Text(answer.meaning)
                    .scaledFont(17, weight: .semibold)
                    .foregroundStyle(akarui.colors.ink)
            }
            .frame(maxWidth: .infinity, alignment: .leading)

            SpeakerButton(text: answer.speech, speak: speak)
        }
    }
}

/// Also pressed by Return.
private struct ContinueButton: View {
    let goOn: (_ wasRight: Bool) -> Void

    var body: some View {
        Button("Continue") { goOn(false) }
            .buttonStyle(.primary)
            .keyboardShortcut(.defaultAction)
    }
}

/// Keep multi-card actions inside the question's scroll area. Feedback and Continue
/// remain reachable at the bottom even when the matching set has many long words.
struct ReviewedTargets: View {
    let targets: [MarkedTarget]

    var body: some View {
        WrappingRow(spacing: 16, lineSpacing: 6) {
            ForEach(targets) { target in
                HStack(spacing: 6) {
                    Text(verbatim: target.text).font(.title3)
                    CardMarkButtons(mark: target.mark)
                }
                .accessibilityElement(children: .contain)
                .accessibilityLabel(Text(verbatim: target.text))
            }
        }
    }
}
