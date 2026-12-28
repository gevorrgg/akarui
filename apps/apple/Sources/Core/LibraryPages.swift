import Foundation
import os

/// Decoded snapshots are produced on the serial engine queue. SwiftUI can synchronously
/// borrow a warm first page without waiting for JavaScript, SQLite or another transaction.
/// Never hold the lock while decoding, executing a command or building a view.
final class LibraryPages: Sendable {
    typealias Request = [String: JSONValue]

    private struct Snapshots: Sendable {
        var expires = ContinuousClock.now.advanced(by: .seconds(60))
        var lessons: [Request: DeckLibrary] = [:]
        var cards: [Request: BrowseState] = [:]
        var statistics: (request: Request, page: StatisticsState)?
        var home: HomeState?
    }

    private let snapshots = OSAllocatedUnfairLock(initialState: Snapshots())

    /// Strength and due dates can age even without a local write.
    private func current<Value: Sendable>(_ read: @Sendable (inout Snapshots) -> Value) -> Value {
        snapshots.withLock { pages in
            if ContinuousClock.now >= pages.expires { pages = Snapshots() }
            return read(&pages)
        }
    }

    /// The initial engine open already returns the home presentation. The system can
    /// recreate Learn on its first sidebar visit; reuse it just like any other snapshot.
    func setHome(_ home: HomeState) {
        current { $0.home = home }
    }

    var preparedHome: HomeState? { current { $0.home } }

    func preparedLessons(_ request: Request) -> DeckLibrary? {
        current { $0.lessons[request] }
    }

    func preparedCards(_ request: Request) -> BrowseState? {
        current { $0.cards[request] }
    }

    func preparedStatistics(_ request: Request) -> StatisticsState? {
        current { $0.statistics?.request == request ? $0.statistics?.page : nil }
    }

    func readLessons(_ request: Request, load: () throws -> DeckLibrary) rethrows -> DeckLibrary {
        guard canReuse(request) else { return try load() }
        if let page = preparedLessons(request) { return page }
        let page = try load()
        current { $0.lessons[request] = page }
        return page
    }

    func readCards(_ request: Request, load: () throws -> BrowseState) rethrows -> BrowseState {
        guard canReuse(request) else { return try load() }
        if let page = preparedCards(request) { return page }
        let page = try load()
        current { pages in
            if pages.cards.count >= 6 { pages.cards.removeAll() }
            pages.cards[request] = page
        }
        return page
    }

    func readStatistics(_ request: Request, load: () throws -> StatisticsState) rethrows -> StatisticsState {
        if let page = preparedStatistics(request) { return page }
        let page = try load()
        current { $0.statistics = (request, page) }
        return page
    }

    /// Saved affects catalogue filters and shortcuts, never the course or statistics.
    func invalidateCards() {
        current {
            $0.cards.removeAll()
            $0.home = nil
        }
    }

    func invalidateAll() {
        snapshots.withLock { $0 = Snapshots() }
    }

    private func canReuse(_ request: Request) -> Bool {
        // Retain only the first dictionary page, never searches or subsequent pages.
        (request["search"]?.text ?? "").isEmpty && request["offset"] == nil
    }
}
