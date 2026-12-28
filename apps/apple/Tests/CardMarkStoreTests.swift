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
        XCTAssertEqual(store.difficultyRevision, 3)
        XCTAssertEqual(store.current(original), saved)
        XCTAssertTrue(saved.difficult)
        XCTAssertFalse(saved.saved)
    }

    func testMasteryRetiresAFlagWithoutUndoingANewerTap() async {
        let store = CardMarkStore()
        let flagged = CardMark(id: "word:美しい", difficult: true, saved: true)
        let mastered = CardMark(id: flagged.id, difficult: false, saved: true)
        let originalRevision = store.revision
        store.acceptReview(mastered, since: originalRevision)
        XCTAssertEqual(store.current(flagged), mastered)
        store.toggle(.difficult, on: flagged) { edit in
            XCTAssertTrue(edit.value)
            return flagged
        } report: { XCTFail($0.localizedDescription) }
        store.acceptReview(mastered, since: originalRevision)
        XCTAssertEqual(store.current(mastered), flagged)
        await store.finishWriting()
        store.acceptReview(mastered, since: originalRevision)
        XCTAssertEqual(store.current(mastered), flagged)
    }

    func testNewerTapOnOneMatchTargetDoesNotKeepAnotherTargetsRetiredFlag() async {
        let store = CardMarkStore()
        let reviewed = CardMark(id: "word:美しい", difficult: true, saved: true)
        let retired = CardMark(id: reviewed.id, difficult: false, saved: true)
        let other = CardMark(id: "word:美術", difficult: false, saved: false)
        let reviewRevision = store.revision
        store.toggle(.saved, on: other) { _ in
            CardMark(id: other.id, difficult: false, saved: true)
        } report: { XCTFail($0.localizedDescription) }
        await store.finishWriting()
        store.acceptReview(retired, since: reviewRevision)
        store.acceptReview(other, since: reviewRevision)
        XCTAssertEqual(store.current(reviewed), retired)
        XCTAssertTrue(store.current(other).saved)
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
