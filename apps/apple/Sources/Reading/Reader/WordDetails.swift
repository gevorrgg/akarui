import SwiftUI

/// What a clicked word is: its dictionary form, reading, part of speech and meaning, and each of
/// its kanji with its meaning, how well the learner knows it, and Add to My List.
struct WordDetails: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.dismiss) private var dismiss
    @State private var practiceWords: [String] = []
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let piece: ReadingPiece
    let openCharacter: (String) -> Void
    @State private var word: ReadingVocabulary?
    @State private var mark: CardMark?
    /// The character pages of the word's kanji that AKARUI teaches.
    @State private var kanjiDetails: [String: CharacterDetail] = [:]
    @State private var kanjiNotTaught: Set<String> = []

    /// The word's kanji that have a character page and can be studied.
    private var studyableKanji: [String] {
        piece.kanji.filter { kanjiDetails[$0] != nil }
    }

    var body: some View {
        // Fit short entries at their natural height. Long meanings and multiple
        // kanji scroll inside the popover or half-height phone sheet.
        ViewThatFits(in: .vertical) {
            details.fixedSize(horizontal: false, vertical: true)
            ScrollView { details }.frame(idealHeight: 400)
        }
        #if os(macOS)
        .frame(width: 360, alignment: .leading)
        #else
        .frame(minWidth: 280, idealWidth: 360, maxWidth: .infinity, alignment: .topLeading)
        #endif
        .task(id: piece.id) { await loadDetails() }
    }

    private var details: some View {
        VStack(alignment: .leading, spacing: 12) {
            wordHeading

            if let word {
                WordMeaning(word: word, writtenAs: piece.text)
            }

            HStack {
                if mark != nil || !practiceWords.isEmpty {
                    Button("Practise Word") {
                        dismiss()
                        let focus = mark.map { SessionFocus(wordId: $0.id) } ?? SessionFocus(words: practiceWords)
                        navigator.startSession(focus: focus)
                    }
                }
                if let mark {
                    Spacer(minLength: 0)
                    CardMarkButtons(mark: mark, spacing: 8)
                }
            }
            if let mark, let word {
                AddWordToLesson(wordId: mark.id, text: word.lemma)
            }
            ForEach(piece.kanji, id: \.self) { symbol in
                KanjiOfWordRow(
                    symbol: symbol,
                    detail: kanjiDetails[symbol],
                    isNotTaught: kanjiNotTaught.contains(symbol),
                    toggleMyList: { Task { await toggleMyList(symbol) } },
                    open: { openCharacter(symbol) }
                )
            }

            if studyableKanji.count > 1 {
                Button {
                    Task { await addAllToMyList(studyableKanji) }
                } label: {
                    Label("Add All to My List", systemImage: "plus.circle")
                }
                .disabled(studyableKanji.allSatisfy { kanjiDetails[$0]?.isListed == true })
            }
        }
        .padding(16)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    /// The word's dictionary form, its reading when that differs, and a button that says it.
    private var wordHeading: some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            Text(word?.lemma ?? piece.text)
                .font(akarui.characterFont(size: 28))
                .foregroundStyle(akarui.colors.ink)
                .textSelection(.enabled)

            if let reading = word?.reading, reading != word?.lemma {
                Text(reading).font(akarui.characterFont(size: 16)).foregroundStyle(.secondary)
            }

            Spacer()

            if state.speech.isAvailable {
                Button { state.speak(piece.text) } label: { Image(systemName: "speaker.wave.2") }
                    .buttonStyle(.borderless)
                    .help("Say it")
                    .accessibilityLabel("Say \(piece.text)")
            }
        }
    }

    // MARK: - Loading and changing

    private func loadDetails() async {
        mark = nil
        word = nil
        practiceWords = []
        kanjiDetails = [:]
        kanjiNotTaught = []
        if let id = piece.vocabularyId, let library = reading.library {
            word = try? await library.vocabulary(id: id)
            // An inflected spelling, or the first kanji of a word, is not its dictionary identity.
            if let word {
                var lookup: [String: JSONValue] = ["kind": "word", "text": .string(word.lemma)]
                if let reading = word.reading { lookup["reading"] = .string(reading) }
                let result = await state.attempt("Looking up word marks") {
                    try await state.engine.send("marks.get", lookup, as: MarkLookup.self)
                }
                guard !Task.isCancelled else { return }
                mark = result?.mark
            }
            let arguments = ["words": JSONValue([word?.lemma ?? piece.text])]
            practiceWords = (try? await state.engine.send("reading.practice", arguments, as: PracticeWords.self))?.words ?? []
        }

        for symbol in piece.kanji {
            let isTaught = (try? await reading.library?.isAkaruiKanji(symbol)) ?? false
            guard isTaught else {
                kanjiNotTaught.insert(symbol)
                continue
            }

            if let detail = try? await state.engine.send("character", ["symbol": .string(symbol)], as: CharacterDetail.self) {
                kanjiDetails[symbol] = detail
            } else {
                kanjiNotTaught.insert(symbol)
            }
        }
    }

    /// My list is the existing study list: the same engine command as the character page uses.
    private func toggleMyList(_ symbol: String) async {
        let changed = await state.attempt("Changing My list") {
            try await state.engine.send("character.toggle-list", ["symbol": .string(symbol)], as: CharacterDetail.self)
        }
        if let changed {
            kanjiDetails[symbol] = changed
            state.sessionTypesChanged()
        }
    }

    private func addAllToMyList(_ symbols: [String]) async {
        for symbol in symbols where kanjiDetails[symbol]?.isListed == false {
            await toggleMyList(symbol)
        }
    }
}

/// The word's part of speech (and how it is written here, when that differs), its meaning, and
/// whether AKARUI teaches it.
private struct WordMeaning: View {
    @Environment(\.akarui) private var akarui
    let word: ReadingVocabulary
    let writtenAs: String

    private var grammarLine: String {
        let partOfSpeech = PartOfSpeech.englishName(of: word.partOfSpeech)
        let isWrittenDifferently = word.lemma != writtenAs
        return partOfSpeech + (isWrittenDifferently ? " · written here as \(writtenAs)" : "")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(grammarLine)
                .font(.callout)
                .foregroundStyle(.secondary)

            if let gloss = word.gloss {
                Text(gloss).foregroundStyle(akarui.colors.ink)
            }

            if word.isAkaruiWord {
                Label("One of AKARUI's study words", systemImage: "graduationcap")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
    }
}

/// One kanji of the word: its meaning, readings and how well the learner knows it, with buttons to
/// add it to My list and to open its page.
private struct KanjiOfWordRow: View {
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let symbol: String
    /// nil while loading, and for a kanji AKARUI does not teach.
    let detail: CharacterDetail?
    let isNotTaught: Bool
    let toggleMyList: () -> Void
    let open: () -> Void

    var body: some View {
        HStack(alignment: .center, spacing: 12) {
            Text(symbol)
                .font(akarui.characterFont(size: 30))
                .foregroundStyle(akarui.colors.ink)
                .frame(width: 40)

            description
                .frame(maxWidth: .infinity, alignment: .leading)

            if let detail {
                myListButton(isListed: detail.isListed)
                Button(action: open) { Image(systemName: "arrow.right.circle") }
                    .buttonStyle(.borderless)
                    .help("Open \(symbol)")
                    .accessibilityLabel("Open \(symbol)")
            }
        }
    }

    @ViewBuilder
    private var description: some View {
        VStack(alignment: .leading, spacing: 2) {
            if let detail {
                Text(detail.card.meaning).foregroundStyle(akarui.colors.ink).lineLimit(2)
                Text(detail.card.readings.map { $0.stem + $0.okurigana }.joined(separator: "、"))
                    .font(.callout).foregroundStyle(.secondary).lineLimit(1)
                Text(knowledge).font(.caption).foregroundStyle(.secondary)
            } else if isNotTaught {
                Text("Not among AKARUI's kanji").foregroundStyle(.secondary)
            } else {
                ProgressView().controlSize(.small)
            }
        }
    }

    private func myListButton(isListed: Bool) -> some View {
        Button(action: toggleMyList) {
            Image(systemName: isListed ? "checkmark.circle.fill" : "plus.circle")
        }
        .buttonStyle(.borderless)
        .help(isListed ? "In My list. Click to take it out." : "Add to My list, the kanji you collect to study")
        .accessibilityLabel(isListed ? "Remove \(symbol) from My list" : "Add \(symbol) to My list")
    }

    /// "New to you", "Learning · 40%" or "Learned".
    private var knowledge: String {
        guard let strength = reading.profile.strengths[symbol] else {
            return "New to you"
        }
        return reading.profile.isStrong(symbol) ? "Learned" : "Learning · \(Int(strength * 100))%"
    }
}

/// The English names of the dictionary's (IPADIC's) parts of speech.
enum PartOfSpeech {
    static func englishName(of japaneseName: String) -> String {
        switch japaneseName {
        case "名詞": "Noun"
        case "動詞": "Verb"
        case "形容詞": "Adjective"
        case "副詞": "Adverb"
        case "助詞": "Particle"
        case "助動詞": "Auxiliary"
        case "連体詞": "Pre-noun adjectival"
        case "接続詞": "Conjunction"
        case "感動詞": "Interjection"
        case "接頭詞": "Prefix"
        case "フィラー": "Filler"
        default: japaneseName
        }
    }
}
