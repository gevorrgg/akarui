import SwiftUI

/// Japanese text with small readings above its kanji. A word stays together; a sentence wraps
/// between segments. The target of a question is in the accent colour.
struct Furigana: View {
    @Environment(\.akarui) private var akarui
    let segments: [FuriganaSegment]
    let size: CGFloat
    var showsReadings = true
    var hidesTargetReading = false
    var wraps = false

    var body: some View {
        if wraps {
            WrappingRow(spacing: 0) { segmentViews }
        } else {
            HStack(alignment: .bottom, spacing: 0) { segmentViews }
        }
    }

    @ViewBuilder private var segmentViews: some View {
        ForEach(Array(segments.enumerated()), id: \.offset) { _, segment in
            segmentView(segment)
        }
    }

    private func segmentView(_ segment: FuriganaSegment) -> some View {
        let readingIsHidden = hidesTargetReading && segment.isTarget
        let showsThisReading = showsReadings && !readingIsHidden
        let reading = showsThisReading ? (segment.reading ?? "") : ""
        let color = segment.isTarget ? akarui.colors.accent : akarui.colors.ink

        return VStack(spacing: 0) {
            Text(reading.isEmpty ? " " : reading)
                .font(akarui.characterFont(size: size * 0.45))
                .foregroundStyle(akarui.colors.muted)
            Text(segment.text)
                .font(akarui.characterFont(size: size))
                .fontWeight(segment.isTarget ? .semibold : .regular)
                .foregroundStyle(color)
        }
    }
}

/// Reads the furigana markup the engine uses in a few places: {漢字|かんじ} and [target].
enum FuriganaMarkup {
    static func parse(_ markup: String) -> [FuriganaSegment] {
        var segments: [FuriganaSegment] = []
        var isInsideTarget = false
        var plainText = ""
        var remaining = Substring(markup)

        func keepPlainText() {
            if plainText.isEmpty {
                return
            }

            segments.append(FuriganaSegment(text: plainText, reading: nil, isTarget: isInsideTarget))
            plainText = ""
        }

        while let character = remaining.first {
            if character == "[" || character == "]" {
                keepPlainText()
                isInsideTarget = character == "["
                remaining = remaining.dropFirst()
                continue
            }

            let isRubyStart = character == "{"
            let closingIndex = remaining.firstIndex(of: "}")
            let separatorIndex = remaining.firstIndex(of: "|")

            if isRubyStart, let closingIndex, let separatorIndex, separatorIndex < closingIndex {
                keepPlainText()
                let text = remaining[remaining.index(after: remaining.startIndex)..<separatorIndex]
                let reading = remaining[remaining.index(after: separatorIndex)..<closingIndex]
                segments.append(FuriganaSegment(text: String(text), reading: String(reading), isTarget: isInsideTarget))
                remaining = remaining[remaining.index(after: closingIndex)...]
                continue
            }

            plainText.append(character)
            remaining = remaining.dropFirst()
        }

        keepPlainText()
        return segments
    }
}

/// Lays its children out in lines, wrapping like text, centred.
struct WrappingRow: Layout {
    var spacing: CGFloat = 8
    var lineSpacing: CGFloat = 8
    /// Lines are centred, as under a character; lists of choices start at the leading edge.
    var isLeading = false
    /// In the reader one word can be wider than the entire column after transcription.
    /// Allow such a word to wrap inside its original hit target.
    var wrapsOversizedItems = false

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let lines = arrange(subviews, width: proposal.width ?? .infinity)
        let width = lines.map(\.width).max() ?? 0
        let height = lines.map(\.height).reduce(0, +) + lineSpacing * CGFloat(max(0, lines.count - 1))

        return CGSize(width: width, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let lines = arrange(subviews, width: bounds.width)
        var y = bounds.minY

        for line in lines {
            var x = isLeading ? bounds.minX : bounds.minX + (bounds.width - line.width) / 2

            for index in line.indices {
                let itemProposal = proposalForItem(in: bounds.width)
                let size = subviews[index].sizeThatFits(itemProposal)
                let lineBottom = y + line.height
                subviews[index].place(at: CGPoint(x: x, y: lineBottom - size.height), proposal: itemProposal)
                x += size.width + spacing
            }

            y += line.height + lineSpacing
        }
    }

    private func proposalForItem(in width: CGFloat) -> ProposedViewSize {
        wrapsOversizedItems && width.isFinite && width > 0
            ? ProposedViewSize(width: width, height: nil)
            : .unspecified
    }

    private struct Line {
        var indices: [Int] = []
        var width: CGFloat = 0
        var height: CGFloat = 0
    }

    private func arrange(_ subviews: Subviews, width availableWidth: CGFloat) -> [Line] {
        var lines: [Line] = []
        var line = Line()

        for index in subviews.indices {
            let size = subviews[index].sizeThatFits(proposalForItem(in: availableWidth))
            let widthWithThis = line.width + (line.indices.isEmpty ? 0 : spacing) + size.width
            let overflows = widthWithThis > availableWidth && !line.indices.isEmpty

            if overflows {
                lines.append(line)
                line = Line()
            }

            line.width += (line.indices.isEmpty ? 0 : spacing) + size.width
            line.height = max(line.height, size.height)
            line.indices.append(index)
        }

        if !line.indices.isEmpty {
            lines.append(line)
        }

        return lines
    }
}
