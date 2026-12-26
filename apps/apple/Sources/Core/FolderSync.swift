import Foundation

/// Sync without an account, as on every other Akarui: each device keeps one file,
/// <device>.akarui-sync.json, in a folder that iCloud Drive, Syncthing or Nextcloud shares between
/// devices. Akarui reads the others' files, lets the engine merge them, and writes its own file back.
struct FolderSync {
    static let fileSuffix = ".akarui-sync.json"

    /// Makes a bookmark of a folder the learner just picked, to open it again later.
    static func bookmark(for folderUrl: URL) throws -> Data {
        let isAccessible = folderUrl.startAccessingSecurityScopedResource()
        defer { stopAccessing(folderUrl, ifStarted: isAccessible) }

        return try folderUrl.bookmarkData(options: Self.bookmarkCreationOptions, includingResourceValuesForKeys: nil, relativeTo: nil)
    }

    func sync(engine: EngineConnection, bookmark: Data, deviceId: String, onProgressChanged: @Sendable () async throws -> Void) async throws -> SyncResult {
        let folderUrl = try Self.resolve(bookmark)
        let isAccessible = folderUrl.startAccessingSecurityScopedResource()
        defer { Self.stopAccessing(folderUrl, ifStarted: isAccessible) }

        let ownFileName = deviceId + Self.fileSuffix
        let otherDeviceTexts = readOtherDeviceFiles(in: folderUrl, ownFileName: ownFileName)
        let texts = JSONValue(otherDeviceTexts)

        let result = try await engine.send("sync.merge", ["texts": texts], as: SyncResult.self)
        // The merge is already committed locally even if publishing this device's file fails.
        if result.hasChanges {
            try await onProgressChanged()
        }
        try writeOwnFile(in: folderUrl, named: ownFileName, text: result.deviceFileText)

        return result
    }

    private static func resolve(_ bookmark: Data) throws -> URL {
        var isStale = false
        let folderUrl = try URL(resolvingBookmarkData: bookmark, options: bookmarkResolutionOptions, relativeTo: nil, bookmarkDataIsStale: &isStale)

        return folderUrl
    }

    private func readOtherDeviceFiles(in folderUrl: URL, ownFileName: String) -> [String] {
        let fileUrls = (try? FileManager.default.contentsOfDirectory(at: folderUrl, includingPropertiesForKeys: nil)) ?? []
        var texts: [String] = []

        for fileUrl in fileUrls {
            let name = fileUrl.lastPathComponent
            let isDeviceFile = name.hasSuffix(Self.fileSuffix)
            let isOwnFile = name.caseInsensitiveCompare(ownFileName) == .orderedSame

            if !isDeviceFile || isOwnFile {
                continue
            }

            // A file still being copied by the sync service is merged next time.
            if let text = try? String(contentsOf: fileUrl, encoding: .utf8) {
                texts.append(text)
            }
        }

        return texts
    }

    /// Written atomically: a cut-off write never loses the last copy.
    private func writeOwnFile(in folderUrl: URL, named fileName: String, text: String) throws {
        let fileUrl = folderUrl.appendingPathComponent(fileName)
        try Data(text.utf8).write(to: fileUrl, options: .atomic)
    }

    private static func stopAccessing(_ url: URL, ifStarted isAccessible: Bool) {
        if isAccessible {
            url.stopAccessingSecurityScopedResource()
        }
    }

    #if os(macOS)
    private static let bookmarkCreationOptions: URL.BookmarkCreationOptions = [.withSecurityScope]
    private static let bookmarkResolutionOptions: URL.BookmarkResolutionOptions = [.withSecurityScope]
    #else
    private static let bookmarkCreationOptions: URL.BookmarkCreationOptions = []
    private static let bookmarkResolutionOptions: URL.BookmarkResolutionOptions = []
    #endif
}
