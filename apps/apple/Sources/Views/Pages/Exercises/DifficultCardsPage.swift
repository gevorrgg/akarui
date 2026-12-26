import SwiftUI

/// The row of the Exercises list that opens the difficult cards, with the number of marked ones.
struct DifficultCardsSection: View {
    let repeats: RepeatsState

    var body: some View {
        FormSection(title: "") {
            NavigationLink(value: ExercisesRoute.difficultCards) {
                HStack(spacing: 10) {
                    ExerciseIcon.difficultCards
                    RowLabel(title: "Difficult cards", detail: "Repeated more often, and often missed")
                        .frame(maxWidth: .infinity, alignment: .leading)
                    Text("\(repeats.practiceSymbols.count)")
                        .monospacedDigit()
                        .foregroundStyle(.secondary)
                }
            }
        }
    }
}

/// The difficult cards: those marked "Repeat more often", to practise now or to unmark, and those the
/// learner often misses, which the app suggests but never marks by itself.
struct DifficultCardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let repeats: RepeatsState

    var body: some View {
        Form {
            if !repeats.practiceSymbols.isEmpty {
                Button("Practise All Difficult Cards") { navigator.startSession(focus: SessionFocus(quickId: "difficult")) }
            }
            if !repeats.confused.isEmpty {
                Section("Often confused") {
                    ForEach(repeats.confused) { pair in
                        CompareCards(pair: pair)
                    }
                }
            }
            MarkedCardsSection(cards: repeats.marked) { card in repeatMoreOften(card, false) }
            OftenMissedCardsSection(cards: repeats.suggested) { card in repeatMoreOften(card, true) }
        }
        .akaruiForm()
        .toolbarHaze()
        .pageTitle("Difficult cards")
    }

    private func repeatMoreOften(_ card: DifficultCard, _ isRepeated: Bool) {
        let request: [String: JSONValue] = ["symbol": .string(card.symbol), "isRepeated": .bool(isRepeated)]

        Task {
            await state.attempt("Changing how often \(card.symbol) is repeated") {
                _ = try await state.engine.send("character.repeat-often", request)
                try await state.reloadAfterProgressChange()
            }
        }
    }
}

private struct MarkedCardsSection: View {
    @Environment(Navigator.self) private var navigator
    let cards: [DifficultCard]
    let unmark: (DifficultCard) -> Void

    var body: some View {
        if cards.isEmpty {
            FormSection(title: "Marked by you") {
                Text("No cards yet. Open a character you have met and switch on “Repeat more often”.")
                    .foregroundStyle(.secondary)
            }
        } else {
            FormSection(title: "Marked by you", footer: "These cards come back about twice as often.") {
                LaunchRow(icon: .difficultCards, title: "Practise these now", detail: "A session of only these cards", badge: nil) {
                    navigator.startSession(onlySymbols: cards.map(\.symbol))
                }

                ForEach(cards) { card in
                    DifficultCardRow(card: card, buttonLabel: "Remove") { unmark(card) }
                }
            }
        }
    }
}

private struct OftenMissedCardsSection: View {
    let cards: [DifficultCard]
    let mark: (DifficultCard) -> Void

    var body: some View {
        FormSection(title: "Frequently missed") {
            if cards.isEmpty {
                Text("Nothing here right now.")
                    .foregroundStyle(.secondary)
            }

            ForEach(cards) { card in
                DifficultCardRow(card: card, buttonLabel: "Repeat more often") { mark(card) }
            }
        }
    }
}

/// One card: pressed, it opens; the button at its end marks or unmarks it.
private struct DifficultCardRow: View {
    @Environment(Navigator.self) private var navigator
    let card: DifficultCard
    let buttonLabel: String
    let changeMark: () -> Void

    var body: some View {
        HStack(spacing: 10) {
            Button {
                navigator.open(character: card.symbol)
            } label: {
                HStack(spacing: 12) {
                    JapaneseText(card.symbol, size: 30)
                    RowLabel(title: card.meaning, detail: card.missText)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(HoverRowStyle())
            .accessibilityHint("Opens the card")

            Button(buttonLabel, action: changeMark)
                .buttonStyle(.borderless)
                .fixedSize()
                .accessibilityLabel("\(buttonLabel): \(card.symbol)")
        }
    }
}

/// Each card opens the real stroke animation; no invented visual mnemonics.
private struct CompareCards: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let pair: ConfusedPair
    @State private var showsStrokes = false
    @State private var models: [String: StrokePresentation] = [:]

    var body: some View {
        VStack(spacing: 12) {
            Text("Let’s compare · \(pair.count) mix-ups").foregroundStyle(.secondary)
            HStack {
                ForEach(pair.symbols.indices, id: \.self) { index in
                    VStack {
                        Button { navigator.open(character: pair.symbols[index]) } label: {
                            JapaneseText(pair.symbols[index], size: 52)
                        }
                        .buttonStyle(.plain)
                        Text(pair.labels[index])
                        SpeakerButton(text: pair.sounds[index], speak: state.speakIfAvailable)
                        if showsStrokes, let strokes = models[pair.symbols[index]] {
                            StrokeOrderView(strokes: strokes, size: 108)
                        }
                    }.frame(maxWidth: .infinity)
                }
            }
            Button(showsStrokes ? "Hide strokes" : "Compare strokes") { showsStrokes.toggle() }
                .buttonStyle(.borderless)
            Button("Practise Pair") { navigator.startSession(focus: SessionFocus(compare: pair.symbols)) }
                .buttonStyle(.bordered)
        }
        .padding(.vertical, 6)
        .task(id: showsStrokes) {
            if showsStrokes, models.isEmpty { await loadModels() }
        }
    }

    /// Do not fetch two complete cards for every row on page load. Present the models together
    /// so their first strokes begin at the same time, even on a cold content library.
    private func loadModels() async {
        var loaded: [String: StrokePresentation] = [:]
        for symbol in pair.symbols {
            let card = await state.attempt("Opening \(symbol)") {
                try await state.engine.send("character", ["symbol": .string(symbol)], as: CharacterDetail.self)
            }
            guard !Task.isCancelled, let card else { return }
            loaded[symbol] = card.strokes
        }
        models = loaded
    }
}
