import SwiftUI

/// The line where a display folds (iPhone Duo's inner display), as it crosses a view.
enum Fold: Equatable {
    /// A line from top to bottom: the parts go side by side.
    case vertical
    /// A line from side to side: the parts go one above the other.
    case horizontal

    /// The fold through the first active division region, from its frame: a region taller than it
    /// is wide runs from top to bottom. No region, or an empty one, means no fold.
    static func across(_ regionFrames: [CGRect]) -> Fold? {
        guard let frame = regionFrames.first else {
            return nil
        }

        return frame.height >= frame.width ? .vertical : .horizontal
    }

    /// The direction ArrangementView splits in to keep each part on its own side of the fold.
    var splitAxes: Axis.Set {
        self == .vertical ? .horizontal : .vertical
    }
}

/// Reads whether the display folds across this view. Only the system's own reserved regions are
/// used (iOS 27.1 and later); everywhere else, and on displays without a fold, there is none and
/// the content lays itself out as it always does.
struct FoldReader<Content: View>: View {
    @ViewBuilder let content: (Fold?) -> Content

    var body: some View {
        if #available(iOS 27.1, macOS 27.1, *) {
            GeometryReader { proxy in
                let regions = proxy.reservedRegions(kind: .division).filter(\.isActive)
                content(Fold.across(regions.map(\.frame)))
            }
        } else {
            content(nil)
        }
    }
}

/// Two related parts of a screen, each on its own side of the fold, as the iPhone Duo guidelines
/// ask: nothing the learner reads or touches lies across the hinge.
struct FoldSplit<Primary: View, Secondary: View>: View {
    let fold: Fold
    @ViewBuilder let primary: Primary
    @ViewBuilder let secondary: Secondary

    var body: some View {
        if #available(iOS 27.1, macOS 27.1, *) {
            ArrangementView {
                primary
            } secondary: {
                secondary
            }
            .arrangementViewStyle(.split.axes(fold.splitAxes))
        } else {
            // Never reached: there is no fold before iOS 27.1.
            VStack(spacing: 0) {
                primary
                secondary
            }
        }
    }
}
