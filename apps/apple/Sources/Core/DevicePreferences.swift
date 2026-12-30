import Foundation

/// What belongs to this device rather than to the learner's progress: its name in the sync folder,
/// the sync folder itself and when it last synced. Progress and settings live in the database.
final class DevicePreferences: @unchecked Sendable {
    private let defaults: UserDefaults

    private let prefix: String

    /// A scratch database must never restore or publish to the learner's actual sync folder.
    /// Give named UI test profiles their own bookmark so relaunch tests can still exercise sync.
    init(defaults: UserDefaults = .standard, arguments: [String] = ProcessInfo.processInfo.arguments) {
        self.defaults = defaults
        #if DEBUG
        if let index = arguments.firstIndex(of: "-AkaruiTestProgress"), arguments.indices.contains(index + 1) {
            prefix = "test.\(arguments[index + 1])."
            return
        }
        if arguments.contains("-AkaruiFreshProgress") {
            prefix = "test.\(UUID().uuidString)."
            return
        }
        #endif
        prefix = ""
    }

    #if os(iOS)
    /// Just the last display choice for the frames before the engine opens, never a resolved system colour.
    var launchColorMode: String? {
        get { defaults.string(forKey: prefix + "launchColorMode") }
        set { defaults.set(newValue, forKey: prefix + "launchColorMode") }
    }
    #endif

    var deviceId: String {
        if let savedId = defaults.string(forKey: prefix + "deviceId") {
            return savedId
        }

        let shortId = UUID().uuidString.prefix(8).lowercased()
        let newId = "\(Self.platformName)-\(shortId)"
        defaults.set(newId, forKey: prefix + "deviceId")

        return newId
    }

    /// The chosen folder, kept as a security-scoped bookmark so the sandbox lets the app back in.
    var syncFolderBookmark: Data? {
        get { defaults.data(forKey: prefix + "syncFolderBookmark") }
        set { defaults.set(newValue, forKey: prefix + "syncFolderBookmark") }
    }

    var lastSyncedAt: Date? {
        get { defaults.object(forKey: prefix + "lastSyncedAt") as? Date }
        set { defaults.set(newValue, forKey: prefix + "lastSyncedAt") }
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
