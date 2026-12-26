import Foundation

/// Decoded, read-only pages on the engine's serial queue. Never cache search terms. Every
/// write clears the pages; the short lifetime also refreshes strength and due-today counts
/// when a window stays open without a write. Keys include the script, level and filter.
final class LibraryPages {
    typealias Request = [String: JSONValue]

    private var expires = ContinuousClock.now.advanced(by: .seconds(60))
    private var lessons: [Request: DeckLibrary] = [:]
    private var cards: [Request: BrowseState] = [:]

    func readLessons(_ request: Request, load: () throws -> DeckLibrary) rethrows -> DeckLibrary {
        guard canReuse(request) else { return try load() }
        if let page = lessons[request] { return page }
        let page = try load()
        lessons[request] = page
        return page
    }

    func readCards(_ request: Request, load: () throws -> BrowseState) rethrows -> BrowseState {
        guard canReuse(request) else { return try load() }
        if let page = cards[request] { return page }
        let page = try load()
        cards[request] = page
        return page
    }

    private func canReuse(_ request: Request) -> Bool {
        if ContinuousClock.now >= expires {
            lessons.removeAll()
            cards.removeAll()
            expires = ContinuousClock.now.advanced(by: .seconds(60))
        }
        return (request["search"]?.text ?? "").isEmpty
    }
}
