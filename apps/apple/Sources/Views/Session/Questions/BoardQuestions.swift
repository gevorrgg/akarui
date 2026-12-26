import SwiftUI

/// A tile to tap in the board questions: quiet, rounded, and clear about its state.
struct BoardTile<Content: View>: View {
    @Environment(\.akarui) private var akarui
    @State private var isHovered = false
    var isChosen = false
    var isDone = false
    var isCommitted = false
    var isRight = false
    var isWrong = false
    var isEnabled = true
    var fillsCell = false
    let tap: () -> Void
    @ViewBuilder let content: Content

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
        let colors = tileColors

        Button(action: tap) {
            content
                .padding(.horizontal, 14)
                .padding(.vertical, 10)
                .frame(minWidth: fillsCell ? 0 : nil, maxWidth: fillsCell ? .infinity : nil,
                       minHeight: 52, maxHeight: fillsCell ? .infinity : nil)
                .background(shape.fill(colors.background))
                .overlay(shape.strokeBorder(colors.edge, lineWidth: 1.5))
                .contentShape(shape)
        }
        .buttonStyle(.plain)
        .disabled(!isEnabled || isDone)
        .opacity(isDone ? 0.6 : 1)
        .onHover { isInside in isHovered = isInside }
        .animation(akarui.animation(.easeOut(duration: 0.15)), value: isHovered)
    }

    private var tileColors: (background: Color, edge: Color) {
        if isWrong {
            return (akarui.colors.missedSoft, akarui.colors.missed)
        }

        if isCommitted { return (akarui.colors.accentSoft, akarui.colors.accent) }

        if isDone || isRight {
            return (akarui.colors.goodSoft, akarui.colors.good)
        }

        if isChosen {
            return (akarui.colors.accentSoft, akarui.colors.accent)
        }

        let hoverTint = isHovered && isEnabled ? 0.07 : 0
        return (akarui.colors.surfaceTinted(by: hoverTint), akarui.colors.ghost)
    }
}

/// Match each item on the left with its partner on the right; every wrong try is remembered.
struct PairingView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let question: Question.Pairing
    @State private var matched: Set<String> = []
    @State private var usedRight: Set<String> = []
    @State private var mistaken: [String] = []
    @State private var mistakenAnswers: [String: String] = [:]
    @State private var chosenLeft: String?
    @State private var wrongRight: String?

    var body: some View {
        let pairsById = Dictionary(uniqueKeysWithValues: question.pairs.map { ($0.id, $0) })

        VStack(spacing: 8) {
            ForEach(question.leftOrder.indices, id: \.self) { row in
                if let left = pairsById[question.leftOrder[row]], let right = pairsById[question.rightOrder[row]] {
                    PairingRow {
                        leftTile(left)
                        rightTile(right)
                    }
                }
            }
        }
        .lineLimit(nil)
        .multilineTextAlignment(.center)
    }

    private func leftTile(_ pair: MatchingPair) -> some View {
        BoardTile(isChosen: chosenLeft == pair.id, isDone: matched.contains(pair.id), isCommitted: committed(pair.id, in: matched), isWrong: context.isAnswered && mistaken.contains(pair.id), isEnabled: !context.isAnswered, fillsCell: true) {
            chosenLeft = pair.id
            wrongRight = nil
        } content: {
            if question.leftIsMarkup {
                let segments = FuriganaMarkup.parse(pair.left)
                if question.showsReadings && segments.contains(where: { $0.reading != nil }) {
                    Furigana(segments: segments, size: 22, wraps: true)
                } else {
                    // A kana word can be a single long segment. Let Text break it between signs.
                    JapaneseText(segments.map(\.text).joined(), size: 22)
                }
            } else {
                JapaneseText(pair.left, size: 26)
            }
        }
    }

    private func rightTile(_ pair: MatchingPair) -> some View {
        BoardTile(isDone: usedRight.contains(pair.id), isCommitted: committed(pair.id, in: usedRight), isWrong: wrongRight == pair.id, isEnabled: !context.isAnswered, fillsCell: true) {
            chooseRight(pair.id)
        } content: {
            if question.rightIsJapanese {
                JapaneseText(pair.right, size: 22)
            } else {
                Text(pair.right).foregroundStyle(akarui.colors.ink).multilineTextAlignment(.center)
            }
        }
    }

    private func committed(_ id: String, in used: Set<String>) -> Bool {
        context.step.isExam && !context.isAnswered && used.contains(id)
    }

    private func chooseRight(_ rightId: String) {
        guard let leftId = chosenLeft else {
            return
        }

        let isMatch = leftId == rightId

        if !isMatch {
            if !mistaken.contains(leftId) {
                mistaken.append(leftId)
                mistakenAnswers[leftId] = question.pairs.first { $0.id == rightId }?.right
            }

            if !context.step.isExam {
                wrongRight = rightId
                return
            }
        }

        // In an exam each tile is committed exactly once, even when the match was wrong.
        usedRight.insert(rightId)
        matched.insert(leftId)
        chosenLeft = nil
        wrongRight = nil

        let hasMatchedAll = matched.count == question.pairs.count

        if hasMatchedAll {
            context.answer(Answers.pairing(mistakenPairIds: mistaken, mistakenAnswers: mistakenAnswers))
        }
    }
}

/// Split the available width first. A long label can make its row taller, never its column wider.
struct PairingRow: Layout {
    private let gap: CGFloat = 12

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let width: CGFloat
        if let offered = proposal.width, offered.isFinite {
            width = offered
        } else {
            let widest = subviews.map { $0.sizeThatFits(.unspecified).width }.max() ?? 0
            width = 2 * widest + gap
        }
        let tile = ProposedViewSize(width: max(0, width - gap) / 2, height: nil)
        let height = subviews.map { $0.sizeThatFits(tile).height }.max() ?? 0
        return CGSize(width: width, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let width = max(0, bounds.width - gap) / 2
        let tile = ProposedViewSize(width: width, height: bounds.height)
        for (column, view) in subviews.enumerated() {
            let left = bounds.minX + CGFloat(column) * (width + gap)
            view.place(at: CGPoint(x: left, y: bounds.minY), proposal: tile)
        }
    }
}

/// Build the answer from tiles: the parts of a kanji, or the kana of a reading in order.
struct TilesView: View {
    let context: QuestionContext
    let question: Question.Tiles
    @State private var placed: [Int] = []

    var body: some View {
        PromptView(context: context, prompt: question.prompt)

        // The answer so far; tapping a placed tile puts it back.
        WrappingRow(spacing: 8, lineSpacing: 8) {
            ForEach(placed, id: \.self) { tileIndex in
                BoardTile(isChosen: true, isRight: context.isRight, isEnabled: !context.isAnswered) {
                    placed.removeAll { $0 == tileIndex }
                } content: {
                    TileLabel(context: context, question: question, tile: question.tiles[tileIndex])
                }
            }
        }
        .frame(maxWidth: .infinity, minHeight: 60)

        if missedTheParts {
            JapaneseText(question.solution.joined(separator: " + "), size: 22)
        }

        if !context.isAnswered {
            tilesToPlace

            Button("Check") { context.answer(Answers.tiles(placed.map { question.tiles[$0] })) }
                .buttonStyle(.primary)
                .disabled(placed.isEmpty)
                .keyboardShortcut(.defaultAction)
        }
    }

    /// The parts of a kanji are not in the panel below, which names the kanji itself.
    private var missedTheParts: Bool { question.showsComponentNames && context.isMissed }

    private var tilesToPlace: some View {
        WrappingRow(spacing: 8, lineSpacing: 8) {
            ForEach(Array(question.tiles.enumerated()), id: \.offset) { index, tile in
                BoardTile(isDone: placed.contains(index)) {
                    placed.append(index)
                } content: {
                    TileLabel(context: context, question: question, tile: tile)
                }
            }
        }
        .frame(maxWidth: .infinity)
    }
}

private struct TileLabel: View {
    let context: QuestionContext
    let question: Question.Tiles
    let tile: String

    var body: some View {
        VStack(spacing: 2) {
            JapaneseText(tile, size: 26)

            if question.showsComponentNames {
                let name = context.findComponentName(tile)

                if !name.isEmpty {
                    MutedText(name, size: 11)
                }
            }
        }
    }
}

/// Read a short passage and find, one by one, the kanji with each meaning.
struct PassageView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let question: Question.Passage
    @State private var found: [String: String] = [:]

    private var currentGoal: PassageGoal? {
        let goalIndex = found.count
        return goalIndex < question.goals.count ? question.goals[goalIndex] : nil
    }

    var body: some View {
        if let currentGoal, !context.isAnswered {
            Text("Find: \(currentGoal.meaning)")
                .scaledFont(20)
                .foregroundStyle(akarui.colors.accent)
                .multilineTextAlignment(.center)
        }

        ForEach(Array(question.lines.enumerated()), id: \.offset) { _, line in
            WrappingRow(spacing: 0, lineSpacing: 6) {
                ForEach(Array(letters(of: line).enumerated()), id: \.offset) { _, letter in
                    PassageLetter(letter: letter.text, isTappable: letter.isTappable, isFound: found.values.contains(letter.text)) {
                        choose(letter.text)
                    }
                }
            }
            .frame(maxWidth: .infinity)

            if context.isAnswered {
                MutedText(line.translation).multilineTextAlignment(.center)
            }
        }
    }

    private struct Letter {
        let text: String
        let isTappable: Bool
    }

    /// Every character of the line on its own; only those in kanji segments can be tapped.
    private func letters(of line: PassageLine) -> [Letter] {
        var letters: [Letter] = []

        for segment in line.segments {
            let isTappable = segment.reading != nil && !context.isAnswered

            for character in segment.text {
                letters.append(Letter(text: String(character), isTappable: isTappable))
            }
        }

        return letters
    }

    private func choose(_ letter: String) {
        guard let goal = currentGoal else {
            return
        }

        found[goal.symbol] = letter

        let hasFoundAll = found.count == question.goals.count

        if hasFoundAll {
            context.answer(Answers.passage(found))
        }
    }
}

private struct PassageLetter: View {
    @Environment(\.akarui) private var akarui
    let letter: String
    let isTappable: Bool
    let isFound: Bool
    let tap: () -> Void

    var body: some View {
        Button(action: tap) {
            VStack(spacing: 2) {
                Text(letter)
                    .font(akarui.characterFont(size: 28))
                    .foregroundStyle(isFound ? akarui.colors.accent : akarui.colors.ink)
                Rectangle()
                    .fill(isTappable ? akarui.colors.ghost : .clear)
                    .frame(height: 2)
            }
            .padding(.horizontal, 1)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!isTappable)
    }
}
