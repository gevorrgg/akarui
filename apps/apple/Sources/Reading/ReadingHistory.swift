import Foundation
import SQLite3

/// What the learner has read: when each text was opened, how far they got, and whether they finished
/// it. Kept beside the progress (Application Support/Akarui/reading-history.sqlite) but in a file of
/// its own, so that the progress tables every platform shares stay as they are. Texts are named by
/// their uid, which stays the same when the library is rebuilt.
actor ReadingHistory {
    struct Entry: Sendable, Hashable {
        let uid: String
        let title: String
        let firstOpenedAt: Date
        let lastOpenedAt: Date
        let openCount: Int
        /// The paragraph the learner last had in view.
        let paragraph: Int
        let finishedAt: Date?
        var hiraganaOnly = false
    }

    /// Continue Reading uses the newest entries; badges and recommendations need every text.
    struct Snapshot: Sendable {
        let newestFirst: [Entry]
        let byUid: [String: Entry]

        init(_ entries: [Entry] = []) {
            newestFirst = entries
            byUid = Dictionary(uniqueKeysWithValues: entries.map { ($0.uid, $0) })
        }
    }

    // Only the actor and its deinit, after the last use, touch the connection.
    nonisolated(unsafe) private var connection: OpaquePointer?

    init(url: URL) throws {
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)

        guard sqlite3_open_v2(url.path, &connection, SQLITE_OPEN_CREATE | SQLITE_OPEN_READWRITE | SQLITE_OPEN_NOMUTEX, nil) == SQLITE_OK else {
            throw DatabaseError(message: "The reading history cannot be opened.")
        }

        sqlite3_exec(connection, """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS history (
                uid TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                first_opened_at REAL NOT NULL,
                last_opened_at REAL NOT NULL,
                open_count INTEGER NOT NULL,
                paragraph INTEGER NOT NULL DEFAULT 0,
                finished_at REAL,
                hiragana_only INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS history_by_time ON history (last_opened_at);
            """, nil, nil, nil)
        // An older history keeps its UID, paragraph, read dates and counts. Only
        // remember which edition to resume; this is not a second progress record.
        if sqlite3_table_column_metadata(connection, nil, "history", "hiragana_only", nil, nil, nil, nil, nil) != SQLITE_OK {
            guard sqlite3_exec(connection, "ALTER TABLE history ADD COLUMN hiragana_only INTEGER NOT NULL DEFAULT 0",
                               nil, nil, nil) == SQLITE_OK else {
                throw DatabaseError(message: "The reading history could not be updated.")
            }
        }
    }

    deinit {
        sqlite3_close(connection)
    }

    static func openDefault() throws -> ReadingHistory {
        let support = try FileManager.default.url(for: .applicationSupportDirectory, in: .userDomainMask, appropriateFor: nil, create: true)
        #if DEBUG
        let arguments = ProcessInfo.processInfo.arguments
        if let index = arguments.firstIndex(of: "-AkaruiTestProgress"), arguments.indices.contains(index + 1) {
            let folder = FileManager.default.temporaryDirectory.appendingPathComponent("AkaruiUITests-\(arguments[index + 1])")
            return try ReadingHistory(url: folder.appendingPathComponent("reading-history.sqlite"))
        }
        if arguments.contains("-AkaruiFreshProgress") {
            return try ReadingHistory(url: FileManager.default.temporaryDirectory.appendingPathComponent("AkaruiUITests-\(UUID().uuidString)/reading-history.sqlite"))
        }
        #endif
        return try ReadingHistory(url: support.appendingPathComponent("Akarui").appendingPathComponent("reading-history.sqlite"))
    }

    func recordOpening(uid: String, title: String, hiraganaOnly: Bool = false, at date: Date = Date()) {
        run("""
            INSERT INTO history (uid, title, first_opened_at, last_opened_at, open_count, hiragana_only) VALUES (?1, ?2, ?3, ?3, 1, ?4)
            ON CONFLICT (uid) DO UPDATE SET last_opened_at = ?3, open_count = open_count + 1, title = ?2, hiragana_only = ?4
            """, [.text(uid), .text(title), .real(date.timeIntervalSince1970), .integer(hiraganaOnly ? 1 : 0)])
    }

    func recordPosition(uid: String, paragraph: Int) {
        run("UPDATE history SET paragraph = ? WHERE uid = ?", [.integer(Int64(paragraph)), .text(uid)])
    }

    func setFinished(uid: String, _ isFinished: Bool, at date: Date = Date()) {
        if isFinished {
            run("UPDATE history SET finished_at = ? WHERE uid = ?", [.real(date.timeIntervalSince1970), .text(uid)])
        } else {
            run("UPDATE history SET finished_at = NULL WHERE uid = ?", [.text(uid)])
        }
    }

    func snapshot() -> Snapshot {
        Snapshot(entries())
    }

    private enum Value {
        case text(String)
        case integer(Int64)
        case real(Double)
    }

    private static let transient = unsafeBitCast(-1, to: sqlite3_destructor_type.self)

    private func prepare(_ sql: String, _ values: [Value]) -> OpaquePointer? {
        var statement: OpaquePointer?

        guard sqlite3_prepare_v2(connection, sql, -1, &statement, nil) == SQLITE_OK else {
            return nil
        }

        for (index, value) in values.enumerated() {
            let position = Int32(index + 1)

            switch value {
            case .text(let text): sqlite3_bind_text(statement, position, text, -1, Self.transient)
            case .integer(let number): sqlite3_bind_int64(statement, position, number)
            case .real(let number): sqlite3_bind_double(statement, position, number)
            }
        }

        return statement
    }

    private func run(_ sql: String, _ values: [Value]) {
        let statement = prepare(sql, values)
        defer { sqlite3_finalize(statement) }
        sqlite3_step(statement)
    }

    private func entries() -> [Entry] {
        let sql = """
            SELECT uid, title, first_opened_at, last_opened_at, open_count, paragraph, finished_at, hiragana_only
            FROM history ORDER BY last_opened_at DESC, uid
            """
        guard let statement = prepare(sql, []) else { return [] }
        defer { sqlite3_finalize(statement) }
        var found: [Entry] = []

        while sqlite3_step(statement) == SQLITE_ROW {
            let finished = sqlite3_column_type(statement, 6) == SQLITE_NULL ? nil : Date(timeIntervalSince1970: sqlite3_column_double(statement, 6))
            found.append(Entry(
                uid: String(cString: sqlite3_column_text(statement, 0)),
                title: String(cString: sqlite3_column_text(statement, 1)),
                firstOpenedAt: Date(timeIntervalSince1970: sqlite3_column_double(statement, 2)),
                lastOpenedAt: Date(timeIntervalSince1970: sqlite3_column_double(statement, 3)),
                openCount: Int(sqlite3_column_int64(statement, 4)),
                paragraph: Int(sqlite3_column_int64(statement, 5)),
                finishedAt: finished,
                hiraganaOnly: sqlite3_column_int(statement, 7) != 0
            ))
        }

        return found
    }
}
