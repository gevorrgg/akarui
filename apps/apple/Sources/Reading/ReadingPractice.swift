import SwiftUI

struct PracticeWords: Decodable, Sendable {
    let words: [String]

    static func available(in words: [String], engine: EngineConnection) async -> [String] {
        guard !words.isEmpty, !Task.isCancelled else { return [] }
        let arguments = ["words": JSONValue(words)]
        return (try? await engine.send("reading.practice", arguments, as: PracticeWords.self))?.words ?? []
    }
}

/// Measured word recall is separate from estimated familiarity with the spelling.
struct ReadingPractice: View {
    @Environment(ReadingState.self) private var reading
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let kanji: [String]
    let words: [String]
    let initialWords: [String]
    @State private var updatedWords: [String]?
    private var eligible: [String] { updatedWords ?? initialWords }

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if !kanji.isEmpty {
                Text("\(kanji.filter(reading.profile.isStrong).count) / \(kanji.count) strong kanji")
            }
            if !words.isEmpty {
                Text("\(words.filter { reading.knownWords.contains($0) }.count) / \(words.count) words recalled")
            }
            if !eligible.isEmpty {
                Button("Practise Words From This Text") { navigator.startSession(focus: SessionFocus(words: eligible)) }
            }
        }
        .font(.callout)
        .foregroundStyle(.secondary)
        .onChange(of: state.progressVersion) { _, revision in
            Task {
                let available = await PracticeWords.available(in: words, engine: state.engine)
                guard revision == state.progressVersion else { return }
                updatedWords = available
            }
        }
    }
}

/// Only offer short, unopened texts connected to material from this session.
struct ReadingSuggestion: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @State private var reading = ReadingState()
    @State private var suggestion: ReadingTextSummary?
    @State private var readingNow = false
    let summary: SessionSummary

    var body: some View {
        VStack {
            if let suggestion {
                Heading("Ready to read?")
                Text(suggestion.title)
                Button("Read now") { readingNow = true }.buttonStyle(.bordered)
            }
        }
        .task { await findText() }
        .sheet(isPresented: $readingNow, onDismiss: reading.closeDocument) {
            if let suggestion {
                NavigationStack {
                    Reader(uid: suggestion.uid) { symbol in navigator.open(character: symbol) }
                        .toolbar { ToolbarItem(placement: .cancellationAction) { Button("Done") { readingNow = false }.keyboardShortcut(.cancelAction) } }
                }
                .environment(reading)
                #if os(macOS)
                .frame(minWidth: 360, idealWidth: 570, maxWidth: 620, minHeight: 320, idealHeight: 460, maxHeight: 500)
                #endif
            }
        }
    }

    private func findText() async {
        let studied = summary.newSymbols + summary.newWords
        guard !studied.isEmpty else { return }
        await reading.open()
        guard let library = reading.library else { return }
        await reading.reloadProfile(from: state)
        let level = QuickReading.learnerLevel(strongKanji: reading.profile.strongKanjiCount)
        let levels = Array(Set([level, ReadingLevel(step: level.step - 1), .beginner]))
        let candidates = try? await library.candidates(levels: levels, minutes: 1...5, category: nil,
                                                       targetDifficulty: QuickReading.targetDifficulty(level), limit: 60)
        let unopened = (candidates ?? []).filter { reading.entry($0.uid) == nil }
        guard !unopened.isEmpty, !Task.isCancelled,
              let profiles = try? await library.profiles(ids: unopened.map(\.id), withVocabulary: false) else { return }
        let texts = unopened.filter { profiles[$0.id] != nil }
        let shares = texts.compactMap { text in
            profiles[text.id].map { QuickReading.kanjiShare($0, profile: reading.profile).share }
        }
        let arguments: [String: JSONValue] = [
            "studied": JSONValue(studied), "excerpts": JSONValue(texts.map(\.excerpt)),
            "kanjiShares": .array(shares.map(JSONValue.number)),
        ]
        guard let choice = try? await state.engine.send("reading.suggest", arguments, as: ReadingMatch.self),
              !Task.isCancelled, texts.indices.contains(choice.index) else { return }
        suggestion = texts[choice.index]
    }

    private struct ReadingMatch: Decodable, Sendable {
        let index: Int
    }
}
