import QuartzCore
import SwiftUI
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
    func testFoldingLevelsDoesNotInvalidateStatistics() {
        var choices = StatisticsChoices()
        let initialKey = choices.reloadKey
        let request = choices.engineRequest
        XCTAssertTrue(choices.levelsExpanded)
        choices.levelsExpanded = false
        XCTAssertEqual(choices.reloadKey, initialKey)
        XCTAssertEqual(choices.engineRequest, request)
    }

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
        var visit = PageFreshness<String>()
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
    func testMacMotionTracksTheVisibleRouteNotJustSidebarChanges() {
        let navigator = Navigator()
        navigator.page = .reading
        let library = navigator.location
        let visit = navigator.visit
        navigator.push(.text("aozora:048061", hiraganaOnly: false), in: .reading)
        let reader = navigator.location
        XCTAssertNotEqual(library, reader)
        XCTAssertTrue(navigator.detailPath(for: .reading).wrappedValue.isEmpty)
        navigator.push(.character("鼻"), in: .reading)
        XCTAssertNotEqual(navigator.location, reader)
        navigator.detailPath(for: .reading).wrappedValue = []
        XCTAssertEqual(navigator.location, reader)
        navigator.readingPath.removeAll()
        XCTAssertEqual(navigator.location, library)
        XCTAssertEqual(navigator.visit, visit)
        navigator.cardsPath.append(.word("word:学校"))
        navigator.openSearchFields.insert(.reading)
        navigator.page = .reading
        XCTAssertEqual(navigator.location, library, "Background edits and search are not page transitions.")

        navigator.page = .profile
        navigator.push(.practice(.home), in: .profile)
        let exercises = navigator.location
        navigator.push(.practice(.settings), in: .profile)
        XCTAssertNotEqual(navigator.location, exercises)
        navigator.profilePath.removeLast()
        XCTAssertEqual(navigator.location, exercises)
    }

    @MainActor
    func testMacSidebarDissolveCanBeInterruptedAndCancelled() throws {
        let column = CALayer()
        MacPageTransition.updateTransition(on: column, enabled: true)
        let first = try XCTUnwrap(column.animation(forKey: "transition") as? CATransition)
        XCTAssertTrue(MacPageTransition.owns(first))
        XCTAssertEqual(first.type, .fade)
        XCTAssertEqual(first.duration, 0.16)

        MacPageTransition.updateTransition(on: column, enabled: true)
        XCTAssertEqual(column.animationKeys(), ["transition"])
        let replacement = try XCTUnwrap(column.animation(forKey: "transition"))
        XCTAssertTrue(MacPageTransition.owns(replacement))
        XCTAssertLessThan(replacement.duration, first.duration)
        MacPageTransition.updateTransition(on: column, enabled: false)
        XCTAssertNil(column.animation(forKey: "transition"))

        column.add(CATransition(), forKey: "transition")
        XCTAssertFalse(MacPageTransition.owns(column.animation(forKey: "transition")))
        MacPageTransition.updateTransition(on: column, enabled: false)
        XCTAssertNotNil(column.animation(forKey: "transition"))
    }

    @MainActor
    func testOnlyAConfirmedSelectionCanAnimateOnce() {
        let navigation = Navigator()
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
        XCTAssertEqual(navigation.visit, visit)
        navigation.page = .learn
        XCTAssertFalse(navigation.movedForward)
        XCTAssertTrue(navigation.takeEntrance(for: .learn))
        navigation.page = .reading
        XCTAssertEqual(navigation.page, .reading)
        XCTAssertFalse(navigation.takeEntrance(for: .learn))
        XCTAssertTrue(navigation.takeEntrance(for: .reading))
        XCTAssertFalse(navigation.takeEntrance(for: .reading))
    }
}

/// A section switch is not a Back action. Simulate callbacks from a departing
/// stack separately from an intentional pop in the current one.
@MainActor
final class SectionNavigationTests: XCTestCase {
    func testDepartingStackCannotClearHistoryOrPushIntoTheNextSection() {
        let navigator = Navigator()
        navigator.page = .profile
        let exercises = navigator.history(for: .profile)
        exercises.wrappedValue = [.practice(.home), .practice(.settings)]

        navigator.page = .cards
        navigator.push(.word("word:学校"), in: .cards)
        let cards = navigator.history(for: .cards)
        exercises.wrappedValue = []
        navigator.push(.practice(.home), in: .profile)
        XCTAssertEqual(navigator.profilePath, [.practice(.home), .practice(.settings)])
        XCTAssertEqual(cards.wrappedValue, [.word("word:学校")])

        navigator.page = .profile
        cards.wrappedValue = []
        XCTAssertEqual(navigator.history(for: .profile).wrappedValue, [.practice(.home), .practice(.settings)])
        let visit = navigator.visit
        navigator.history(for: .profile).wrappedValue = [.practice(.home)]
        XCTAssertEqual(navigator.profilePath, [.practice(.home)])
        XCTAssertEqual(navigator.cardsPath, [.word("word:学校")])
        XCTAssertEqual(navigator.visit, visit, "Back within a section is not a new page entrance.")
    }

    func testOnlySwitchingWithAnOpenDestinationRebindsTheSidebarSelection() {
        let navigator = Navigator()
        navigator.page = .decks
        navigator.page = .cards
        XCTAssertEqual(navigator.sidebarContext, 0)
        navigator.push(.character("山"), in: .cards)
        navigator.page = .cards
        XCTAssertEqual(navigator.sidebarContext, 0)
        navigator.page = .profile
        XCTAssertEqual(navigator.sidebarContext, 1)
        navigator.page = .cards
        XCTAssertEqual(navigator.sidebarContext, 2)
        navigator.page = .cards
        XCTAssertEqual(navigator.sidebarContext, 2)
    }

    func testSwitchingSectionsKeepsTheBookButPoppingItsCharacterDoesNotCloseIt() {
        let navigator = Navigator()
        navigator.page = .reading
        let book = PageRoute.text("aozora:048061", hiraganaOnly: false)
        navigator.push(book, in: .reading)
        let detail = navigator.detailPath(for: .reading)
        XCTAssertTrue(detail.wrappedValue.isEmpty)
        navigator.page = .learn
        navigator.page = .reading
        XCTAssertEqual(navigator.sidebarContext, 0)
        XCTAssertEqual(navigator.readingPath, [book])
        navigator.push(.character("鼻"), in: .reading)
        XCTAssertEqual(detail.wrappedValue, [.character("鼻")])
        detail.wrappedValue = []
        XCTAssertEqual(navigator.readingPath, [book])
        navigator.readingPath = []
        detail.wrappedValue = [.character("鼻")]
        XCTAssertTrue(navigator.readingPath.isEmpty, "A late stack write cannot reopen the book.")
    }

    func testReadingModeAndLessonSurviveSwitchesWithoutLeakingBetweenWindows() {
        let first = Navigator()
        let second = Navigator()
        let reader = PageRoute.text("akarui:hiragana-011", hiraganaOnly: true)
        first.page = .reading
        first.push(reader, in: .reading)
        first.push(.character("日"), in: .reading)
        first.page = .decks
        first.push(.deck("topic-words-drinks"), in: .decks)
        first.openSearchFields.insert(.decks)
        second.page = .reading
        second.push(.text("akarui:hiragana-011", hiraganaOnly: false), in: .reading)

        first.page = .reading
        XCTAssertEqual(first.history(for: .reading).wrappedValue, [reader, .character("日")])
        XCTAssertEqual(second.readingPath, [.text("akarui:hiragana-011", hiraganaOnly: false)])
        XCTAssertEqual(first.lessonsPath, [.deck("topic-words-drinks")])
        XCTAssertTrue(second.lessonsPath.isEmpty)
        XCTAssertTrue(second.openSearchFields.isEmpty)
    }

    func testResettingOneCardViewportDoesNotScrollTheOtherGridOrAnotherWindow() {
        let library = CardsBrowser()
        let anotherWindow = CardsBrowser()
        library.wordPosition.position.scrollTo(x: 0, y: 320)
        library.characterPosition.position.scrollTo(x: 0, y: 96)
        library.characterPosition.reset()

        XCTAssertEqual(library.characterPosition.position.edge, .top)
        XCTAssertEqual(library.wordPosition.position.point, CGPoint(x: 0, y: 320))
        XCTAssertEqual(anotherWindow.wordPosition.position.edge, .top)
    }
}
