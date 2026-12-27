import Foundation
import OSLog

/// A private, disposable projection shared by the app and its extension. The
/// learner database, study settings and reviews never leave the app sandbox.
struct WidgetDeckStore: Sendable {
    static let kind = "AkaruiCardDeck"
    private static let logger = Logger(subsystem: "app.akarui.Akarui", category: "CardDeck")
    private let folder: URL

    init(folder: URL) {
        self.folder = folder
    }

    static var shared: Self? {
        guard let group = Bundle.main.object(forInfoDictionaryKey: "AkaruiWidgetGroup") as? String,
              !group.isEmpty,
              let root = FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: group)
        else { return nil }
        return Self(folder: root.appendingPathComponent("CardDeck", isDirectory: true))
    }

    /// A missing entitlement can never justify reading another app's container.
    /// Static decks can still use the extension's own private bookmarks.
    private static var forExtension: Self? {
        if let shared { return shared }
        guard let root = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
        else { return nil }
        return Self(folder: root.appendingPathComponent("CardDeck", isDirectory: true))
    }

    static var example: WidgetDeckDisplay {
        guard let catalogue = WidgetCatalogue.bundled, let source = catalogue.sources.first
        else { return .unavailable("Choose a deck.") }
        var bookmark = WidgetBookmark(sourceID: source.id)
        return bookmark.display(source: source, catalogue: catalogue, startsRevealed: false,
                                interval: 0, now: Date(), action: .read)
    }

    static func sources() -> [WidgetDeckSource] {
        let dynamic = (try? forExtension?.readArchive().snapshot?.sources) ?? []
        return dynamic + (WidgetCatalogue.bundled?.sources ?? [])
    }

    static func card(instanceID: String, sourceID: String, startsRevealed: Bool,
                     interval: TimeInterval, now: Date, action: WidgetDeckAction) -> WidgetDeckDisplay {
        guard let store = forExtension, let catalogue = WidgetCatalogue.bundled else {
            return .unavailable("Open Akarui to set up the widget.")
        }
        do {
            return try store.display(instanceID: instanceID, sourceID: sourceID, catalogue: catalogue,
                                     startsRevealed: startsRevealed, interval: interval, now: now, action: action)
        } catch {
            logger.error("Widget storage unavailable: \(error.localizedDescription, privacy: .private)")
            // The OS may have requested even a manual timeline before first unlock.
            // Without a retry the empty view would have no buttons to recover with.
            return .unavailable("Unlock your device or open Akarui to refresh.",
                                retryAt: now.addingTimeInterval(15 * 60))
        }
    }

    /// Replace only the memberships, preserving each installation's selection.
    /// A deleted lesson stays unavailable rather than falling back to a different deck.
    func publish(_ snapshot: WidgetDeckSnapshot) throws -> Bool {
        guard snapshot.version == 1 else { throw CocoaError(.fileReadCorruptFile) }
        return try transaction(replacingSnapshot: true) { archive in
            guard archive.snapshot != snapshot else { return false }
            let previous = archive.snapshot?.sources ?? []
            for (key, var bookmark) in archive.bookmarks {
                guard let old = previous.first(where: { $0.id == bookmark.sourceID }) else { continue }
                guard let source = snapshot.sources.first(where: { $0.id == bookmark.sourceID }) else {
                    archive.bookmarks.removeValue(forKey: key)
                    continue
                }
                if old.symbols != source.symbols {
                    bookmark.reconcile(previous: old, updated: source)
                    archive.bookmarks[key] = bookmark
                }
            }
            archive.snapshot = snapshot
            return true
        }
    }

    func display(instanceID: String, sourceID: String, catalogue: WidgetCatalogue, startsRevealed: Bool,
                 interval: TimeInterval, now: Date, action: WidgetDeckAction) throws -> WidgetDeckDisplay {
        try transaction { archive in
            guard let source = archive.snapshot?.sources.first(where: { $0.id == sourceID })
                ?? catalogue.sources.first(where: { $0.id == sourceID }) else {
                return .unavailable(archive.snapshot == nil
                    ? "Open Akarui to load your lessons."
                    : "This lesson was deleted. Edit the widget to choose another deck.")
            }
            var bookmark = archive.bookmarks[instanceID] ?? WidgetBookmark(sourceID: sourceID)
            if bookmark.sourceID != sourceID { bookmark = WidgetBookmark(sourceID: sourceID) }
            let card = bookmark.display(source: source, catalogue: catalogue, startsRevealed: startsRevealed,
                                        interval: interval, now: now, action: action,
                                        wordCards: archive.snapshot?.wordCards)
            archive.bookmarks[instanceID] = bookmark
            return card
        }
    }

    private struct Archive: Codable, Equatable {
        var snapshot: WidgetDeckSnapshot?
        var bookmarks: [String: WidgetBookmark] = [:]
    }

    private var file: URL { folder.appendingPathComponent("decks-v1.json") }

    /// Atomic replacement lets the configuration picker read without a lock.
    private func readArchive() throws -> Archive {
        do {
            return try JSONDecoder().decode(Archive.self, from: Data(contentsOf: file))
        } catch CocoaError.fileReadNoSuchFile {
            return Archive()
        }
    }

    /// Lock a *separate* inode: atomic writes replace the JSON file itself.
    /// Concurrent intents and app refreshes must never lose each other's edits.
    private func transaction<Result>(replacingSnapshot: Bool = false,
                                     _ modify: (inout Archive) -> Result) throws -> Result {
        var directory = folder
        if !FileManager.default.fileExists(atPath: directory.path) {
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
            var attributes = URLResourceValues()
            attributes.isExcludedFromBackup = true
            try directory.setResourceValues(attributes)
        }
        let lock = open(directory.appendingPathComponent("update.lock").path, O_CREAT | O_RDWR | O_EXLOCK | O_CLOEXEC, 0o600)
        guard lock >= 0 else { throw POSIXError(POSIXErrorCode(rawValue: errno) ?? .EIO) }
        defer { close(lock) }

        let original: Archive
        do {
            original = try readArchive()
        } catch is DecodingError where replacingSnapshot {
            // Only the host has a complete replacement. Never mistake a protected
            // file, a temporary I/O error or a widget tap for a reason to reset it.
            original = Archive()
        }
        var archive = original
        let result = modify(&archive)
        if archive != original {
            let bytes = try JSONEncoder().encode(archive)
            #if os(iOS)
            try bytes.write(to: file, options: [.atomic, .completeFileProtectionUntilFirstUserAuthentication])
            #else
            try bytes.write(to: file, options: .atomic)
            #endif
        }
        return result
    }
}
