import XCTest
@testable import Akarui_macOS

/// Exercise actual SQLite writes and native image preparation, not a mock profile service.
final class ProfileTests: XCTestCase {
    func testPhotoCropDraftAndRestartKeepStatisticsAndQuickPractice() async throws {
        let file = try TestFolder.make().appendingPathComponent("profile.sqlite")
        let database = try ProgressDatabase.open(at: file)
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let original = try await LearnerIdentity.load(from: engine)
        XCTAssertNotNil(original.illustration)
        XCTAssertNil(original.photo)
        let previous = try database.generalText()
        let pins = try await engine.send("quick.list")
        let chart = StatisticsChoices().engineRequest
        let statistics = try await engine.statistics(chart)
        var draft = original
        XCTAssertTrue(draft.changes(from: original).isEmpty)
        draft.name = "  "
        XCTAssertFalse(draft.isValid)
        draft.name = String(repeating: "名", count: 81)
        XCTAssertFalse(draft.isValid)

        let presentation = try await engine.send("identity.get")
        let illustration = try XCTUnwrap(presentation["illustration"]?.text)
        let source = try XCTUnwrap(Data(base64Encoded: illustration))
        let photo = try await ProfilePhoto.prepare(bytes: source)
        XCTAssertEqual(photo.image.width, 256)
        XCTAssertEqual(photo.image.height, 256)
        XCTAssertTrue(photo.base64.hasPrefix("/9j/"))
        XCTAssertLessThanOrEqual(photo.base64.utf8.count, 128 * 1024)
        draft.photo = photo
        draft.applySuggestion(try await LearnerIdentity.suggest(from: engine, previousName: original.name))
        XCTAssertNotEqual(draft.name, original.name)
        XCTAssertEqual(draft.photo?.base64, photo.base64)
        XCTAssertEqual(try database.generalText(), previous, "Dismissing this draft must be a no-op.")

        draft.name = "  北の森  "
        let saved = try await draft.saving(in: engine, changes: draft.changes(from: original))
        XCTAssertEqual(saved.name, "北の森")
        XCTAssertEqual(engine.libraryPages.preparedStatistics(chart), statistics)
        let currentPins = try await engine.send("quick.list")
        XCTAssertEqual(currentPins, pins)
        let restarted = try await EngineConnection.start(progress: database, hasAudio: false)
        let restored = try await LearnerIdentity.load(from: restarted)
        XCTAssertEqual(restored.name, saved.name)
        XCTAssertEqual(restored.photo?.base64, photo.base64)
        XCTAssertEqual(restored.avatarId, draft.avatarId)
        draft = restored
        draft.photo = nil
        let removal = draft.changes(from: restored)
        XCTAssertEqual(removal, ["photo": .null])
        _ = try await restarted.send("identity.save", ["name": .string("Synced name")])
        let removed = try await draft.saving(in: restarted, changes: removal)
        XCTAssertEqual(removed.name, "Synced name")
        XCTAssertNil(removed.photo)
        XCTAssertNotNil(removed.illustration)
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    #if DEBUG
    func testScratchProfilesCannotAccessThePersonalSyncFolder() throws {
        let suite = "app.akarui.profile.\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let existing = DevicePreferences(defaults: defaults, arguments: [])
        existing.syncFolderBookmark = Data([1])
        let testArguments = ["-AkaruiTestProgress", "demo"]
        let isolated = DevicePreferences(defaults: defaults, arguments: testArguments)
        XCTAssertFalse(isolated.hasSyncFolder)
        isolated.syncFolderBookmark = Data([2])
        XCTAssertEqual(DevicePreferences(defaults: defaults, arguments: testArguments).syncFolderBookmark, Data([2]))
        XCTAssertFalse(DevicePreferences(defaults: defaults, arguments: ["-AkaruiFreshProgress"]).hasSyncFolder)
        XCTAssertEqual(existing.syncFolderBookmark, Data([1]))
    }
    #endif

    func testSymbolsSharedByQuickPracticeAndExerciseLists() {
        for (pin, category) in [("listening", "listener"), ("handwriting", "writer"), ("words", "vocabulary"),
                                ("saved-words", "saved-characters"), ("difficult-words", "difficult"),
                                ("on-choice", "reading"), ("kun-choice", "reading")] {
            XCTAssertEqual(PracticePin(id: pin, name: "", available: true).icon, ExerciseSymbol.name(for: category))
        }
    }
}
