import Foundation
import Observation

/// What the Reading page and the reader share: the library, the history, and what the learner knows
/// (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
@MainActor
@Observable
final class ReadingState {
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
    /// Goes up when the history changes, so lists showing it reload.
    private(set) var historyVersion = 0

    func open() async {
        guard library == nil, problem == nil else {
            return
        }

        do {
            let library = try ReadingLibrary.openBundled()
            history = try ReadingHistory.openDefault()
            categories = try await library.categories()
            textCount = try await library.textCount()
            self.library = library
            await reloadHistory()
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

    func recordOpening(_ summary: ReadingTextSummary) async {
        await history?.recordOpening(uid: summary.uid, title: summary.title)
        await reloadHistory()
    }

    func setFinished(_ uid: String, _ isFinished: Bool) async {
        await history?.setFinished(uid: uid, isFinished)
        await reloadHistory()
    }

    func recordPosition(_ uid: String, paragraph: Int) async {
        await history?.recordPosition(uid: uid, paragraph: paragraph)
    }

    func entry(_ uid: String) -> ReadingHistory.Entry? {
        historySnapshot.byUid[uid]
    }

    func categoryName(_ id: String?) -> String? {
        guard let id else { return nil }
        return categories.first { $0.id == id }?.name
    }
}
