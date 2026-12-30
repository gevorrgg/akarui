import SwiftUI

/// One deck: what it is, Start Exercise and Add to Study, and its kanji in a centred grid, each with
/// its meaning and kun reading, outlined by how well it is known. A kanji opens the same character
/// page as everywhere else. A deck of the learner's own can also be edited and deleted.
struct DeckPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let id: String
    let openCharacter: (String) -> Void
    let openWord: (String) -> Void
    let whenChanged: () -> Void
    let whenDeleted: () -> Void
    @State private var deck: DeckDetail?
    @State private var isEditing = false
    @State private var isConfirmingDelete = false

    var body: some View {
        Group {
            if let deck {
                content(deck)
            } else {
                LoadingIndicator()
            }
        }
        .revealDestination(ready: deck != nil)
        .toolbarHaze()
        .softWindowTop()
        .navigationTitle(deck?.name ?? "")
        .toolbar {
            if let deck, deck.isCustom {
                ToolbarItem(placement: .primaryAction) {
                    EditOrDeleteMenu(edit: { isEditing = true }, delete: { isConfirmingDelete = true })
                }
            }
        }
        .task(id: "\(id)|\(state.progressVersion)|\(state.wordLessonsVersion)|\(state.marks.revision)") {
            await loadDeck()
        }
        .sheet(isPresented: $isEditing) {
            if let deck {
                DeckEditor(title: "Edit Lesson", deck: DeckEditor.Fields(of: deck)) { fields in
                    await save(fields.engineRequest, while: "Changing the lesson")
                }
            }
        }
        .confirmationDialog("Delete “\(deck?.name ?? "")”?", isPresented: $isConfirmingDelete) {
            Button("Delete", role: .destructive) { Task { await deleteDeck() } }
        } message: {
            Text("The cards and your progress with them stay.")
        }
    }

    private func content(_ deck: DeckDetail) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                DeckDescription(deck: deck)
                DeckActions(deck: deck) { add in
                    Task { await changeStudyList(add: add) }
                }

                if deck.count == 0 {
                    EmptyDeckMessage(script: deck.editor.label)
                } else if deck.script == "words" {
                    LessonVocabulary(deck: deck, open: openWord)
                } else {
                    DeckKanjiGrid(kanji: deck.kanji, kanaRowLengths: deck.kanaRowLengths,
                                  open: openCharacter, remove: characterRemoval(in: deck))
                    KnowledgeLegend(starsExplanation: deck.starsExplanation, showsOutlines: deck.hasStartedKanji)
                    LessonWords(words: deck.words)
                }
            }
            .frame(maxWidth: deck.script == "words" ? 710 : .infinity, alignment: .leading)
            #if os(iOS)
            .padding(.horizontal, 16)
            .padding(.vertical, 20)
            #else
            .padding(24)
            #endif
            .frame(maxWidth: .infinity)
        }
    }

    /// Only lessons made by the learner can be edited.
    private func characterRemoval(in deck: DeckDetail) -> ((String) -> Void)? {
        guard deck.isCustom else {
            return nil
        }
        return { symbol in removeCharacter(symbol) }
    }

    // MARK: - Talking to the engine

    private func loadDeck() async {
        let loaded = await state.attempt("Opening the lesson") {
            try await state.engine.send("deck", ["id": .string(id)], as: DeckDetail.self)
        }
        if let loaded, !Task.isCancelled {
            deck = loaded
        }
    }

    private func changeStudyList(add: Bool) async {
        let changed = await state.attempt(add ? "Adding the lesson to study" : "Removing the lesson from study") {
            try await state.engine.send("deck.study", ["id": .string(id), "add": .bool(add)], as: DeckDetail.self)
        }
        if let changed {
            deck = changed
            // My list is a session type: Learn and Exercises show it.
            state.sessionTypesChanged()
        }
    }

    /// - Returns: Whether the deck was saved.
    private func save(_ changes: [String: JSONValue], while action: String) async -> Bool {
        let saved = await state.attempt(action) {
            try await state.engine.send("deck.save", changes.merging(["id": .string(id)]) { change, _ in change }, as: DeckDetail.self)
        }
        guard let saved else {
            return false
        }
        deck = saved
        whenChanged()
        return true
    }

    private func removeCharacter(_ symbol: String) {
        guard let deck else {
            return
        }
        let remainingSymbols = deck.kanji.map(\.symbol).filter { $0 != symbol }.joined(separator: " ")
        Task { _ = await save(["symbols": .string(remainingSymbols)], while: "Removing \(symbol) from the lesson") }
    }

    private func deleteDeck() async {
        let isDeleted = await state.attempt("Deleting the lesson") {
            _ = try await state.engine.send("deck.delete", ["id": .string(id)])
            return true
        }
        if isDeleted == true {
            whenDeleted()
        }
    }
}

/// The deck's description and a count of its kanji by how well they are known.
private struct DeckDescription: View {
    @Environment(\.akarui) private var akarui
    let deck: DeckDetail

    private var summary: String {
        let size = deck.countText ?? "\(deck.count) kanji"
        let notStartedCount = deck.count - deck.learnedCount - deck.learningCount
        return "\(size) · \(deck.learnedCount) learned · \(deck.learningCount) learning · \(notStartedCount) not started"
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            if !deck.description.isEmpty {
                Text(deck.description)
                    .font(.title3)
                    .foregroundStyle(akarui.colors.ink)
            }
            Text(summary)
                #if os(iOS)
                .font(.subheadline)
                #endif
                .foregroundStyle(.secondary)
                .monospacedDigit()
        }
    }
}

/// Start only this lesson. Kanji lessons can also be added to or removed from My list.
private struct DeckActions: View {
    @Environment(Navigator.self) private var navigator
    let deck: DeckDetail
    /// Called with true to add the deck to the study list, false to take it out.
    let changeStudyList: (Bool) -> Void

    private var isPartlyInStudyList: Bool { deck.studyCount > 0 && !deck.isInStudy }

    var body: some View {
        WrappingRow(spacing: 12, lineSpacing: 8) {
            Button {
                practise(difficultOnly: false)
            } label: {
                Label(deck.actionLabel, systemImage: "play.fill")
            }
            .prominentAction()
            .help("Practise only this lesson")

            if !deck.difficultSymbols.isEmpty {
                Button(deck.script == "words" ? "Practise Difficult Words" : "Practise Difficult Characters") {
                    practise(difficultOnly: true)
                }
            }
            if deck.script == "kanji" {
                studyListButton
            }

            if isPartlyInStudyList {
                Text("\(deck.studyCount) of \(deck.count) already in My list")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
        .controlSize(.large)
        .disabled(deck.count == 0)
    }

    private func practise(difficultOnly: Bool) {
        if deck.script == "words" {
            navigator.startSession(focus: SessionFocus(wordDeckId: deck.id, difficultOnly: difficultOnly))
        } else {
            navigator.startSession(onlySymbols: difficultOnly ? deck.difficultSymbols : deck.kanji.map(\.symbol))
        }
    }

    private var studyListButton: some View {
        Button {
            changeStudyList(!deck.isInStudy)
        } label: {
            if deck.isInStudy {
                Label("Remove from Study", systemImage: "minus.circle")
            } else {
                Label("Add to Study", systemImage: "plus.circle")
            }
        }
        .buttonStyle(.bordered)
        .help(deck.isInStudy
              ? "Take these kanji out of what comes next. Progress stays."
              : "Learn these kanji next, in your ordinary sessions")
    }
}

/// The toolbar menu of a deck of the learner's own.
private struct EditOrDeleteMenu: View {
    let edit: () -> Void
    let delete: () -> Void

    var body: some View {
        Menu {
            Button("Edit Lesson…", action: edit)
            Button("Delete Lesson…", role: .destructive, action: delete)
        } label: {
            Label("Lesson", systemImage: "ellipsis.circle")
        }
        .help("Edit or delete this lesson")
        .accessibilityIdentifier("lesson-actions")
    }
}

private struct EmptyDeckMessage: View {
    let script: String

    var body: some View {
        ContentUnavailableView {
            Label("No \(script) Yet", systemImage: "character.book.closed")
        } description: {
            Text("Add \(script.lowercased()) to this lesson with Edit Lesson.")
        }
    }
}

/// Follow the deck order and route by canonical IDs, even when a spelling is one kanji.
private struct LessonVocabulary: View {
    let deck: DeckDetail
    let open: (String) -> Void

    var body: some View {
        LazyVStack(spacing: 8) {
            ForEach(deck.words.indices, id: \.self) { index in
                let word = deck.words[index]
                if deck.wordIds.indices.contains(index) {
                    let id = deck.wordIds[index]
                    let preview = WordPeek(id: id, text: word.text, reading: word.reading, meaning: word.meaning)
                    HStack {
                        WordPeekButton(word: preview, open: { open(id) }) {
                            VStack(alignment: .leading, spacing: 4) {
                                #if os(iOS)
                                JapaneseText(word.text, size: 20)
                                #else
                                Text(verbatim: word.text).font(.title3)
                                #endif
                                if !word.reading.isEmpty, word.reading != word.text {
                                    Text(verbatim: word.reading)
                                        #if os(iOS)
                                        .font(.subheadline)
                                        #endif
                                        .foregroundStyle(.secondary)
                                }
                                Text(verbatim: word.meaning)
                            }
                            .fixedSize(horizontal: false, vertical: true)
                            .multilineTextAlignment(.leading)
                            .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
                            .contentShape(Rectangle())
                        }
                        .accessibilityIdentifier("lesson.word." + word.text)
                        if let mark = word.mark { CardMarkButtons(mark: mark, spacing: 8) }
                    }
                    #if os(iOS)
                    if index + 1 < deck.words.count { Divider() }
                    #else
                    Divider()
                    #endif
                }
            }
        }
        #if os(iOS)
        .padding(16)
        .mobileContentCard()
        #endif
    }
}

/// Common words that use the kanji of the lesson, as on the page of a character.
private struct LessonWords: View {
    @Environment(AppState.self) private var state
    let words: [WordPresentation]

    var body: some View {
        if !words.isEmpty {
            VStack(alignment: .leading, spacing: 12) {
                #if os(iOS)
                Text("Words").font(.title3.bold()).accessibilityAddTraits(.isHeader)
                VStack(spacing: 8) {
                    ForEach(words.indices, id: \.self) { index in
                        if index > 0 { Divider() }
                        WordRow(word: words[index], speak: state.speakIfAvailable)
                    }
                }
                .padding(.horizontal, 16)
                .padding(.vertical, 8)
                .mobileContentCard()
                #else
                Heading("Words")

                ForEach(words, id: \.self) { word in
                    WordRow(word: word, speak: state.speakIfAvailable)
                }
                #endif
            }
        }
    }
}

/// What the stars under the kanji mean and, once some kanji have one, what their outlines mean.
/// Before any kanji of the lesson is studied there are no outlines, so explaining them would only puzzle.
private struct KnowledgeLegend: View {
    @Environment(\.akarui) private var akarui
    let starsExplanation: String
    let showsOutlines: Bool

    var body: some View {
        VStack(spacing: 8) {
            StarsLegendItem(explanation: starsExplanation)
            if showsOutlines {
                HStack(spacing: 16) {
                    LegendItem(color: akarui.colors.good, label: "Learned")
                    LegendItem(color: akarui.colors.accent.opacity(0.45), label: "Learning")
                }
            }
        }
        .frame(maxWidth: .infinity)
        .font(.callout)
        .foregroundStyle(.secondary)
        .accessibilityElement(children: .combine)
    }
}

private struct StarsLegendItem: View {
    @Environment(\.akarui) private var akarui
    let explanation: String

    var body: some View {
        HStack(spacing: 6) {
            Image(systemName: "star.fill")
                .foregroundStyle(akarui.colors.accent)
            Text(explanation)
                .multilineTextAlignment(.center)
        }
    }
}

private struct LegendItem: View {
    let color: Color
    let label: String

    var body: some View {
        HStack(spacing: 6) {
            RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(color, lineWidth: 2)
                .frame(width: 14, height: 14)
            Text(label)
        }
    }
}
