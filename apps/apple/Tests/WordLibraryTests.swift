import XCTest
@testable import Akarui_macOS

/// Test the Swift request and response shapes through the bundled engine and SQLite,
/// including a restart between editing and opening a personal lesson.
@MainActor
final class WordLibraryTests: XCTestCase {
    func testAnExamDoesNotExposeSubmittedKanjiBeforeTheWordIsGraded() {
        let kanji = WordPart(text: "美", isDrawn: true)
        let kana = WordPart(text: "し", isDrawn: false)
        XCTAssertEqual(WrittenPartLabel(part: kanji, submitted: false, isExam: true, answered: false), .blank(submitted: false))
        XCTAssertEqual(WrittenPartLabel(part: kanji, submitted: true, isExam: true, answered: false), .blank(submitted: true))
        XCTAssertEqual(WrittenPartLabel(part: kanji, submitted: true, isExam: true, answered: true), .text("美"))
        XCTAssertEqual(WrittenPartLabel(part: kanji, submitted: true, isExam: false, answered: false), .text("美"))
        XCTAssertEqual(WrittenPartLabel(part: kana, submitted: false, isExam: true, answered: false), .text("し"))
    }

    func testLongPressReleasesTheRowWithoutOpeningItsFullPage() async throws {
        let peek = CharacterPeek()
        let word = WordPeek(id: "word:美しい", text: "美しい", reading: "うつくしい", meaning: "beautiful")
        for target in [PeekItem.word(word), .character("美"), .deck("topic-words-greetings")] {
            peek.pressChanged(true, item: target, frame: .zero)
            try await Task.sleep(for: CharacterPeek.holdTime + .milliseconds(80))
            XCTAssertEqual(peek.item, target)
            peek.pressChanged(false, item: target, frame: .zero)
            XCTAssertNil(peek.item)
            XCTAssertFalse(peek.shouldOpen(target))
            peek.pressChanged(true, item: target, frame: .zero)
            peek.pressChanged(false, item: target, frame: .zero)
            XCTAssertTrue(peek.shouldOpen(target))
            XCTAssertNil(peek.item)
        }
    }

    func testAnInterruptedHoldCannotDismissTheNextRowOrOpenLate() async throws {
        let peek = CharacterPeek()
        let previous = PeekItem.character("美")
        let current = PeekItem.word(WordPeek(id: "word:学校", text: "学校", reading: "がっこう", meaning: "school"))
        peek.pressChanged(true, item: previous, frame: .zero)
        peek.pressChanged(true, item: current, frame: .zero)
        peek.pressChanged(false, item: previous, frame: .zero)
        try await Task.sleep(for: CharacterPeek.holdTime + .milliseconds(80))
        XCTAssertEqual(peek.item, current)
        XCTAssertFalse(peek.shouldOpen(current))
        peek.cancel()
        XCTAssertNil(peek.item)
        peek.pressChanged(true, item: previous, frame: .zero)
        peek.cancel()
        try await Task.sleep(for: CharacterPeek.holdTime + .milliseconds(80))
        XCTAssertNil(peek.item)
    }

    func testCancelledDragDoesNotSwallowTheNextKeyboardActivation() async throws {
        let peek = CharacterPeek()
        let greeting = PeekItem.word(WordPeek(id: "word:おはよう", text: "おはよう", reading: "おはよう", meaning: "good morning"))
        peek.pressChanged(true, item: greeting, frame: .zero)
        try await Task.sleep(for: CharacterPeek.holdTime + .milliseconds(80))
        XCTAssertEqual(peek.item, greeting)
        peek.pressChanged(false, item: greeting, frame: .zero)
        // A cancellation outside the button sends no click to consume the release.
        await Task { @MainActor in }.value
        XCTAssertTrue(peek.shouldOpen(greeting))
    }

    func testNavigationIdentitySurvivesCompactAndRegularLayouts() {

        XCTAssertEqual(AppPage.shownPages, [.learn, .decks, .reading, .cards, .profile])
        XCTAssertEqual(AppPage.sidebarPages, [.profile, .learn, .decks, .reading, .cards])
        XCTAssertEqual(Set(AppPage.allCases), Set(AppPage.shownPages))
        let navigator = Navigator()
        navigator.page = .profile
        navigator.profilePath = [.practice(.home), .practice(.settings)]
        navigator.startSession()
        navigator.closeSession()
        XCTAssertEqual(navigator.page, .profile)
        XCTAssertEqual(navigator.profilePath, [.practice(.home), .practice(.settings)])
        navigator.page = .learn
        XCTAssertEqual(navigator.profilePath.count, 2)
        navigator.showStudyDays()
        XCTAssertEqual(navigator.page, .profile)
        XCTAssertTrue(navigator.pendingStudyDays)
        XCTAssertTrue(navigator.profilePath.isEmpty)
    }

    func testExamKeepsFiltersWithoutLimitingItToTheVisiblePage() {
        var query = CardQuery(level: 4, filter: "studying", search: "utsukushii", savedOnly: true, offset: 60)
        let scope = query.engineRequest(script: "words")
        XCTAssertEqual(scope, ["script": "words", "filter": "studying", "savedOnly": true, "search": "utsukushii"])
        XCTAssertEqual(query.browseRequest(script: "words")["offset"], 60)
        XCTAssertEqual(query.engineRequest(script: "kanji")["level"], 4)
        query.savedOnly = false
        XCTAssertEqual(query.search, "utsukushii")
        XCTAssertEqual(query.filter, "studying")
        XCTAssertEqual(query.level, 4)
        XCTAssertEqual(SessionFocus(wordDeckId: "personal", difficultOnly: true).request,
                       ["wordDeckId": "personal", "difficultOnly": true])
    }

    func testDictionaryPagesAndSavedSearchRespectIdentity() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let first = try await engine.cards(["script": "words", "limit": 5])
        let second = try await engine.cards(["script": "words", "limit": 5, "offset": 5])
        XCTAssertEqual(first.entries.count, 5)
        XCTAssertGreaterThan(first.resultCount, 10)
        XCTAssertEqual(second.resultCount, first.resultCount)
        XCTAssertTrue(Set(first.entries.map(\.id)).isDisjoint(with: second.entries.map(\.id)))
        XCTAssertTrue(first.levels.isEmpty)
        XCTAssertEqual(first.filters.map(\.label), ["All", "Learning", "Strong", "Not started"])

        let query = CardQuery(search: "utsukushii", savedOnly: true)
        let empty = try await engine.cards(query.browseRequest(script: "words"))
        XCTAssertEqual(empty.resultCount, 0)
        XCTAssertFalse(empty.emptyText.isEmpty)
        _ = try await engine.send("marks.set", ["id": "word:美しい", "field": "saved", "value": true])
        for search in ["美", "うつくしい", "ウツクシイ", "utsukushii", "beautiful"] {
            let request = CardQuery(search: search, savedOnly: true).browseRequest(script: "words")
            let matches = try await engine.cards(request)
            XCTAssertEqual(matches.entries.map(\.text), ["美しい"], search)
            XCTAssertEqual(matches.entries.first?.isIntroduced, false)
        }

        let detail = try await engine.send("word.detail", ["id": "word:美しい"], as: WordPresentation.self)
        XCTAssertEqual(detail.kanji.map(\.symbol), ["美"])
        XCTAssertEqual(detail.mark?.saved, true)
        XCTAssertTrue(detail.skills.contains { $0.name == "Reading" })
        let exam = try await engine.send("exam.options", query.engineRequest(script: "words"), as: ExamOptions.self)
        XCTAssertFalse(exam.modes.isEmpty)
        XCTAssertTrue(exam.modes.allSatisfy { $0.count == 1 })
    }

    /// Rebuilding the topic after ジュース must resolve ジュ and the long
    /// vowel independently, not try to load a spelling such as "ュ" as a card.
    func testReopeningDrinksAfterACombinedSoundAndALongVowel() async throws {
        let file = try TestFolder.make().appendingPathComponent("progress.sqlite")
        let engine = try await EngineConnection.start(progress: ProgressDatabase.open(at: file), hasAudio: false)
        let id = "topic-words-drinks"
        let drinks = try await engine.send("deck", ["id": .string(id)], as: DeckDetail.self)
        XCTAssertTrue(drinks.words.contains { $0.text == "ジュース" })
        let focus = SessionFocus(wordDeckId: id)
        var step = try await engine.send("session.start", focus.request, as: SessionStep.self)
        var reviewed: [String] = []
        while let word = step.word, step.isWordIntroduction, reviewed.count < drinks.count {
            reviewed.append(word.text)
            step = try await engine.send("session.mark-known", as: SessionStep.self)
        }
        XCTAssertTrue(reviewed.contains("ジュース"))
        let restarted = try await EngineConnection.start(progress: ProgressDatabase.open(at: file), hasAudio: false)
        let library = try await restarted.lessons(script: "words")
        let reopened = try XCTUnwrap(library.levels?.flatMap(\.decks).first { $0.id == id })
        XCTAssertEqual(reopened.learnedCount + reopened.learningCount, reviewed.count)
    }

    func testWordLessonReferencesAndPracticeSurviveRestart() async throws {
        let file = try TestFolder.make().appendingPathComponent("progress.sqlite")
        let engine = try await EngineConnection.start(progress: ProgressDatabase.open(at: file), hasAudio: false)
        let library = try await engine.lessons(script: "words")
        XCTAssertEqual(library.levels?.first?.name, "Greetings")
        XCTAssertEqual(library.levels?.first?.decks.map(\.name), ["Basic greetings", "Polite expressions"])
        XCTAssertFalse((library.levels ?? []).contains { ["Your Course", "My Course", "Topics"].contains($0.name) })
        let topics = try XCTUnwrap(library.levels?.last)
        XCTAssertFalse(topics.decks.isEmpty)

        var fields = DeckEditor.Fields(in: library)
        fields.name = "My vocabulary"
        fields.words = [LessonWord(id: "word:美しい", text: "美しい", reading: "うつくしい")]
        XCTAssertNil(fields.engineRequest["symbols"])
        let created = try await engine.send("deck.create", fields.engineRequest, as: DeckDetail.self)
        XCTAssertEqual(created.wordIds, ["word:美しい"])
        let append: [String: JSONValue] = ["id": .string(created.id), "wordId": "word:ありがとう"]
        _ = try await engine.send("deck.add-word", append)
        let updated = try await engine.send("deck.add-word", append, as: DeckDetail.self)
        XCTAssertEqual(updated.wordIds, ["word:美しい", "word:ありがとう"])
        var draft = DeckEditor.Fields(of: updated)
        draft.words.reverse()
        var changes = draft.engineRequest
        changes["id"] = .string(updated.id)
        _ = try await engine.send("deck.save", changes)

        let restarted = try await EngineConnection.start(progress: ProgressDatabase.open(at: file), hasAudio: false)
        let reopened = try await restarted.send("deck", ["id": .string(created.id)], as: DeckDetail.self)
        XCTAssertEqual(reopened.words.map(\.text), ["ありがとう", "美しい"])
        XCTAssertTrue(reopened.kanji.isEmpty)
        let focus = SessionFocus(wordDeckId: reopened.id)
        let introduction = try await restarted.send("session.start", focus.request, as: SessionStep.self)
        XCTAssertTrue(introduction.isWordIntroduction)
        let check = try await restarted.send("session.continue", as: SessionStep.self)
        XCTAssertEqual(check.introductionCheck, "single")
        XCTAssertEqual(introduction.mark?.id, check.mark?.id)
        XCTAssertNotEqual(introduction.progress?.label, check.progress?.label)
    }
}
