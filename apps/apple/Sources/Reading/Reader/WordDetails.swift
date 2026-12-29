import SwiftUI

/// What a clicked word is: its form in the text, reading, meaning, dictionary form and each of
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
    @State private var hasReadVocabulary = false
    @State private var mark: CardMark?
    /// The character pages of the word's kanji that AKARUI teaches.
    @State private var kanjiDetails: [String: CharacterDetail] = [:]
    @State private var kanjiNotTaught: Set<String> = []
    #if os(macOS)
    @State private var contentHeight: CGFloat?
    #endif

    /// The word's kanji that have a character page and can be studied.
    private var studyableKanji: [String] {
        piece.kanji.filter { kanjiDetails[$0] != nil }
    }

    var body: some View {
        presentation.task(id: piece.id) { await loadDetails() }
    }

    @ViewBuilder private var presentation: some View {
        #if os(macOS)
        // The glossary arrives after the popover opens. Measure at the actual
        // wrapping width, including both insets, instead of fitting the updated
        // entry into the initial heading's height.
        ScrollView {
            details
                .fixedSize(horizontal: false, vertical: true)
                .onGeometryChange(for: CGFloat.self) { ceil($0.size.height) } action: { contentHeight = $0 }
        }
        .scrollBounceBehavior(.basedOnSize)
        .frame(width: 360, height: min(contentHeight ?? 120, 400))
        .presentationSizing(.fitted)
        #else
        ViewThatFits(in: .vertical) {
            details.fixedSize(horizontal: false, vertical: true)
            ScrollView { details }.frame(idealHeight: 400)
        }
        .frame(minWidth: 280, idealWidth: 360, maxWidth: .infinity, alignment: .topLeading)
        #endif
    }

    private var details: some View {
        VStack(alignment: .leading, spacing: 12) {
            wordHeading

            if hasReadVocabulary || piece.form?.meaning != nil {
                WordMeaning(word: word, piece: piece)
            }

            if mark != nil || !practiceWords.isEmpty {
                wordActions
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

    private var wordActions: some View {
        HStack {
            Button("Practise Word") {
                dismiss()
                let focus = mark.map { SessionFocus(wordId: $0.id) } ?? SessionFocus(words: practiceWords)
                navigator.startSession(focus: focus)
            }
            if let mark {
                Spacer(minLength: 0)
                CardMarkButtons(mark: mark, spacing: 8)
            }
        }
    }

    /// Old packs only give a lemma reading. It is safe to use only for the identical spelling.
    private var pronunciation: String? {
        piece.pronunciation ?? (piece.text == word?.lemma ? word?.reading : nil)
    }

    private var wordHeading: some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            VStack(alignment: .leading, spacing: 4) {
                Text(piece.displayText)
                    .font(akarui.characterFont(size: 28))
                    .foregroundStyle(akarui.colors.ink)
                if let pronunciation, pronunciation != piece.displayText {
                    Text(pronunciation).font(akarui.characterFont(size: 16))
                }
                if let romaji = piece.romaji {
                    Text(romaji).foregroundStyle(.secondary)
                }
            }
            .textSelection(.enabled)

            Spacer()

            if state.speech.isAvailable {
                Button { state.speak(pronunciation ?? piece.displayText) } label: { Image(systemName: "speaker.wave.2") }
                    .buttonStyle(.borderless)
                    .help("Say it")
                    .accessibilityLabel("Say \(piece.displayText)")
            }
        }
    }

    // MARK: - Loading and changing

    private func loadDetails() async {
        hasReadVocabulary = false
        mark = nil
        word = nil
        practiceWords = []
        kanjiDetails = [:]
        kanjiNotTaught = []
        if let id = piece.vocabularyId, let library = reading.library {
            word = try? await library.vocabulary(id: id)
            hasReadVocabulary = true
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
            practiceWords = await PracticeWords.available(in: [word?.lemma ?? piece.text], engine: state.engine)
        } else {
            hasReadVocabulary = true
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

/// Grammar is secondary, never a substitute for a missing translation.
private struct WordMeaning: View {
    @Environment(\.akarui) private var akarui
    let word: ReadingVocabulary?
    let piece: ReadingPiece

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            if let meaning = piece.form?.meaning ?? word?.gloss, !meaning.isEmpty {
                Text(meaning).foregroundStyle(akarui.colors.ink).textSelection(.enabled)
            } else {
                Text("No offline translation for this word.").foregroundStyle(.secondary)
            }

            if let word {
                let part = PartOfSpeech.englishName(of: word.partOfSpeech)
                let dictionaryForm = word.lemma == piece.displayText ? "" : " · Dictionary form: \(word.lemma)"
                Text(part + dictionaryForm).font(.callout).foregroundStyle(.secondary)
            }

            if word?.isAkaruiWord == true {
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
        case "数詞": "Number and counter"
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
