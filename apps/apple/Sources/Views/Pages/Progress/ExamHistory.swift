import SwiftUI

/// The trend compares only exams with the same subject, filter, mode and question count.
struct ExamHistory: View {
    let records: [ExamRecord]
    @State private var expanded = false

    var body: some View {
        Heading("Exam history")
        ForEach(records.indices.prefix(expanded ? records.count : 4), id: \.self) { index in
            let record = records[index]
            HStack {
                VStack(alignment: .leading, spacing: 4) {
                    Text(record.category).font(.headline)
                    Text("\(record.date) · \(record.mode) · \(record.questionCount) questions")
                        .font(.callout).foregroundStyle(.secondary)
                }
                Spacer()
                VStack(alignment: .trailing, spacing: 4) {
                    Text(record.scoreText).font(.headline)
                    if !record.changeText.isEmpty { Text(record.changeText).foregroundStyle(.secondary) }
                }.monospacedDigit()
            }
        }
        if records.count > 4 {
            Button(expanded ? "Show less" : "Show all exams") { expanded.toggle() }
        }
    }
}
