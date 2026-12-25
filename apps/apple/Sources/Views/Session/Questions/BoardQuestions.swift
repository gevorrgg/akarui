import SwiftUI

/// A tile to tap in the board questions: quiet, rounded, and clear about its state.
private struct BoardTile<Content: View>: View {
    @Environment(\.akarui) private var akarui
    @State private var isHovered = false
    var isChosen = false
    var isDone = false
    var isRight = false
    var isWrong = false
    var isEnabled = true
    var fillsWidth = false
    let tap: () -> Void
    @ViewBuilder let content: Content

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
        let colors = tileColors

        Button(action: tap) {
            content
                .padding(.horizontal, 14)
                .padding(.vertical, 10)
                .frame(maxWidth: fillsWidth ? .infinity : nil, minHeight: 52)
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
    @State private var mistaken: [String] = []
    @State private var chosenLeft: String?
    @State private var wrongRight: String?

    var body: some View {
        let pairsById = Dictionary(uniqueKeysWithValues: question.pairs.map { ($0.id, $0) })

        HStack(alignment: .top, spacing: 12) {
            VStack(spacing: 8) {
                ForEach(question.leftOrder, id: \.self) { id in
                    if let pair = pairsById[id] {
                        leftTile(pair)
                    }
                }
            }

            VStack(spacing: 8) {
                ForEach(question.rightOrder, id: \.self) { id in
                    if let pair = pairsById[id] {
                        rightTile(pair)
                    }
                }
            }
        }
    }

    private func leftTile(_ pair: MatchingPair) -> some View {
        BoardTile(isChosen: chosenLeft == pair.id, isDone: matched.contains(pair.id), isEnabled: !context.isAnswered, fillsWidth: true) {
            chosenLeft = pair.id
            wrongRight = nil
        } content: {
            if question.leftIsMarkup {
                Furigana(segments: FuriganaMarkup.parse(pair.left), size: 22, showsReadings: question.showsReadings)
            } else {
                JapaneseText(pair.left, size: 26)
            }
        }
    }

    private func rightTile(_ pair: MatchingPair) -> some View {
        BoardTile(isDone: matched.contains(pair.id), isWrong: wrongRight == pair.id, isEnabled: !context.isAnswered, fillsWidth: true) {
            chooseRight(pair.id)
        } content: {
            if question.rightIsJapanese {
                JapaneseText(pair.right, size: 22)
            } else {
                Text(pair.right).foregroundStyle(akarui.colors.ink).multilineTextAlignment(.center)
            }
        }
    }

    private func chooseRight(_ rightId: String) {
        guard let leftId = chosenLeft else {
            return
        }

        let isMatch = leftId == rightId

        guard isMatch else {
            if !mistaken.contains(leftId) {
                mistaken.append(leftId)
            }

            wrongRight = rightId
            return
        }

        matched.insert(leftId)
        chosenLeft = nil
        wrongRight = nil

        let hasMatchedAll = matched.count == question.pairs.count

        if hasMatchedAll {
            context.answer(Answers.pairing(mistakenPairIds: mistaken))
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
