import SwiftUI

/// The design's point sizes, scaled with the learner's text size (Dynamic Type). Each size follows
/// the text style closest to it, so 13-point notes grow like footnotes and 22-point titles like
/// titles. At the default text size every size is exactly the one in the design.
struct ScaledSystemFont: ViewModifier {
    @ScaledMetric private var size: CGFloat
    private let weight: Font.Weight

    init(size: CGFloat, weight: Font.Weight) {
        _size = ScaledMetric(wrappedValue: size, relativeTo: Font.TextStyle.closest(to: size))
        self.weight = weight
    }

    func body(content: Content) -> some View {
        content.font(.system(size: size, weight: weight))
    }
}

extension View {
    /// The system font at a design size that still follows the learner's text size.
    func scaledFont(_ size: CGFloat, weight: Font.Weight = .regular) -> some View {
        modifier(ScaledSystemFont(size: size, weight: weight))
    }
}

extension Font {
    /// Mobile section labels stay subordinate to page titles and scale with Dynamic Type.
    #if os(iOS)
    static let studySection = Font.callout.weight(.semibold)
    static let librarySection = Font.headline
    static let lessonTopic = Font.footnote.weight(.semibold)
    /// Supporting counts share one Dynamic Type scale across the study pages.
    static let studyProgress = Font.footnote.monospacedDigit()
    static let statisticCaption = Font.footnote
    #else
    static let studySection = Font.headline
    static let librarySection = Font.title2.weight(.semibold)
    static let lessonTopic = Font.subheadline.weight(.semibold)
    static let studyProgress = Font.subheadline.monospacedDigit()
    static let statisticCaption = Font.caption
    #endif
}

extension Font.TextStyle {
    /// The text style whose default size is nearest to a design size (iOS default sizes).
    static func closest(to size: CGFloat) -> Font.TextStyle {
        switch size {
        case ..<12: return .caption2
        case ..<13: return .caption
        case ..<14: return .footnote
        case ..<16: return .subheadline
        case ..<17: return .callout
        case ..<19: return .body
        case ..<21: return .title3
        case ..<25: return .title2
        case ..<31: return .title
        default: return .largeTitle
        }
    }
}

/// Above this size a character is a display glyph: it keeps its size, as scaling it further would
/// only push the rest of the screen away.
let largestScaledCharacterSize: CGFloat = 48
