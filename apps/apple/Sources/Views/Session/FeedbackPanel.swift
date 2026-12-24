import SwiftUI

/// What the engine made of the answer: right or not, why, the character to remember, and when it
/// comes back. Continue accepts the suggested rating; the others are there for those who want them.
struct FeedbackPanel: View {
    @Environment(\.akarui) private var akarui
    let feedback: Feedback
    let rate: (String) -> Void
    let openCharacter: (String) -> Void
    @State private var showsRatings = false

    var body: some View {
        let line = feedback.characterLine

        VStack(alignment: .leading, spacing: 6) {
            Text(feedback.headline)
                .scaledFont(20, weight: .semibold)
                .foregroundStyle(akarui.colors.tone(feedback.tone))

            Text("\(line.symbol)  \(line.meaning)  \(readingsText)")
                .font(akarui.characterFont(size: 17))
                .foregroundStyle(akarui.colors.ink)
                .padding(.vertical, 2)

            ForEach(explanations, id: \.self) { explanation in
                MutedText(explanation)
            }

            if !feedback.reason.isEmpty {
                MutedText(feedback.reason, size: 13)
            }

            WrappingRow(spacing: 8, lineSpacing: 8) {
                Button(continueLabel) { rate(feedback.suggestedRating) }
                    .buttonStyle(.primary)
                    .keyboardShortcut(.defaultAction)

                if showsRatings {
                    ForEach(otherRatings) { rating in
                        Button("\(rating.label) · \(rating.intervalText)") { rate(rating.rating) }
                            .buttonStyle(.quiet)
                    }
                } else if feedback.ratings.count > 1 {
                    Button("Rate it myself") { showsRatings = true }
                        .buttonStyle(.textAction)
                }

                Button("About \(line.symbol)") { openCharacter(line.symbol) }
                    .buttonStyle(.textAction)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.top, 6)
        }
        .padding(.horizontal, 22)
        .padding(.vertical, 18)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: Radius.card, style: .continuous).fill(akarui.colors.toneSoft(feedback.tone)))
    }

    private var readingsText: String {
        let readings = feedback.characterLine.readings.map { reading in reading.stem + reading.okurigana }
        return readings.joined(separator: " · ")
    }

    private var explanations: [String] {
        let candidates = [feedback.note, feedback.confusionText, feedback.trapAdvice]
        return candidates.filter { !$0.isEmpty }
    }

    private var otherRatings: [RatingChoice] {
        feedback.ratings.filter { rating in rating.rating != feedback.suggestedRating }
    }

    private var continueLabel: String {
        let suggested = feedback.ratings.first { rating in rating.rating == feedback.suggestedRating }

        guard let suggested else {
            return "Continue"
        }

        return "Continue · \(suggested.intervalText)"
    }
}
