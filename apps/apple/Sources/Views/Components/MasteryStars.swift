import SwiftUI

/// The stars of a character: one for each thing the learner can do with it, the others faint.
struct MasteryStars: View {
    @Environment(\.akarui) private var akarui
    let starCount: Int
    let mostStars: Int
    let size: CGFloat

    var body: some View {
        HStack(spacing: size * 0.1) {
            ForEach(0..<mostStars, id: \.self) { index in
                Image(systemName: "star.fill")
                    .scaledFont(size)
                    .foregroundStyle(index < starCount ? akarui.colors.accent : akarui.colors.ghost)
            }
        }
        .accessibilityElement()
        .accessibilityLabel(Self.spokenStars(starCount, of: mostStars))
    }

    /// How VoiceOver says the stars.
    static func spokenStars(_ starCount: Int, of mostStars: Int) -> String {
        "\(starCount) of \(mostStars) stars"
    }
}

/// The stars, and what is known and comes next.
struct MasteryStarsWithDescription: View {
    let mastery: Mastery

    var body: some View {
        VStack(spacing: 4) {
            MasteryStars(starCount: mastery.starCount, mostStars: mastery.mostStars, size: 18)
            MutedText(mastery.description, size: 13)
                .multilineTextAlignment(.center)
        }
        .frame(maxWidth: .infinity)
    }
}
