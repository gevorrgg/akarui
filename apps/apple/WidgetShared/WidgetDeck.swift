import Foundation

/// The engine owns both lists. A snapshot holds only changeable memberships;
/// the bundled catalogue supplies fixed lists and one short answer per symbol.
struct WidgetDeckSource: Codable, Equatable, Sendable {
    let id: String
    let name: String
    let symbols: [String]
    /// Complete dictionary headwords, even when spelled like an individual character.
    var words: Bool? = nil
}

struct WidgetDeckSnapshot: Codable, Equatable, Sendable {
    let version: Int
    let sources: [WidgetDeckSource]
    var wordCards: [String: WidgetCatalogue.Answer]? = nil
}

struct WidgetCatalogue: Decodable, Sendable {
    struct Answer: Codable, Equatable, Sendable {
        let reading: String
        let meaning: String
        var on: [String]? = nil
        var kun: [String]? = nil
    }

    let version: Int
    let sources: [WidgetDeckSource]
    let cards: [String: Answer]

    /// The extension bundles just the projection. The host's tests use the
    /// same file from its existing content folder, not another dictionary.
    static let bundled: WidgetCatalogue? = {
        let bundle = Bundle.main
        let url = bundle.url(forResource: "widget-cards", withExtension: "json")
            ?? bundle.url(forResource: "widget-cards", withExtension: "json", subdirectory: "content")
        guard let url,
              let catalogue = try? JSONDecoder().decode(WidgetCatalogue.self, from: Data(contentsOf: url)),
              catalogue.version == 1 else { return nil }
        return catalogue
    }()
}

enum WidgetDeckAction: String, Sendable {
    case read, previous, next, toggle
}

/// A single renderable card. The full source never enters a timeline or an intent.
struct WidgetDeckDisplay: Sendable {
    let name: String
    let symbol: String?
    let reading: String
    let meaning: String
    let index: Int
    let count: Int
    let revealed: Bool
    let nextRefresh: Date?
    let message: String?
    var on: [String] = []
    var kun: [String] = []

    static func unavailable(_ message: String, name: String = "Akarui", retryAt: Date? = nil) -> Self {
        Self(name: name, symbol: nil, reading: "", meaning: "", index: 0, count: 0,
             revealed: false, nextRefresh: retryAt, message: message)
    }
}

/// One bookmark, not a copy of the lesson. Only the extension changes the page
/// or reveals an answer. No learning command, review or counter is involved.
struct WidgetBookmark: Codable, Equatable, Sendable {
    let sourceID: String
    private var symbol: String?
    private var startsRevealed = false
    private var revealed = false
    private var interval: TimeInterval = 0
    private var nextRefresh: Date?

    init(sourceID: String) {
        self.sourceID = sourceID
    }

    /// On deletion follow the old order to the next surviving card, even when
    /// the editor also reordered the lesson or removed several neighbours.
    mutating func reconcile(previous: WidgetDeckSource?, updated: WidgetDeckSource) {
        if let symbol, updated.symbols.contains(symbol) { return }
        var replacement = updated.symbols.first
        if let symbol, let old = previous?.symbols, let position = old.firstIndex(of: symbol) {
            let remaining = Set(updated.symbols)
            for offset in 1..<old.count {
                let candidate = old[(position + offset) % old.count]
                if remaining.contains(candidate) {
                    replacement = candidate
                    break
                }
            }
        }
        symbol = replacement
        revealed = startsRevealed
        nextRefresh = nil
    }

    /// A delayed OS refresh advances once, not by every missed interval. Manual
    /// navigation takes precedence and restarts the optional rotation period.
    mutating func display(source: WidgetDeckSource, catalogue: WidgetCatalogue, startsRevealed: Bool,
                          interval: TimeInterval, now: Date, action: WidgetDeckAction,
                          wordCards: [String: WidgetCatalogue.Answer]? = nil) -> WidgetDeckDisplay {
        let symbols = source.symbols
        guard !symbols.isEmpty else {
            return .unavailable("No cards in this deck yet.", name: source.name)
        }
        if self.startsRevealed != startsRevealed || symbol == nil {
            self.startsRevealed = startsRevealed
            revealed = startsRevealed
        }
        let rotation = symbols.count > 1 ? max(0, interval) : 0
        if rotation != self.interval {
            self.interval = rotation
            nextRefresh = nil
        }

        let current = symbol.flatMap { symbols.firstIndex(of: $0) }
        var index = current ?? 0
        if current == nil {
            nextRefresh = nil
            revealed = startsRevealed
        }
        let due = nextRefresh.map { now >= $0 } ?? false
        switch action {
        case .read where !due:
            break
        case .toggle:
            revealed.toggle()
            nextRefresh = nil
        case .previous, .next, .read:
            if symbols.count > 1 {
                let step = action == .previous ? -1 : 1
                index = (index + step + symbols.count) % symbols.count
                revealed = startsRevealed
                nextRefresh = nil
            }
        }
        if nextRefresh == nil && rotation > 0 { nextRefresh = now.addingTimeInterval(rotation) }

        let selected = symbols[index]
        symbol = selected
        // A missing dictionary answer must never expose a same-spelling character instead.
        let answer = source.words == true ? wordCards?[selected] : catalogue.cards[selected]
        guard let answer else {
            return .unavailable("Open Akarui to refresh this deck.", name: source.name)
        }
        return WidgetDeckDisplay(
            name: source.name, symbol: selected,
            reading: revealed ? answer.reading : "", meaning: revealed ? answer.meaning : "",
            index: index, count: symbols.count, revealed: revealed, nextRefresh: nextRefresh, message: nil,
            on: revealed && source.words != true ? answer.on ?? [] : [],
            kun: revealed && source.words != true ? answer.kun ?? [] : []
        )
    }
}
