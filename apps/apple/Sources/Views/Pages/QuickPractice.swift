import SwiftUI

/// With accessibility text, preserve the whole exercise name even if it needs its own row.
struct QuickPracticeGrid: View {
    @Environment(\.dynamicTypeSize) private var typeSize
    let pins: [PracticePin]

    var body: some View {
        PracticeGridLayout(columns: typeSize.isAccessibilitySize ? 1 : 2) {
            ForEach(pins) { PracticeButton(pin: $0) }
        }
    }
}

/// Measure every label at its final width before laying out the buttons. Unlike a lazy
/// grid, this also gives the second row the height needed by a long name in the first.
private struct PracticeGridLayout: Layout {
    let columns: Int
    private let gap: CGFloat = 12
    private var columnGaps: CGFloat { CGFloat(columns - 1) * gap }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard !subviews.isEmpty else { return .zero }
        let width: CGFloat
        if let proposed = proposal.width, proposed.isFinite {
            width = proposed
        } else {
            let widest = subviews.map { $0.sizeThatFits(.unspecified).width }.max() ?? 0
            width = widest * CGFloat(columns) + columnGaps
        }
        let tile = ProposedViewSize(width: max(0, width - columnGaps) / CGFloat(columns), height: nil)
        let height = subviews.map { $0.sizeThatFits(tile).height }.max() ?? 0
        let rows = (subviews.count + columns - 1) / columns
        return CGSize(width: width, height: CGFloat(rows) * height + CGFloat(rows - 1) * gap)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        guard !subviews.isEmpty else { return }
        let rows = (subviews.count + columns - 1) / columns
        let width = max(0, bounds.width - columnGaps) / CGFloat(columns)
        let height = max(0, bounds.height - CGFloat(rows - 1) * gap) / CGFloat(rows)
        for (position, button) in subviews.enumerated() {
            let left = bounds.minX + CGFloat(position % columns) * (width + gap)
            let top = bounds.minY + CGFloat(position / columns) * (height + gap)
            button.place(at: CGPoint(x: left, y: top), proposal: ProposedViewSize(width: width, height: height))
        }
    }
}

private struct PracticeButton: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    @State private var hovered = false
    @ScaledMetric private var minimumHeight: CGFloat = 68
    @ScaledMetric private var iconSize: CGFloat = 24
    let pin: PracticePin

    var body: some View {
        Button {
            navigator.startSession(focus: SessionFocus(quickId: pin.id))
        } label: {
            HStack(spacing: 10) {
                Image(systemName: pin.icon).font(.title3)
                    .foregroundStyle(akarui.colors.accent)
                    .frame(width: iconSize, height: iconSize)
                    .accessibilityHidden(true)
                Text(pin.name)
                    .font(.body.weight(.medium))
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: false, vertical: true)
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 10)
            .frame(maxWidth: .infinity, minHeight: minimumHeight, maxHeight: .infinity, alignment: .leading)
            .background(akarui.colors.surfaceTinted(by: hovered ? 0.08 : 0), in: RoundedRectangle(cornerRadius: Radius.card))
            .contentShape(RoundedRectangle(cornerRadius: Radius.card))
        }
        .onHover { hovered = $0 }
        .buttonStyle(PracticePress())
        .iPadPointerHighlight(radius: Radius.card)
        .disabled(!pin.available)
        .help(pin.available ? pin.name : "Requires a compatible script or Japanese voice")
    }
}

private struct PracticePress: ButtonStyle {
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .scaleEffect(configuration.isPressed && !reduceMotion ? 0.975 : 1)
            .opacity(!isEnabled ? 0.5 : configuration.isPressed ? 0.75 : 1)
            .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.1)), value: configuration.isPressed)
    }
}
