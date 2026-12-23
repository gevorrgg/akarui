import Foundation

/// What belongs to this device rather than to the learner's progress: its name in the sync folder,
/// the sync folder itself and when it last synced. Progress and settings live in the database.
final class DevicePreferences: @unchecked Sendable {
    private let defaults: UserDefaults

    private enum Key {
        static let deviceId = "deviceId"
        static let syncFolderBookmark = "syncFolderBookmark"
        static let lastSyncedAt = "lastSyncedAt"
    }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
    }

    var deviceId: String {
        if let savedId = defaults.string(forKey: Key.deviceId) {
            return savedId
        }

        let shortId = UUID().uuidString.prefix(8).lowercased()
        let newId = "\(Self.platformName)-\(shortId)"
        defaults.set(newId, forKey: Key.deviceId)

        return newId
    }

    /// The chosen folder, kept as a security-scoped bookmark so the sandbox lets the app back in.
    var syncFolderBookmark: Data? {
        get { defaults.data(forKey: Key.syncFolderBookmark) }
        set { defaults.set(newValue, forKey: Key.syncFolderBookmark) }
    }

    var lastSyncedAt: Date? {
        get { defaults.object(forKey: Key.lastSyncedAt) as? Date }
        set { defaults.set(newValue, forKey: Key.lastSyncedAt) }
    }

    var hasSyncFolder: Bool { syncFolderBookmark != nil }

    private static var platformName: String {
        #if os(macOS)
        return "mac"
        #else
        return "ios"
        #endif
    }
}
