import Foundation
import Observation

/// What the Reading page and the reader share: the library, the history, and what the learner knows
/// (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
@MainActor
@Observable
final class ReadingState {
    /// Only the pushed edition, never an archive of previously opened texts.
    /// The bundled text is immutable. Knowledge, marks and completion stay live.
    private struct Visit {
        let document: ReadingDocument
        let hiraganaOnly: Bool
    }

    private var visit: Visit?
    // A scroll updates only the bookmark, never observers of the document or window title.
    @ObservationIgnored private var currentParagraph: Int?
    @ObservationIgnored private var visitRevision = 0
    let suggestions = QuickReadingSession()
    private(set) var library: ReadingLibrary?
    private(set) var history: ReadingHistory?
    private(set) var profile = ReaderProfile.empty
    private var profileVersion: Int?
    private(set) var knownWords: Set<String> = []
    var completionText: String {
        let entries = historySnapshot.newestFirst
        let read = entries.filter { $0.finishedAt != nil }.count
        return "\(read) read · \(entries.count - read) in progress"
    }
    private(set) var historySnapshot = ReadingHistory.Snapshot()
    private(set) var categories: [ReadingCategory] = []
    private(set) var textCount = 0
    private(set) var problem: String?
    @ObservationIgnored private var opening: Task<Void, Never>?
    /// Goes up when the history changes, so lists showing it reload.
    private(set) var historyVersion = 0

    func open() async {
        guard library == nil, problem == nil else { return }
        if let opening { return await opening.value }
        // The reader and its library may appear together when restoring a document.
        // Open both SQLite files once, outside the sidebar's layout transaction.
        let task = Task { await loadLibrary() }
        opening = task
        await task.value
        opening = nil
    }

    private func loadLibrary() async {
        do {
            let (library, history) = try await Task.detached(priority: .userInitiated) {
                try (ReadingLibrary.openBundled(), ReadingHistory.openDefault())
            }.value
            let categories = try await library.categories()
            let textCount = try await library.textCount()
            let entries = await history.snapshot()
            self.history = history
            self.categories = categories
            self.textCount = textCount
            historySnapshot = entries
            historyVersion += 1
            self.library = library
        } catch {
            problem = error.localizedDescription
        }
    }

    /// The learner's characters and their strength, as the engine has them now.
    func reloadProfile(from state: AppState) async {
        let requested = state.progressVersion
        guard profileVersion != requested,
              let result = try? await state.engine.send("reading.profile", as: ReaderProfileResult.self),
              !Task.isCancelled, requested == state.progressVersion else {
            return
        }

        profileVersion = requested
        knownWords = Set(result.knownWords ?? [])
        profile = ReaderProfile(
            strengths: Dictionary(result.characters.map { ($0.symbol, $0.strength) }, uniquingKeysWith: max),
            strongStrength: result.strongStrength
        )
    }

    func reloadHistory() async {
        historySnapshot = await history?.snapshot() ?? ReadingHistory.Snapshot()
        historyVersion += 1
    }

    func retainedDocument(uid: String, hiraganaOnly: Bool) -> ReadingDocument? {
        guard let visit, visit.document.summary.uid == uid, visit.hiraganaOnly == hiraganaOnly else { return nil }
        return visit.document
    }

    /// Switching sections or inspecting a character does not open the text again.
    /// A cancelled read cannot replace the next visit or increment its open count.
    func openDocument(uid: String, hiraganaOnly: Bool, engine: EngineConnection) async throws -> ReadingDocument {
        if let retained = retainedDocument(uid: uid, hiraganaOnly: hiraganaOnly) { return retained }
        let revision = visitRevision
        await open()
        guard let library else { throw DatabaseError(message: problem ?? "The library is unavailable.") }
        let document = try await library.document(uid: uid, hiraganaOnly: hiraganaOnly) { words in
            await PracticeWords.available(in: words, engine: engine)
        }
        try Task.checkCancellation()
        guard revision == visitRevision else { throw CancellationError() }
        if let retained = retainedDocument(uid: uid, hiraganaOnly: hiraganaOnly) { return retained }

        let summary = document.summary
        currentParagraph = nil
        visit = Visit(document: document, hiraganaOnly: hiraganaOnly)
        await history?.recordOpening(uid: summary.uid, title: summary.title, hiraganaOnly: summary.isHiraganaEdition)
        await reloadHistory()
        guard revision == visitRevision else { throw CancellationError() }
        return document
    }

    /// Called only when the text itself leaves its navigation history.
    func closeDocument() {
        visitRevision += 1
        visit = nil
        currentParagraph = nil
    }

    func savedParagraph(for uid: String) -> Int {
        if let visit, visit.document.summary.uid == uid, let paragraph = currentParagraph { return paragraph }
        return entry(uid)?.paragraph ?? 0
    }

    func setFinished(_ uid: String, _ isFinished: Bool) async {
        await history?.setFinished(uid: uid, isFinished)
        await reloadHistory()
    }

    func recordPosition(_ uid: String, paragraph: Int) {
        guard visit?.document.summary.uid == uid else { return }
        currentParagraph = paragraph
        Task { [history] in await history?.recordPosition(uid: uid, paragraph: paragraph) }
    }

    func entry(_ uid: String) -> ReadingHistory.Entry? {
        historySnapshot.byUid[uid]
    }

    func categoryName(_ id: String?) -> String? {
        guard let id else { return nil }
        return categories.first { $0.id == id }?.name
    }
}
