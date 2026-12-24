import SwiftUI

/// The last months as small squares, one per day, darker for more answers; and the streak under it.
struct ActivitySquaresView: View {
    @Environment(\.akarui) private var akarui
    let activity: ActivitySquares
    /// Smaller where the screen is short, so that the page fits without scrolling.
    var square: CGFloat = 11
    var gap: CGFloat = 3

    var body: some View {
        VStack(spacing: 8) {
            Canvas { context, _ in
                drawSquares(in: &context)
            }
            .frame(width: (square + gap) * CGFloat(activity.weeks.count), height: (square + gap) * 7)
            .accessibilityLabel(activity.streakText)
            .accessibilityIdentifier("Activity")

            MutedText(activity.streakText)
        }
    }

    private func drawSquares(in context: inout GraphicsContext) {
        let shades = akarui.colors.activityShades
        let step = square + gap

        for (weekIndex, week) in activity.weeks.enumerated() {
            for (dayIndex, day) in week.enumerated() {
                let shadeIndex = min(max(day.shade, 0), shades.count - 1)
                let rectangle = CGRect(x: CGFloat(weekIndex) * step, y: CGFloat(dayIndex) * step, width: square, height: square)
                let shape = Path(roundedRect: rectangle, cornerRadius: square * 0.25)

                context.fill(shape, with: .color(shades.isEmpty ? akarui.colors.ghost : shades[shadeIndex]))
            }
        }
    }
}
