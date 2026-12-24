import SwiftUI

extension View {
    /// Places controls above a scrolling list that the list passes under. On iOS 26 and macOS 26
    /// the list fades out beneath them, as it does beneath the toolbar, instead of being cut off at
    /// a hard edge.
    @ViewBuilder
    func softTopBar(@ViewBuilder _ bar: () -> some View) -> some View {
        if #available(iOS 26, macOS 26, *) {
            safeAreaBar(edge: .top, content: bar)
        } else {
            safeAreaInset(edge: .top, content: bar)
        }
    }
}

extension AnyTransition {
    /// Content that slides in like the next slide of a presentation: from the right when moving
    /// forward through the choices, from the left when moving back, fading as it moves.
    /// - Parameters:
    ///   - movesForward: Whether the new choice comes after the old one.
    ///   - usesAnimations: False when the learner turned animations off: then nothing moves.
    static func nextSlide(movesForward: Bool, usesAnimations: Bool) -> AnyTransition {
        guard usesAnimations else {
            return .identity
        }
        let distance: CGFloat = 48
        let entering = AnyTransition.offset(x: movesForward ? distance : -distance).combined(with: .opacity)
        let leaving = AnyTransition.offset(x: movesForward ? -distance : distance).combined(with: .opacity)
        return .asymmetric(insertion: entering, removal: leaving)
    }
}

/// "12 of 79 learned", the learned number a little brighter; on Cards and on Decks.
struct LearnedCountLine: View {
    @Environment(\.akarui) private var akarui
    let learned: Int?
    let total: Int?

    var body: some View {
        if let learned, let total, total > 0 {
            (Text("\(learned)").foregroundStyle(akarui.colors.ink).fontWeight(.semibold)
                + Text(" of \(total) learned").foregroundStyle(akarui.colors.muted))
                .font(.system(size: 13))
                .monospacedDigit()
        }
    }
}

/// Lays its views out in rows as wide as it is given, each row centred, so that a last row that is
/// not full sits in the middle rather than at the left.
struct CenteredFlowLayout: Layout {
    var spacing: CGFloat
    var lineSpacing: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let rows = arrangeInRows(subviews, width: proposal.width ?? .infinity)
        let totalHeight = rows.map(\.height).reduce(0, +) + lineSpacing * CGFloat(max(0, rows.count - 1))
        let widestRow = rows.map(\.width).max() ?? 0
        return CGSize(width: proposal.width ?? widestRow, height: totalHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var rowTop = bounds.minY
        for row in arrangeInRows(subviews, width: bounds.width) {
            var itemLeft = bounds.minX + (bounds.width - row.width) / 2
            for index in row.subviewIndexes {
                let size = subviews[index].sizeThatFits(.unspecified)
                subviews[index].place(at: CGPoint(x: itemLeft, y: rowTop), proposal: ProposedViewSize(size))
                itemLeft += size.width + spacing
            }
            rowTop += row.height + lineSpacing
        }
    }

    private struct Row {
        var subviewIndexes: [Int] = []
        var width: CGFloat = 0
        var height: CGFloat = 0
    }

    /// Fills each row with as many views as fit, in order.
    private func arrangeInRows(_ subviews: Subviews, width: CGFloat) -> [Row] {
        var rows: [Row] = []
        var currentRow = Row()

        for index in subviews.indices {
            let size = subviews[index].sizeThatFits(.unspecified)
            let widthWithThisView = currentRow.subviewIndexes.isEmpty ? size.width : currentRow.width + spacing + size.width

            if widthWithThisView > width, !currentRow.subviewIndexes.isEmpty {
                rows.append(currentRow)
                currentRow = Row(subviewIndexes: [index], width: size.width, height: size.height)
            } else {
                currentRow.subviewIndexes.append(index)
                currentRow.width = widthWithThisView
                currentRow.height = max(currentRow.height, size.height)
            }
        }

        if !currentRow.subviewIndexes.isEmpty {
            rows.append(currentRow)
        }
        return rows
    }
}
