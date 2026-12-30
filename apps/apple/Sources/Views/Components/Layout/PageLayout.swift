import SwiftUI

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
                #if os(iOS)
                .font(.studyProgress)
                #else
                .font(.system(size: 13))
                .monospacedDigit()
                #endif
        }
    }
}

/// Lays out whole views in rows. Centre by default, or line previews up with a leading title.
struct CenteredFlowLayout: Layout {
    var spacing: CGFloat
    var lineSpacing: CGFloat
    var leadingAligned = false

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let rows = arrangeInRows(subviews, width: proposal.width ?? .infinity)
        let totalHeight = rows.map(\.height).reduce(0, +) + lineSpacing * CGFloat(max(0, rows.count - 1))
        let widestRow = rows.map(\.width).max() ?? 0
        return CGSize(width: proposal.width ?? widestRow, height: totalHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var rowTop = bounds.minY
        for row in arrangeInRows(subviews, width: bounds.width) {
            var itemLeft = leadingAligned ? bounds.minX : bounds.minX + (bounds.width - row.width) / 2
            for index in row.subviewIndexes {
                let size = fittingSize(of: subviews[index], width: bounds.width)
                let top = rowTop + (row.height - size.height) / 2
                subviews[index].place(at: CGPoint(x: itemLeft, y: top), proposal: ProposedViewSize(size))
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

    /// Measure at the intrinsic width first so adjoining buttons can share a line.
    /// A single long label (especially at Dynamic Type sizes) can wrap on its own line.
    private func fittingSize(of subview: LayoutSubview, width: CGFloat) -> CGSize {
        let ideal = subview.sizeThatFits(.unspecified)
        guard width > 0, ideal.width > width else { return ideal }
        return subview.sizeThatFits(ProposedViewSize(width: width, height: nil))
    }

    /// Fills each row with as many views as fit, in order.
    private func arrangeInRows(_ subviews: Subviews, width: CGFloat) -> [Row] {
        var rows: [Row] = []
        var currentRow = Row()

        for index in subviews.indices {
            let size = fittingSize(of: subviews[index], width: width)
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
