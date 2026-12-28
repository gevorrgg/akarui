import SwiftUI

/// Both kinds of material share this route, not a character-only count.
struct DifficultCardsSection: View {
    var body: some View {
        FormSection(title: "") {
            NavigationLink(value: ExercisesRoute.difficultCards) {
                HStack(spacing: 10) {
                    ExerciseIcon.difficultCards
                    RowLabel(title: "Difficult cards", detail: "Characters and words you flag or often miss")
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }
    }
}

/// Frequent misses and confusion pairs are suggestions, never an automatic flag.
struct DifficultCardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @State private var kind: CollectionKind = .character
    @State private var selected: CardCollection.Entry?
    @State private var repeats: RepeatsState?
    @State private var wordPractice: String?

    var body: some View {
        Form {
            FormSection(title: "") { CollectionKindPicker(kind: $kind) }
            if kind == .character {
                if let repeats {
                    characterSections(repeats)
                } else {
                    ProgressView()
                }
            } else {
                if let wordPractice {
                    Button("Practise All Difficult Words") {
                        navigator.startSession(focus: SessionFocus(quickId: wordPractice))
                    }
                }
                CollectionRows(kind: .word, filter: "marked", title: "Marked by you", selected: $selected)
                CollectionRows(kind: .word, filter: "missed", title: "Frequently missed", selected: $selected)
            }
        }
        .akaruiForm()
        .toolbarHaze()
        .pageTitle("Difficult cards")
        .navigationDestination(item: $selected) { entry in
            DictionaryWordPage(id: entry.id) { symbol in navigator.open(character: symbol) }
        }
        .task(id: "\(kind.rawValue)|\(state.progressVersion)|\(state.marks.revision)") {
            await state.attempt("Opening difficult cards") {
                if kind == .character {
                    let updated = try await state.engine.send("repeats", as: RepeatsState.self)
                    if !Task.isCancelled { repeats = updated }
                } else {
                    let request: [String: JSONValue] = ["kind": "word", "filter": "difficult", "limit": 1]
                    let collection = try await state.engine.send("collections", request, as: CardCollection.self)
                    if !Task.isCancelled { wordPractice = collection.total > 0 ? collection.quickId : nil }
                }
            }
        }
    }

    @ViewBuilder
    private func characterSections(_ repeats: RepeatsState) -> some View {
        if !repeats.practiceSymbols.isEmpty {
            Button("Practise All Difficult Characters") {
                navigator.startSession(focus: SessionFocus(quickId: "difficult-characters"))
            }
        }
        if !repeats.confused.isEmpty {
            Section("Often confused") {
                ForEach(repeats.confused) { pair in
                    CompareCards(pair: pair)
                }
            }
        }
        difficultSection("Marked by you", quickId: "marked-characters", cards: repeats.marked, empty: "Flag a card to practise it more often.")
        difficultSection("Frequently missed", quickId: "missed-characters", cards: repeats.suggested, empty: "Nothing here right now.")
    }

    private func difficultSection(_ title: String, quickId: String, cards: [DifficultCard], empty: String) -> some View {
        FormSection(title: title) {
            if cards.isEmpty {
                Text(empty).foregroundStyle(.secondary)
            } else {
                LaunchRow(icon: .difficultCards, title: "Practise these now", detail: "Only these characters", badge: nil) {
                    navigator.startSession(focus: SessionFocus(quickId: quickId))
                }
                ForEach(cards) { card in
                    HStack(spacing: 8) {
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
                        if let mark = card.mark { CardMarkButtons(mark: mark) }
                    }
                }
            }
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
