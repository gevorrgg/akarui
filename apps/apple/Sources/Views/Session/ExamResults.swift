import SwiftUI

/// Assessment results are separate from study. Only the explicit practice action begins teaching.
struct ExamResults: View {
    @Environment(Navigator.self) private var navigator
    let exam: ExamRecord
    let duration: String

    var body: some View {
        VStack(spacing: 12) {
            Text(exam.scoreText).font(.system(size: 48, weight: .semibold, design: .rounded)).monospacedDigit()
            Text("\(exam.rightCount) / \(exam.questionCount) correct · \(exam.questionCount - exam.rightCount) incorrect · \(duration)")
            if !exam.changeText.isEmpty { MutedText(exam.changeText + " vs previous exam") }
            ForEach(exam.skills, id: \.name) { skill in
                LabeledContent(skill.name, value: skill.scoreText).monospacedDigit()
            }
            HStack {
                if !exam.mistakes.isEmpty {
                    Button("Practice Mistakes") { navigator.startSession(focus: SessionFocus(examMistakes: true)) }
                }
                Button("Retake Exam") { navigator.startSession(focus: SessionFocus(retake: true)) }
            }.buttonStyle(.bordered)
            if !exam.mistakes.isEmpty {
                Heading("Mistakes")
                LazyVStack(spacing: 8) {
                    ForEach(exam.mistakes.indices, id: \.self) { index in
                        let miss = exam.mistakes[index]
                        Button { navigator.open(character: miss.symbol) } label: {
                            HStack(spacing: 14) {
                                JapaneseText(miss.symbol, size: 32)
                                VStack(alignment: .leading, spacing: 4) {
                                    Text("Correct: " + miss.correct)
                                    Text("Your answer: " + miss.answer).foregroundStyle(.secondary)
                                }
                                Spacer()
                                Image(systemName: "chevron.right").foregroundStyle(.secondary)
                            }
                            .contentShape(Rectangle())
                        }.buttonStyle(.plain)
                    }
                }
            }
        }.frame(maxWidth: 410)
    }
}
