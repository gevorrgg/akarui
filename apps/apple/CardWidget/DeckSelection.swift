import AppIntents
import Foundation

/// WidgetKit passes the saved configuration, not an installation identifier.
/// Give each pick its own bookmark, even when two widgets choose the same lesson.
/// Resolving that pick later must preserve the original token, not generate a new one.
struct DeckBookmark: Sendable {
    let instanceID: String
    let sourceID: String

    var id: String { "\(instanceID)|\(sourceID)" }

    init(sourceID: String) {
        self.instanceID = UUID().uuidString
        self.sourceID = sourceID
    }

    init?(id: String) {
        guard let separator = id.firstIndex(of: "|") else { return nil }
        let token = String(id[..<separator])
        let sourceID = String(id[id.index(after: separator)...])
        guard UUID(uuidString: token) != nil, !sourceID.isEmpty else { return nil }
        self.instanceID = token
        self.sourceID = sourceID
    }
}

/// Store only a reference in the configuration. Names and membership can change
/// between two requests, without the learner having to edit the widget.
struct DeckChoice: AppEntity {
    static let typeDisplayRepresentation: TypeDisplayRepresentation = "Deck"
    static let defaultQuery = DeckChoiceQuery()

    let id: String
    let name: String

    var displayRepresentation: DisplayRepresentation {
        DisplayRepresentation(title: "\(name)")
    }
}

/// The engine supplies all available collections, including empty personal lists.
/// Keep a deleted lesson selectable for resolution, but not in the list of new picks.
struct DeckChoiceQuery: EntityStringQuery {
    func entities(for identifiers: [String]) async throws -> [DeckChoice] {
        let sources = WidgetDeckStore.sources()
        return identifiers.compactMap { identifier in
            guard let bookmark = DeckBookmark(id: identifier) else { return nil }
            let source = sources.first { $0.id == bookmark.sourceID }
            return DeckChoice(id: identifier, name: source?.name ?? "Unavailable deck")
        }
    }

    func suggestedEntities() async throws -> [DeckChoice] {
        try await entities(matching: "")
    }

    func entities(matching string: String) async throws -> [DeckChoice] {
        let search = string.trimmingCharacters(in: .whitespacesAndNewlines)
        return WidgetDeckStore.sources()
            .filter { search.isEmpty || $0.name.localizedStandardContains(search) }
            .map { DeckChoice(id: DeckBookmark(sourceID: $0.id).id, name: $0.name) }
    }
}

/// The shortest automatic interval requests at most 48 regular updates per day.
/// WidgetKit decides when those requests can be fulfilled.
enum DeckFrequency: String, AppEnum {
    case manual, halfHour, hourly, fourHours

    static let typeDisplayRepresentation: TypeDisplayRepresentation = "Auto-advance"
    static let caseDisplayRepresentations: [DeckFrequency: DisplayRepresentation] = [
        .manual: "Manual",
        .halfHour: "Every 30 minutes",
        .hourly: "Every hour",
        .fourHours: "Every 4 hours",
    ]

    var interval: TimeInterval {
        switch self {
        case .manual: 0
        case .halfHour: 30 * 60
        case .hourly: 60 * 60
        case .fourHours: 4 * 60 * 60
        }
    }
}

/// The source starts unset so adding a widget never silently subscribes it
/// to a different learner's list or joins an existing widget's position.
struct CardDeckConfiguration: WidgetConfigurationIntent {
    static let title: LocalizedStringResource = "Card Deck"
    static let description = IntentDescription(
        "Choose a lesson or a collection. Automatic changes may be delayed by the system."
    )

    @Parameter(title: "Deck") var deck: DeckChoice?
    @Parameter(title: "Show answer immediately", default: false) var startsRevealed: Bool
    @Parameter(title: "Auto-advance", default: .manual) var frequency: DeckFrequency

    static var parameterSummary: some ParameterSummary {
        Summary {
            \.$deck
            \.$startsRevealed
            \.$frequency
        }
    }
}
