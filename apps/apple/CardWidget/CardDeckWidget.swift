import AppIntents
import SwiftUI
import WidgetKit

/// This target contains only the widget and its background intents. The app
/// does not need to start a study session (or even launch) for a card turn.
@main
struct CardDeckWidget: Widget {
    var body: some WidgetConfiguration {
        AppIntentConfiguration(kind: WidgetDeckStore.kind, intent: CardDeckConfiguration.self,
                               provider: CardDeckProvider()) { entry in
            CardDeckView(entry: entry)
                .containerBackground(.background, for: .widget)
        }
        .configurationDisplayName("Card Deck")
        .description("Choose a lesson or Difficult Cards. Tap the character to reveal its answer.")
        .supportedFamilies([.systemSmall, .systemMedium])
        .contentMarginsDisabled()
    }
}

/// Only these values travel with a button. The store looks up the *current*
/// deck and position when the intent runs, even for a burst of quick taps.
struct DeckControls: Sendable {
    let bookmark: DeckBookmark
    let startsRevealed: Bool
    let frequency: DeckFrequency

    func card(at date: Date, action: WidgetDeckAction) -> WidgetDeckDisplay {
        WidgetDeckStore.card(
            instanceID: bookmark.instanceID, sourceID: bookmark.sourceID,
            startsRevealed: startsRevealed, interval: frequency.interval,
            now: date, action: action
        )
    }
}

/// A snapshot contains exactly one card. Nil represents the initial setup,
/// not an empty or removed deck (those have their own message).
struct CardDeckEntry: TimelineEntry {
    let date: Date
    let card: WidgetDeckDisplay?
    let controls: DeckControls?
}

struct CardDeckProvider: AppIntentTimelineProvider {
    func placeholder(in context: Context) -> CardDeckEntry {
        CardDeckEntry(date: .now, card: WidgetDeckStore.example, controls: nil)
    }

    func snapshot(for configuration: CardDeckConfiguration, in context: Context) async -> CardDeckEntry {
        if context.isPreview && configuration.deck == nil { return placeholder(in: context) }
        return currentEntry(for: configuration)
    }

    func timeline(for configuration: CardDeckConfiguration, in context: Context) async -> Timeline<CardDeckEntry> {
        let entry = currentEntry(for: configuration)
        // Don't predict future cards here: the next tap, lesson edit or sync
        // could change their order. Manual decks have no scheduled wakeups.
        let policy: TimelineReloadPolicy = entry.card?.nextRefresh.map { .after($0) } ?? .never
        return Timeline(entries: [entry], policy: policy)
    }

    private func currentEntry(for configuration: CardDeckConfiguration) -> CardDeckEntry {
        let date = Date.now
        guard let deck = configuration.deck, let bookmark = DeckBookmark(id: deck.id) else {
            return CardDeckEntry(date: date, card: nil, controls: nil)
        }
        let controls = DeckControls(
            bookmark: bookmark, startsRevealed: configuration.startsRevealed, frequency: configuration.frequency
        )
        return CardDeckEntry(date: date, card: controls.card(at: date, action: .read), controls: controls)
    }
}

/// A plain AppIntent runs inside the widget extension. WidgetKit reloads the
/// tapped widget on completion, so commit the operation before returning.
struct TurnCardIntent: AppIntent {
    static let title: LocalizedStringResource = "Turn a card"
    static let isDiscoverable = false

    @Parameter(title: "Bookmark") var bookmarkID: String
    @Parameter(title: "Action") var operation: String
    @Parameter(title: "Show answer immediately") var startsRevealed: Bool
    @Parameter(title: "Auto-advance") var frequency: DeckFrequency

    init() {}

    init(controls: DeckControls, action: WidgetDeckAction) {
        bookmarkID = controls.bookmark.id
        operation = action.rawValue
        startsRevealed = controls.startsRevealed
        frequency = controls.frequency
    }

    func perform() async throws -> some IntentResult {
        if let bookmark = DeckBookmark(id: bookmarkID),
           let action = WidgetDeckAction(rawValue: operation), action != .read {
            let controls = DeckControls(bookmark: bookmark, startsRevealed: startsRevealed, frequency: frequency)
            _ = controls.card(at: .now, action: action)
        }
        return .result()
    }
}
