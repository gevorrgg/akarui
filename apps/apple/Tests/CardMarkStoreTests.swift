import XCTest
@testable import Akarui_macOS

/// Several actions in the same event-loop turn simulate taps before the first SQLite reply.
@MainActor
final class CardMarkStoreTests: XCTestCase {
    func testPendingTapsToggleTheVisibleStateAndPersistInOrder() async {
        let store = CardMarkStore()
        let original = CardMark(id: "opaque", difficult: false, saved: false)
        var saved = original
        var writes: [Bool] = []
        let save: @MainActor (CardMarkStore.Edit) async throws -> CardMark = { edit in
            writes.append(edit.value)
            saved[edit.field] = edit.value
            return saved
        }
        for field in [CardMark.Field.difficult, .saved, .difficult, .difficult, .saved] {
            store.toggle(field, on: original, save: save) { XCTFail($0.localizedDescription) }
        }
        XCTAssertFalse(store.current(original).saved)
        XCTAssertTrue(store.current(original).difficult)
        await store.finishWriting()
        XCTAssertEqual(writes, [true, true, false, true, false])
        XCTAssertEqual(store.current(original), saved)
        XCTAssertTrue(saved.difficult)
        XCTAssertFalse(saved.saved)
    }

    func testFailedFlagDoesNotUndoOrContaminateAQueuedBookmark() async {
        let store = CardMarkStore()
        let original = CardMark(id: "opaque", difficult: false, saved: false)
        var errors = 0
        let save: @MainActor (CardMarkStore.Edit) async throws -> CardMark = { edit in
            if edit.field == .difficult { throw DatabaseError(message: "Cannot write") }
            var saved = original
            saved[edit.field] = edit.value
            return saved
        }
        for field in [CardMark.Field.difficult, .saved] {
            store.toggle(field, on: original, save: save) { _ in errors += 1 }
        }
        XCTAssertTrue(store.current(original).difficult)
        XCTAssertTrue(store.current(original).saved)
        await store.finishWriting()
        XCTAssertFalse(store.current(original).difficult)
        XCTAssertTrue(store.current(original).saved)
        XCTAssertEqual(errors, 1)
        store.invalidate()
        XCTAssertEqual(store.current(original), original)
    }
}
