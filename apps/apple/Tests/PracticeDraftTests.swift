import XCTest
@testable import Akarui_macOS

/// Exercise the actual editor's insert (not swap) operation, including diagonal drops.
@MainActor final class PracticeDraftTests: XCTestCase {
    func testEditorUsesTheExistingMenuAndNeverSavesAnUnconfirmedDraft() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("draft.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let home = try await engine.send("home", as: HomeState.self)
        let menu = home.quickPracticeLibrary
        XCTAssertEqual(menu.pinned, home.quickPractice)
        XCTAssertEqual(menu.pinned, menu.defaults)
        let original = try database.generalText()
        for source in menu.pinned.indices {
            for target in menu.pinned.indices {
                var draft = PracticeDraft(menu)
                let pin = menu.pinned[source]
                draft.move(pin.id, to: target)
                XCTAssertEqual(draft.pins[target], pin)
                XCTAssertEqual(draft.pins.filter { $0 != pin }, menu.pinned.filter { $0 != pin })
                let choices = draft.choices(for: pin)
                XCTAssertTrue(choices.contains(pin))
                XCTAssertFalse(choices.contains { $0 != pin && (draft.pins.contains($0) || !$0.available) })
                draft.replace(pin, with: try XCTUnwrap(choices.first { $0 != pin }))
                XCTAssertEqual(Set(draft.pins).count, 4)
                draft.reset()
                XCTAssertEqual(draft.pins, menu.defaults)
            }
        }
        XCTAssertEqual(try database.generalText(), original)
        XCTAssertTrue(try database.allReviews().isEmpty)
    }
}
