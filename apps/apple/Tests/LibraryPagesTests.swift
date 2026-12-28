import XCTest
@testable import Akarui_macOS

/// Exercise the actual JavaScriptCore read path, including answers reused across tabs.
final class LibraryPagesTests: XCTestCase {
    func testEditsInvalidateTheCorrectScriptAndKeepWholeSounds() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let initial = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(initial.editor.label, "Hiragana")
        XCTAssertEqual(initial.custom, [])
        let created = try await engine.send("deck.create", [
            "script": "hiragana", "name": "My sounds", "symbols": "きゃキャきゃきゅ",
        ], as: DeckDetail.self)
        XCTAssertEqual(created.kanji.map(\.symbol), ["きゃ", "きゅ"])
        let edited = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(edited.custom?.map(\.id), [created.id])
        let katakana = try await engine.lessons(script: "katakana")
        XCTAssertEqual(katakana.custom, [])
        let results = try await engine.lessons(script: "hiragana", search: "My sounds")
        XCTAssertEqual(results.results?.map(\.id), [created.id])
        let unfiltered = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(unfiltered, edited)
        _ = try await engine.send("deck.delete", ["id": .string(created.id)])
        let afterDeletion = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(afterDeletion.custom, [])
    }

    func testCardsAndLessonsRefreshTogetherAfterPractice() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let request: LibraryPages.Request = ["script": "hiragana"]
        let initial = try await engine.cards(request)
        XCTAssertEqual(initial.learnedCount, 0)
        let before = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(before.levels?.first?.learnedCount, 0)
        _ = try await engine.send("character.mark-known", ["symbol": "あ"])
        let updated = try await engine.cards(request)
        XCTAssertEqual(updated.learnedCount, 1)
        let after = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(after.levels?.first?.learnedCount, 1)
    }
}

extension LibraryPagesTests {
    func testWarmFirstVisitIsAtomicAndInvalidatedOnWrites() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let cache = engine.libraryPages
        let initial = try XCTUnwrap(cache.preparedHome)
        XCTAssertEqual(initial.script, "hiragana")
        let repeated = try await engine.home()
        XCTAssertEqual(initial, repeated)

        let cards = CardQuery().browseRequest(script: "hiragana")
        let material = try await engine.cards(cards)
        let path: LibraryPages.Request = ["script": "path", "search": ""]
        let lessons = try await engine.lessons(script: "path")
        let chart = StatisticsChoices().engineRequest
        let totals = try await engine.statistics(chart)
        XCTAssertEqual(cache.preparedLessons(path), lessons)
        XCTAssertEqual(cache.preparedCards(cards), material)
        XCTAssertEqual(cache.preparedStatistics(chart), totals)
        XCTAssertNil(cache.preparedCards(CardQuery().browseRequest(script: "katakana")))
        let search = CardQuery(search: "a").browseRequest(script: "hiragana")
        _ = try await engine.cards(search)
        XCTAssertNil(cache.preparedCards(search))

        cache.invalidateCards()
        XCTAssertNil(cache.preparedHome)
        XCTAssertNil(cache.preparedCards(cards))
        XCTAssertNotNil(cache.preparedLessons(path))
        _ = try await engine.cards(cards)
        _ = try await engine.send("character.mark-known", ["symbol": "あ"])
        XCTAssertNil(cache.preparedLessons(path))
        XCTAssertNil(cache.preparedCards(cards))
        XCTAssertNil(cache.preparedStatistics(chart))
        let updated = try await engine.cards(cards)
        XCTAssertEqual(updated.learnedCount, 1)
    }

    func testTabsReuseOnlyCurrentSuccessfulLoads() {
        let now = ContinuousClock.now
        var visit = PageFreshness()
        XCTAssertFalse(visit.contains("original", now: now))
        visit.confirm("original", now: now)
        XCTAssertTrue(visit.contains("original", now: now.advanced(by: .seconds(59))))
        XCTAssertFalse(visit.contains("new profile", now: now))
        XCTAssertFalse(visit.contains("original", now: now.advanced(by: .seconds(60))))
    }

    func testDisabledAndReducedMotionSettleImmediatelyEvenMidVisit() {
        let forward = PageMotion(compact: true, forward: true, usesAnimations: true, reduceMotion: false)
        let backward = PageMotion(compact: true, forward: false, usesAnimations: true, reduceMotion: false)
        let sidebar = PageMotion(compact: false, forward: true, usesAnimations: true, reduceMotion: false)
        XCTAssertEqual(forward.shift * forward.remaining(at: 0.5), 7)
        XCTAssertEqual(backward.shift * backward.remaining(at: 0.5), -7)
        XCTAssertEqual(sidebar.shift, 0)
        XCTAssertEqual(sidebar.remaining(at: 0.5), 0.5)
        XCTAssertEqual(forward.remaining(at: 1), 0)
        for motion in [
            PageMotion(compact: true, forward: true, usesAnimations: false, reduceMotion: false),
            PageMotion(compact: true, forward: false, usesAnimations: true, reduceMotion: true),
        ] {
            XCTAssertFalse(motion.isEnabled)
            XCTAssertEqual(motion.shift, 0)
            XCTAssertEqual(motion.remaining(at: 0.5), 0)
        }
    }

    @MainActor
    func testOnlyAConfirmedSelectionCanAnimateOnce() {
        let navigation = Navigator()
        navigation.fitPages(AppPage.compactPages)
        XCTAssertFalse(navigation.takeEntrance(for: .learn))
        navigation.page = .decks
        XCTAssertTrue(navigation.movedForward)
        navigation.page = .cards
        XCTAssertTrue(navigation.movedForward)
        XCTAssertFalse(navigation.takeEntrance(for: .decks))
        XCTAssertTrue(navigation.takeEntrance(for: .cards))
        let visit = navigation.visit
        navigation.page = .cards
        XCTAssertFalse(navigation.takeEntrance(for: .cards))
        navigation.fitPages(AppPage.shownPages)
        XCTAssertEqual(navigation.visit, visit)
        navigation.page = .learn
        XCTAssertFalse(navigation.movedForward)
        XCTAssertTrue(navigation.takeEntrance(for: .learn))
        navigation.page = .reading
        navigation.fitPages(AppPage.compactPages)
        XCTAssertEqual(navigation.pageOverLearn, .reading)
        XCTAssertFalse(navigation.takeEntrance(for: .learn))
        navigation.fitPages(AppPage.shownPages)
        XCTAssertEqual(navigation.page, .reading)
        XCTAssertFalse(navigation.takeEntrance(for: .reading))
    }
}
