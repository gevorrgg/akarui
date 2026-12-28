import XCTest
@testable import Akarui_macOS

/// Reopen the real archive on every step, as WidgetKit can run a new process for any interaction.
private struct WidgetFixture: Sendable {
    let folder: URL
    let catalogue: WidgetCatalogue
    let start = Date(timeIntervalSince1970: 1_700_000_000)
    var store: WidgetDeckStore { WidgetDeckStore(folder: folder.appendingPathComponent("CardDeck")) }

    init() throws {
        catalogue = try XCTUnwrap(WidgetCatalogue.bundled)
        folder = try TestFolder.make()
    }

    @discardableResult
    func publish(_ symbols: [String], name: String = "One lesson") throws -> Bool {
        let source = WidgetDeckSource(id: "lesson:test", name: name, symbols: symbols)
        return try store.publish(WidgetDeckSnapshot(version: 1, sources: [source]))
    }

    func card(_ action: WidgetDeckAction = .read, instance: String = "first", source: String = "lesson:test",
              revealed: Bool = false, interval: TimeInterval = 0, elapsed: TimeInterval = 0) throws -> WidgetDeckDisplay {
        try store.display(instanceID: instance, sourceID: source, catalogue: catalogue,
                          startsRevealed: revealed, interval: interval,
                          now: start.addingTimeInterval(elapsed), action: action)
    }
}

/// Tests never open the user's App Group, refresh real widgets or modify the learner's profile.
final class WidgetDeckTests: XCTestCase {
    private func makeFixture() throws -> WidgetFixture {
        let fixture = try WidgetFixture()
        addTeardownBlock { try FileManager.default.removeItem(at: fixture.folder) }
        return fixture
    }

    func testRealBundledDecksWorkBeforeFirstLaunchAndKeepDigraphsWhole() throws {
        let fixture = try makeFixture()
        for (source, symbol) in [("kana-hiragana-kya", "きゃ"), ("kana-katakana-kya", "キャ")] {
            let card = try fixture.card(source: source, revealed: true)
            XCTAssertEqual(card.symbol, symbol)
            XCTAssertEqual(card.reading, "kya")
            XCTAssertTrue(card.meaning.isEmpty)
            XCTAssertNil(card.nextRefresh)
        }
        XCTAssertGreaterThan(try fixture.card(source: "jlpt:5").count, 0)
        XCTAssertNil(try fixture.card(source: "difficult").symbol)
    }

    func testOnlyExposedCharacterAnswersCarryAttestedReadingGroups() throws {
        let fixture = try makeFixture()
        try fixture.publish(["山", "日", "校"])
        let hidden = try fixture.card()
        XCTAssertTrue(hidden.on.isEmpty && hidden.kun.isEmpty)
        let first = try fixture.card(.toggle)
        XCTAssertEqual(first.on, ["サン"])
        XCTAssertEqual(first.kun, ["やま"])
        XCTAssertTrue(try fixture.card(.next).on.isEmpty)
        XCTAssertEqual(try fixture.card(.toggle).on, ["ニチ", "ジツ"])
        XCTAssertTrue(try fixture.card(.next).kun.isEmpty)
        XCTAssertTrue(try fixture.card(.toggle).kun.isEmpty)
        let old = try JSONDecoder().decode(WidgetCatalogue.Answer.self,
            from: Data(#"{"reading":"やま","meaning":"mountain"}"#.utf8))
        XCTAssertEqual(old.reading, "やま")
        XCTAssertNil(old.on)
        XCTAssertNil(old.kun)
    }

    func testWordDecksKeepWholeWordsAndNeverFallBackToSameSpellingCharacters() throws {
        let fixture = try makeFixture()
        let saved = WidgetDeckSource(id: "saved-words", name: "Saved Words", symbols: ["美しい", "水"], words: true)
        let difficult = WidgetDeckSource(id: "difficult-words", name: "Difficult Words", symbols: ["水"], words: true)
        let words: [String: WidgetCatalogue.Answer] = [
            "美しい": .init(reading: "うつくしい", meaning: "beautiful"),
            "水": .init(reading: "みず", meaning: "water")
        ]
        let snapshot = WidgetDeckSnapshot(version: 1, sources: [saved, difficult], wordCards: words)
        XCTAssertTrue(try fixture.store.publish(snapshot))
        let face = try fixture.card(source: saved.id)
        XCTAssertEqual(face.symbol, "美しい")
        XCTAssertTrue(face.meaning.isEmpty)
        XCTAssertEqual(try fixture.card(.toggle, source: saved.id).reading, "うつくしい")
        XCTAssertEqual(try fixture.card(.next, source: saved.id).symbol, "水")
        XCTAssertFalse(try fixture.card(source: saved.id).revealed)
        let singleKanjiWord = try fixture.card(instance: "second", source: difficult.id, revealed: true)
        XCTAssertEqual(singleKanjiWord.reading, "みず")
        XCTAssertTrue(singleKanjiWord.on.isEmpty && singleKanjiWord.kun.isEmpty)
        XCTAssertEqual(try fixture.card(source: saved.id).index, 1)
        let incomplete = WidgetDeckSnapshot(version: 1, sources: [saved])
        XCTAssertTrue(try fixture.store.publish(incomplete))
        XCTAssertNil(try fixture.card(source: saved.id, revealed: true).symbol)
    }

    func testHiddenAnswersAreAbsentFromTheTimelineAndArchive() throws {
        let fixture = try makeFixture()
        try fixture.publish(["水", "木"])
        let hidden = try fixture.card()
        XCTAssertEqual(hidden.symbol, "水")
        XCTAssertTrue(hidden.meaning.isEmpty)
        XCTAssertTrue(hidden.reading.isEmpty)
        let answer = try fixture.card(.toggle)
        XCTAssertEqual(answer.reading, "みず")
        XCTAssertEqual(answer.meaning, "water")
        XCTAssertTrue(try fixture.card().revealed)
        XCTAssertTrue(try fixture.card(.toggle).reading.isEmpty)

        let archive = fixture.folder.appendingPathComponent("CardDeck/decks-v1.json")
        let text = try String(contentsOf: archive, encoding: .utf8)
        for privateField in ["みず", "water", "reading", "meaning", "reviews", "memories", "settings"] {
            XCTAssertFalse(text.contains(privateField), privateField)
        }
    }

    func testTwoInstancesKeepSeparatePositionsAndAnswerPreferencesAcrossRelaunches() throws {
        let fixture = try makeFixture()
        try fixture.publish(["あ", "い", "う"])
        XCTAssertEqual(try fixture.card(.previous).symbol, "う")
        XCTAssertTrue(try fixture.card(.toggle).revealed)
        let second = try fixture.card(.next, instance: "second", revealed: true)
        XCTAssertEqual(second.symbol, "い")
        XCTAssertTrue(second.revealed)
        XCTAssertEqual(try fixture.card().symbol, "う")
        let wrapped = try fixture.card(.next)
        XCTAssertEqual(wrapped.symbol, "あ")
        XCTAssertFalse(wrapped.revealed)
        XCTAssertFalse(try fixture.card(.toggle, instance: "second", revealed: true).revealed)
        XCTAssertTrue(try fixture.card(.next, instance: "second", revealed: true).revealed)
        XCTAssertEqual(try fixture.card(source: "katakana").symbol, "ア")
        let changedPreference = try fixture.card(instance: "second", revealed: false)
        XCTAssertEqual(changedPreference.symbol, "う")
        XCTAssertFalse(changedPreference.revealed)
    }

    func testRenameReorderAndRemovalFollowTheNextSurvivorInThePreviousOrder() throws {
        let fixture = try makeFixture()
        XCTAssertTrue(try fixture.publish(["あ", "い", "う", "え", "お"]))
        XCTAssertFalse(try fixture.publish(["あ", "い", "う", "え", "お"]))
        XCTAssertEqual(try fixture.card(.next).symbol, "い")
        XCTAssertTrue(try fixture.card(.toggle).revealed)
        try fixture.publish(["あ", "う", "い", "え", "お"], name: "My vowels")
        let renamed = try fixture.card()
        XCTAssertEqual(renamed.name, "My vowels")
        XCTAssertEqual(renamed.symbol, "い")
        XCTAssertEqual(renamed.index, 2)
        XCTAssertTrue(renamed.revealed)

        try fixture.publish(["う", "あ", "お"])
        let replacement = try fixture.card()
        XCTAssertEqual(replacement.symbol, "お")
        XCTAssertFalse(replacement.revealed)
        try fixture.publish(["あ", "う"])
        XCTAssertEqual(try fixture.card().symbol, "う")
        try fixture.publish(["きゃ", "きゅ"])
        XCTAssertEqual(try fixture.card().symbol, "きゃ")
    }

    func testEmptySingleDeletedAndUnknownCardsNeverTurnIntoUnrelatedContent() throws {
        let fixture = try makeFixture()
        try fixture.publish(["キャ"])
        let single = try fixture.card(.previous, interval: 1800)
        XCTAssertEqual(single.count, 1)
        XCTAssertNil(single.nextRefresh)
        XCTAssertEqual(try fixture.card(.next).symbol, "キャ")
        XCTAssertEqual(try fixture.card(.toggle).reading, "kya")
        try fixture.publish([])
        let empty = try fixture.card(.next, interval: 1800)
        XCTAssertEqual(empty.count, 0)
        XCTAssertNil(empty.symbol)
        XCTAssertNil(empty.nextRefresh)
        XCTAssertNotNil(empty.message)
        try fixture.publish(["キュ"])
        XCTAssertFalse(try fixture.card().revealed)
        try fixture.publish(["unknown"])
        XCTAssertNil(try fixture.card(.toggle).symbol)
        XCTAssertTrue(try fixture.store.publish(WidgetDeckSnapshot(version: 1, sources: [])))
        let deleted = try fixture.card(.next)
        XCTAssertNil(deleted.symbol)
        XCTAssertNotNil(deleted.message)
        XCTAssertNotEqual(deleted.message, empty.message)
        XCTAssertThrowsError(try fixture.store.publish(WidgetDeckSnapshot(version: 2, sources: [])))
    }

    func testLateRefreshAdvancesOnlyOnceAndInteractionsRestartTheInterval() throws {
        let fixture = try makeFixture()
        try fixture.publish(["あ", "い", "う", "え"])
        XCTAssertNil(try fixture.card().nextRefresh)
        let initial = try fixture.card(interval: 1800)
        XCTAssertEqual(initial.nextRefresh, fixture.start.addingTimeInterval(1800))
        XCTAssertEqual(try fixture.card(interval: 1800, elapsed: 1799).index, 0)
        let delayed = try fixture.card(interval: 1800, elapsed: 7200)
        XCTAssertEqual(delayed.index, 1)
        XCTAssertEqual(delayed.nextRefresh, fixture.start.addingTimeInterval(9000))
        let manual = try fixture.card(.next, interval: 1800, elapsed: 9000)
        XCTAssertEqual(manual.index, 2)
        let revealed = try fixture.card(.toggle, interval: 1800, elapsed: 9100)
        XCTAssertEqual(revealed.nextRefresh, fixture.start.addingTimeInterval(10900))
        XCTAssertTrue(try fixture.card(interval: 1800, elapsed: 10800).revealed)
        let next = try fixture.card(interval: 1800, elapsed: 10900)
        XCTAssertEqual(next.index, 3)
        XCTAssertFalse(next.revealed)
        XCTAssertNil(try fixture.card(elapsed: 11000).nextRefresh)
        XCTAssertEqual(try fixture.card(elapsed: 90000).index, 3)
    }

    func testConcurrentIntentsDoNotLosePageTurns() async throws {
        let fixture = try makeFixture()
        XCTAssertEqual(try fixture.card(source: "hiragana").index, 0)
        let turns = 12
        let positions = try await withThrowingTaskGroup(of: Int.self) { group in
            for _ in 0..<turns {
                group.addTask { try fixture.card(.next, source: "hiragana").index }
            }
            var positions: [Int] = []
            for try await position in group { positions.append(position) }
            return positions.sorted()
        }
        XCTAssertEqual(positions, Array(1...turns))
        XCTAssertEqual(try fixture.card(source: "hiragana").index, turns)
    }

    func testOnlyTheHostCanRepairAnUnreadableProjection() throws {
        let fixture = try makeFixture()
        var reloads = 0
        let publisher = WidgetDeckPublisher(store: fixture.store) { reloads += 1 }
        let lesson = WidgetDeckSource(id: "lesson:test", name: "Morning", symbols: ["水", "木"])
        let snapshot = WidgetDeckSnapshot(version: 1, sources: [lesson])
        publisher.update { snapshot }
        publisher.update { snapshot }
        XCTAssertEqual(reloads, 1)

        let archive = fixture.folder.appendingPathComponent("CardDeck/decks-v1.json")
        let truncated = Data("{".utf8)
        try truncated.write(to: archive)
        XCTAssertThrowsError(try fixture.card(.next))
        XCTAssertEqual(try Data(contentsOf: archive), truncated)

        publisher.update(recheckStorage: true) { snapshot }
        XCTAssertEqual(reloads, 2)
        XCTAssertEqual(try fixture.card().symbol, "水")
        publisher.update(recheckStorage: true) { snapshot }
        XCTAssertEqual(reloads, 2)
    }

    func testPersonalVocabularyAndBookmarksRefreshTheWidgetWithoutStudying() async throws {
        let fixture = try makeFixture()
        let database = try ProgressDatabase.open(at: fixture.folder.appendingPathComponent("progress.sqlite"))
        let publisher = WidgetDeckPublisher(store: fixture.store, notify: {})
        let engine = try await EngineConnection.start(progress: database, hasAudio: false, widgetPublisher: publisher)
        let created = try await engine.send("deck.create", [
            "script": "words", "name": "My words", "wordIds": ["word:美しい", "word:ありがとう"]
        ], as: DeckDetail.self)
        let source = "lesson:" + created.id
        let word = try fixture.card(source: source)
        XCTAssertEqual(word.symbol, "美しい")
        XCTAssertEqual(try fixture.card(.toggle, source: source).reading, "うつくしい")
        XCTAssertEqual(try fixture.card(.next, source: source).symbol, "ありがとう")
        for field in ["difficult", "saved"] {
            _ = try await engine.send("marks.set", ["id": "word:美しい", "field": .string(field), "value": true])
            XCTAssertEqual(try fixture.card(instance: field, source: field + "-words").symbol, "美しい")
        }
        _ = try await engine.send("marks.set", ["id": "word:美しい", "field": "difficult", "value": false])
        XCTAssertNil(try fixture.card(instance: "difficult", source: "difficult-words").symbol)
        XCTAssertEqual(try fixture.card(instance: "saved", source: "saved-words").symbol, "美しい")
        XCTAssertEqual(try fixture.card(source: source).symbol, "ありがとう")
        XCTAssertTrue(try database.allWordTexts().isEmpty)
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    func testCommittedEngineChangesReachTheWidgetButBrowsingNeverWritesBack() async throws {
        let fixture = try makeFixture()
        let database = try ProgressDatabase.open(at: fixture.folder.appendingPathComponent("progress.sqlite"))
        let publisher = WidgetDeckPublisher(store: fixture.store, notify: {})
        let engine = try await EngineConnection.start(progress: database, hasAudio: false, widgetPublisher: publisher)
        XCTAssertEqual(try fixture.card(source: "difficult").count, 0)
        _ = try await engine.send("character.mark-known", ["symbol": "あ"])
        _ = try await engine.send("character.repeat-often", ["symbol": "あ", "isRepeated": true])
        XCTAssertEqual(try fixture.card(source: "difficult").symbol, "あ")
        let lesson = try await engine.send("deck.create", [
            "script": "hiragana", "name": "Sounds", "symbols": "きゃキャきゅ",
        ], as: DeckDetail.self)
        let source = "lesson:\(lesson.id)"
        let general = try database.generalText()
        let characters = try database.allCharacterTexts()
        let words = try database.allWordTexts()
        let reviews = try database.allReviews().count
        XCTAssertEqual(try fixture.card(source: source).count, 2)
        XCTAssertEqual(try fixture.card(.toggle, source: source).reading, "kya")
        XCTAssertEqual(try fixture.card(.next, source: source, interval: 1800).symbol, "きゅ")
        XCTAssertEqual(try fixture.card(source: source, interval: 1800, elapsed: 1800).symbol, "きゃ")
        XCTAssertEqual(try database.generalText(), general)
        XCTAssertEqual(try database.allCharacterTexts(), characters)
        XCTAssertEqual(try database.allWordTexts(), words)
        XCTAssertEqual(try database.allReviews().count, reviews)

        _ = try await engine.send("deck.save", ["id": .string(lesson.id), "name": "Revised", "symbols": "きゅきゃ"])
        let updated = try fixture.card(source: source)
        XCTAssertEqual(updated.name, "Revised · Hiragana")
        XCTAssertEqual(updated.index, 1)
        _ = try await engine.send("deck.delete", ["id": .string(lesson.id)])
        XCTAssertNil(try fixture.card(source: source).symbol)
        _ = try await engine.send("character.repeat-often", ["symbol": "あ", "isRepeated": false])
        XCTAssertNil(try fixture.card(source: "difficult").symbol)
    }
}
