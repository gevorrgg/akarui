import SwiftUI
import XCTest
@testable import Akarui_macOS

/// Use the real JavaScriptCore page and a disposable SQLite database. In particular,
/// opening a searchable preview must not commit the plan the learner hasn't started.
@MainActor
final class MyPathTests: XCTestCase {
    func testCourseCompletionIsIndependentOfBrowsingAndLessonCaptionsUseRealWords() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("course.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let path = try await engine.lessons(script: "path")
        XCTAssertEqual(path.overall.completed, 0)
        XCTAssertEqual(path.overall.total, Set(path.levels?.flatMap(\.decks).map(\.id) ?? []).count)
        XCTAssertEqual(path.overall.label, "0%")
        _ = try await engine.send("kana.mark-known", ["script": .string("hiragana")])
        let alphabet = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(alphabet.overall.completed, alphabet.levels?.flatMap(\.decks).count)
        XCTAssertEqual(alphabet.progress?.label, "104 / 104")
        for shelf in ["path", "kanji", "katakana", "words"] {
            let library = try await engine.lessons(script: shelf)
            XCTAssertEqual(library.overall, alphabet.overall)
        }
        let search = try await engine.lessons(script: "words", search: "学校")
        XCTAssertEqual(search.overall, alphabet.overall)
        let school = try XCTUnwrap(search.results?.first { $0.id == "topic-words-school" })
        let detail = try await engine.send("deck", ["id": .string(school.id)], as: DeckDetail.self)
        XCTAssertTrue(detail.words.map(\.text).contains(school.preview))
        XCTAssertFalse(school.description.isEmpty)
        XCTAssertGreaterThan(detail.words.count, 1)
        XCTAssertTrue(detail.words.allSatisfy { !$0.meaning.isEmpty })
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    /// Exercise the real SwiftUI buttons using only this process's own AppKit
    /// hierarchy. This also runs on hosts without cross-app UI automation rights.
    func testPressingHeadingsAndFutureLessonLinks() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("path.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let path = try await engine.lessons(script: "path")
        let disclosures = PathDisclosures(preferences: nil)
        let first = try XCTUnwrap(path.levels?.first)
        var selected = ""
        let lessons = LessonList(library: path, disclosures: disclosures,
                                 positions: LessonPositions(), shelf: "path") { selected = $0 }
        let host = NSHostingView(rootView: lessons)
        let frame = NSRect(x: 0, y: 0, width: 720, height: 560)
        let window = NSWindow(contentRect: frame, styleMask: [.titled], backing: .buffered, defer: false)
        window.contentView = host
        window.orderBack(nil)
        defer { window.orderOut(nil) }

        func click(_ distanceFromTop: CGFloat) async throws {
            try await Task.sleep(for: .milliseconds(220))
            let point = NSPoint(x: 115, y: host.frame.height - distanceFromTop)
            let events = try [NSEvent.EventType.leftMouseDown, .leftMouseUp].map { type in
                try XCTUnwrap(NSEvent.mouseEvent(with: type, location: point, modifierFlags: [],
                    timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
                    context: nil, eventNumber: 1, clickCount: 1, pressure: 1))
            }
            for event in events { NSApp.postEvent(event, atStart: false) }
            try await Task.sleep(for: .milliseconds(100))
        }

        try await click(22)
        XCTAssertFalse(disclosures.isExpanded(first))
        try await click(66)
        try await click(132)
        XCTAssertEqual(selected, "kana-katakana-a")
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    func testSharedSourceAndDisclosures() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("path.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let previous = try database.generalText()
        let home = try await engine.send("home", as: HomeState.self)
        let path = try await engine.lessons(script: "path")
        XCTAssertEqual(path.script, "path")
        let stages = try XCTUnwrap(path.levels)
        XCTAssertEqual(stages.map(\.id), [11, 12, 5, 4, 3, 2, 1, 0])
        XCTAssertEqual(path.progress?.label, "Hiragana · 0/104")
        XCTAssertEqual(stages.filter(\.isCurrent).map(\.name), ["Hiragana"])
        let current = stages.flatMap(\.decks).filter(\.isCurrent)
        XCTAssertEqual(current.count, 1)
        XCTAssertEqual("Hiragana · " + (current.first?.name ?? ""), home.lessonName)
        XCTAssertEqual(stages.first?.totalCount, 104)
        let hiragana = try XCTUnwrap(stages.first)
        let preferencesName = "app.akarui.path.tests.\(UUID().uuidString)"
        let preferences = try XCTUnwrap(UserDefaults(suiteName: preferencesName))
        defer { preferences.removePersistentDomain(forName: preferencesName) }
        let disclosures = PathDisclosures(preferences: preferences)
        XCTAssertTrue(disclosures.isExpanded(hiragana))
        disclosures.toggle(hiragana)
        let collapsed = LessonOutline(library: path, disclosures: disclosures)
        XCTAssertEqual(collapsed.rows.count, stages.count)
        let restored = PathDisclosures(preferences: preferences)
        XCTAssertTrue(restored.isExpanded(hiragana), "A fresh visit opens the active lesson")
        restored.toggle(hiragana)
        XCTAssertFalse(restored.isExpanded(hiragana))
        let matches = try await engine.lessons(script: "path", search: "Count 1 to 5")
        XCTAssertTrue(matches.results?.contains { $0.name == "Count 1 to 5" } == true)
        XCTAssertFalse(restored.isExpanded(hiragana))
        XCTAssertEqual(try database.generalText(), previous)
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    func testDisclosureRevealsMeasuredRowsInOrderAndNeverTruncatesTheOpenShelf() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("disclosure.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let library = try await engine.lessons(script: "kanji")
        let stage = try XCTUnwrap(library.levels?.first)
        let shelf = library.script
        let disclosures = PathDisclosures(preferences: nil)
        let moving = [stage.id: 4]
        let initial = LessonOutline(library: library, disclosures: disclosures)
        let tail = try XCTUnwrap(stage.decks.last?.id)
        XCTAssertTrue(initial.rows.contains { $0.id == tail })
        disclosures.toggle(stage, shelf: shelf)
        let closing = LessonOutline(library: library, disclosures: disclosures, movingSections: moving)
        XCTAssertFalse(closing.rows.contains { $0.id == tail })
        let edges = closing.reveals.values.sorted { $0.index < $1.index }
        XCTAssertEqual(edges.count, 4)
        XCTAssertEqual(edges.map { $0.visibleFraction(at: 0.375) }, [1, 0.5, 0, 0])
        XCTAssertTrue(edges.allSatisfy { !$0.expanding })

        // Reverse the press before the original close has completed.
        disclosures.toggle(stage, shelf: shelf)
        let opening = LessonOutline(library: library, disclosures: disclosures, movingSections: moving)
        XCTAssertEqual(opening.rows.map(\.id), closing.rows.map(\.id))
        XCTAssertTrue(opening.reveals.values.allSatisfy(\.expanding))
        let complete = LessonOutline(library: library, disclosures: disclosures)
        XCTAssertEqual(complete.rows.map(\.id), initial.rows.map(\.id))
        XCTAssertEqual(complete.initialTarget, initial.initialTarget)
        XCTAssertTrue(complete.reveals.isEmpty)
    }

    /// A full N5 after skipping kana needs more than a token scroll past the
    /// first two headings. Reopening it must prefer the learner's last offset.
    func testDeepInitialPositionAndRestorationInAWindow() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("path.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        for script in ["hiragana", "katakana"] {
            _ = try await engine.send("kana.mark-known", ["script": .string(script)])
        }
        _ = try await engine.send("profile.activate", ["id": "writer"])
        let library = try await engine.lessons(script: "kanji")
        let n5 = try XCTUnwrap(library.levels?.first { $0.id == 5 })
        for summary in n5.decks.prefix(11) {
            let lesson = try await engine.send("deck", ["id": .string(summary.id)], as: DeckDetail.self)
            for character in lesson.kanji {
                _ = try await engine.send("character.mark-known", ["symbol": .string(character.symbol)])
            }
        }
        let path = try await engine.lessons(script: "path")
        let positions = LessonPositions()
        let frame = NSRect(x: 0, y: 0, width: 720, height: 480)
        let window = NSWindow(contentRect: frame, styleMask: [.titled], backing: .buffered, defer: false)
        defer { window.orderOut(nil) }
        func show() async throws {
            let lessons = LessonList(library: path, disclosures: PathDisclosures(preferences: nil),
                                     positions: positions, shelf: "path", open: { _ in })
            window.contentView = NSHostingView(rootView: lessons)
            window.orderBack(nil)
            try await Task.sleep(for: .milliseconds(300))
        }
        try await show()
        XCTAssertGreaterThan(positions.offset(for: "path") ?? 0, 120)
        window.contentView = nil
        positions.anchors["path"] = nil
        XCTAssertFalse(positions.scrolled.contains("path"), "Automatic placement is not a scroll gesture.")
        positions.scrolled.insert("path")
        positions.remember(141, for: "path")
        try await show()
        XCTAssertEqual(positions.offset(for: "path") ?? 0, 141, accuracy: 2)
    }

    func testPositioningAnEstablishedCourseDoesNotReassignWords() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("path.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        for script in ["hiragana", "katakana"] {
            _ = try await engine.send("kana.mark-known", ["script": .string(script)])
        }
        let path = try await engine.lessons(script: "path")
        let current = try XCTUnwrap(path.levels?.first(where: \.isCurrent))
        XCTAssertEqual(current.id, 5)
        let outline = LessonOutline(library: path, disclosures: PathDisclosures(preferences: nil))
        XCTAssertEqual(outline.initialTarget, "lesson-5-1")
        XCTAssertEqual(current.decks.first?.topicHeading, "Numbers & Counters")
        XCTAssertEqual(current.decks.filter { $0.script == "kanji" }.prefix(2).map(\.id), ["lesson-5-1", "lesson-5-2"])
        XCTAssertFalse(current.decks.contains { $0.preview == "数値" || $0.preview == "指数" })
        XCTAssertEqual(outline.rows.filter {
            if case .stage = $0 { return true }
            return false
        }.count, 8)
        let titles = outline.rows.compactMap { row -> String? in
            if case .topic(_, let title, _) = row { return title }
            return nil
        }
        XCTAssertEqual(titles, current.decks.compactMap(\.topicHeading))
        XCTAssertGreaterThan(titles.count, 1)
        for (index, row) in outline.rows.enumerated() {
            guard case .topic(let firstLesson, _, let firstInStage) = row else { continue }
            if !firstInStage {
                guard case .lesson(_, _, true) = outline.rows[index - 1] else {
                    return XCTFail("The preceding lesson must not draw a divider above a topic.")
                }
            }
            guard case .lesson(let lesson, true, _) = outline.rows[index + 1] else {
                return XCTFail("The first lesson must follow its caption directly.")
            }
            XCTAssertEqual(lesson.id, firstLesson)
        }
        XCTAssertEqual(path.levels?.prefix(2).map { $0.learnedCount ?? 0 }, [104, 104])
        let positions = LessonPositions()
        positions.remember(230, for: "path")
        XCTAssertEqual(positions.offset(for: "path"), 230)
        XCTAssertNil(positions.offset(for: "words"))
        let before = try database.generalText()
        let search = try await engine.lessons(script: "words", search: "utsukushii")
        XCTAssertTrue(search.results?.contains { $0.id == "topic-words-adjectives" } == true)
        XCTAssertEqual(try database.generalText(), before)
    }

    /// A path row and a library row share the catalogue ID but may intentionally
    /// open different sets of words. Peek must use the same address as a click.
    func testCurrentWordTurnKeepsTheLibraryLessonAvailable() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("words.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        for script in ["hiragana", "katakana"] {
            _ = try await engine.send("kana.mark-known", ["script": .string(script)])
        }
        for character in ["学", "生"] {
            _ = try await engine.send("character.mark-known", ["symbol": .string(character)])
        }
        let before = try database.generalText()
        let home = try await engine.send("home", as: HomeState.self)
        let path = try await engine.lessons(script: "path")
        let current = try XCTUnwrap(path.levels?.flatMap(\.decks).first(where: \.isCurrent))
        XCTAssertEqual(current.id, "topic-words-school")
        XCTAssertNotEqual(current.detailId, current.id)
        let turn = try await engine.send("deck", ["id": .string(current.detailId)], as: DeckDetail.self)
        XCTAssertEqual(turn.words.map(\.text), ["学生"])
        XCTAssertEqual(home.nextSymbol, "学生")
        let library = try await engine.lessons(script: "words", search: "学生")
        let school = try XCTUnwrap(library.results?.first { $0.id == current.id })
        XCTAssertEqual(school.detailId, school.id)
        let full = try await engine.send("deck", ["id": .string(school.detailId)], as: DeckDetail.self)
        XCTAssertTrue(full.words.contains { $0.text == "学校" })
        XCTAssertEqual(try database.generalText(), before)
        let focus = SessionFocus(wordDeckId: turn.id)
        let introduction = try await engine.send("session.start", focus.request, as: SessionStep.self)
        XCTAssertEqual(introduction.word?.text, "学生")
    }
}
