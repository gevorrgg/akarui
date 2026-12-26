import Foundation
import SQLite3

struct ReviewRow: Sendable {
    let symbol: String
    let skill: String
    let exerciseId: String
    let score: Double
    let reviewedAt: Double
}

struct DatabaseError: LocalizedError {
    let message: String
    var errorDescription: String? { message }
}

/// The learner's progress, in the same four tables as every other Akarui: one row per character, one
/// per word, one row of general progress, and every review ever made. Content never lives here.
final class ProgressDatabase: @unchecked Sendable {
    private static let schemaVersion: Int32 = 2
    private let lock = NSLock()
    private var connection: OpaquePointer?

    private init(connection: OpaquePointer?) {
        self.connection = connection
    }

    deinit {
        sqlite3_close(connection)
    }

    static func open(at fileUrl: URL) throws -> ProgressDatabase {
        try FileManager.default.createDirectory(at: fileUrl.deletingLastPathComponent(), withIntermediateDirectories: true)

        var connection: OpaquePointer?
        let flags = SQLITE_OPEN_CREATE | SQLITE_OPEN_READWRITE | SQLITE_OPEN_FULLMUTEX
        let openResult = sqlite3_open_v2(fileUrl.path, &connection, flags, nil)

        guard openResult == SQLITE_OK else {
            throw DatabaseError(message: "The progress file cannot be opened.")
        }

        let database = ProgressDatabase(connection: connection)
        try database.execute("PRAGMA journal_mode = WAL")
        try database.migrate()

        return database
    }

    /// The default place: Application Support/Akarui/progress.sqlite.
    static func openDefault() throws -> ProgressDatabase {
        #if DEBUG
        // UI tests start every run from nothing, without touching the progress of the simulator.
        // `-AkaruiTestProgress <name>` instead keeps one scratch database by that name, so that a test
        // can relaunch the app and find what it saved.
        let arguments = ProcessInfo.processInfo.arguments
        let namedIndex = arguments.firstIndex(of: "-AkaruiTestProgress")
        let scratchName = namedIndex.flatMap { index in arguments.indices.contains(index + 1) ? arguments[index + 1] : nil }

        if arguments.contains("-AkaruiFreshProgress") || scratchName != nil {
            let scratchUrl = FileManager.default.temporaryDirectory.appendingPathComponent("AkaruiUITests-\(scratchName ?? UUID().uuidString)")
            return try open(at: scratchUrl.appendingPathComponent("progress.sqlite"))
        }
        #endif

        let supportFolder = try FileManager.default.url(for: .applicationSupportDirectory, in: .userDomainMask, appropriateFor: nil, create: true)
        let fileUrl = supportFolder.appendingPathComponent("Akarui").appendingPathComponent("progress.sqlite")

        return try open(at: fileUrl)
    }

    // Migrations, one step per schema version.

    private func migrate() throws {
        let savedVersion = try readSchemaVersion()

        if savedVersion < 1 {
            try execute("""
                CREATE TABLE IF NOT EXISTS characters (symbol TEXT PRIMARY KEY, progress TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS general (id INTEGER PRIMARY KEY CHECK (id = 1), data TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS reviews (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    symbol TEXT NOT NULL,
                    skill TEXT NOT NULL,
                    exercise_id TEXT NOT NULL,
                    score REAL NOT NULL,
                    reviewed_at INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS reviews_by_time ON reviews (reviewed_at);
                """)
        }

        // The learning plan also remembers words. Progress from before it opens with none.
        if savedVersion < 2 {
            try execute("CREATE TABLE IF NOT EXISTS words (text TEXT PRIMARY KEY, progress TEXT NOT NULL)")
        }

        try execute("PRAGMA user_version = \(Self.schemaVersion)")
    }

    private func readSchemaVersion() throws -> Int32 {
        var version: Int32 = 0

        try query("PRAGMA user_version") { statement in
            version = sqlite3_column_int(statement, 0)
        }

        return version
    }

    // Reading

    func allCharacterTexts() throws -> [String] {
        try progressTexts("SELECT progress FROM characters")
    }

    func allWordTexts() throws -> [String] {
        try progressTexts("SELECT progress FROM words")
    }

    private func progressTexts(_ sql: String) throws -> [String] {
        var texts: [String] = []

        try query(sql) { statement in
            texts.append(Self.readText(statement, column: 0))
        }

        return texts
    }

    func generalText() throws -> String? {
        var text: String?

        try query("SELECT data FROM general WHERE id = 1") { statement in
            text = Self.readText(statement, column: 0)
        }

        return text
    }

    func allReviews() throws -> [ReviewRow] {
        var reviews: [ReviewRow] = []
        let sql = "SELECT symbol, skill, exercise_id, score, reviewed_at FROM reviews ORDER BY reviewed_at, id"

        try query(sql) { statement in
            let review = ReviewRow(
                symbol: Self.readText(statement, column: 0),
                skill: Self.readText(statement, column: 1),
                exerciseId: Self.readText(statement, column: 2),
                score: sqlite3_column_double(statement, 3),
                reviewedAt: Double(sqlite3_column_int64(statement, 4))
            )
            reviews.append(review)
        }

        return reviews
    }

    // Writing, always as one transaction per engine response.

    func applyTogether(_ changes: [ProgressChange]) throws {
        lock.lock()
        defer { lock.unlock() }

        try execute("BEGIN IMMEDIATE")

        do {
            for change in changes {
                try change.apply(to: self)
            }

            try execute("COMMIT")
        } catch {
            try? execute("ROLLBACK")
            throw error
        }
    }

    func saveCharacter(symbol: String, progressText: String) throws {
        try run("INSERT OR REPLACE INTO characters (symbol, progress) VALUES (?, ?)", [.text(symbol), .text(progressText)])
    }

    func deleteCharacter(symbol: String) throws {
        try run("DELETE FROM characters WHERE symbol = ?", [.text(symbol)])
    }

    func saveWord(_ word: String, progressText: String) throws {
        try run("INSERT OR REPLACE INTO words (text, progress) VALUES (?, ?)", [.text(word), .text(progressText)])
    }

    func deleteWord(_ word: String) throws {
        try run("DELETE FROM words WHERE text = ?", [.text(word)])
    }

    func saveGeneral(_ text: String) throws {
        try run("INSERT OR REPLACE INTO general (id, data) VALUES (1, ?)", [.text(text)])
    }

    func addReviews(_ reviews: [ReviewRow]) throws {
        let sql = "INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at) VALUES (?, ?, ?, ?, ?)"

        for review in reviews {
            let values: [SqlValue] = [.text(review.symbol), .text(review.skill), .text(review.exerciseId), .real(review.score), .integer(Int64(review.reviewedAt))]
            try run(sql, values)
        }
    }

    func deleteEverything() throws {
        try execute("DELETE FROM characters; DELETE FROM words; DELETE FROM general; DELETE FROM reviews;")
    }

    // SQLite plumbing

    enum SqlValue {
        case text(String)
        case real(Double)
        case integer(Int64)
    }

    private static let transient = unsafeBitCast(-1, to: sqlite3_destructor_type.self)

    private func execute(_ sql: String) throws {
        let result = sqlite3_exec(connection, sql, nil, nil, nil)
        try check(result)
    }

    private func run(_ sql: String, _ values: [SqlValue]) throws {
        let statement = try prepare(sql)
        defer { sqlite3_finalize(statement) }

        for (index, value) in values.enumerated() {
            let position = Int32(index + 1)

            switch value {
            case .text(let text): sqlite3_bind_text(statement, position, text, -1, Self.transient)
            case .real(let number): sqlite3_bind_double(statement, position, number)
            case .integer(let number): sqlite3_bind_int64(statement, position, number)
            }
        }

        let result = sqlite3_step(statement)

        guard result == SQLITE_DONE else {
            throw currentError()
        }
    }

    private func query(_ sql: String, readRow: (OpaquePointer) -> Void) throws {
        let statement = try prepare(sql)
        defer { sqlite3_finalize(statement) }

        // A read can fail after returning some rows. Only DONE means the snapshot is complete.
        while true {
            switch sqlite3_step(statement) {
            case SQLITE_ROW: readRow(statement)
            case SQLITE_DONE: return
            default: throw currentError()
            }
        }
    }

    private func prepare(_ sql: String) throws -> OpaquePointer {
        var statement: OpaquePointer?
        let result = sqlite3_prepare_v2(connection, sql, -1, &statement, nil)

        guard result == SQLITE_OK, let statement else {
            throw currentError()
        }

        return statement
    }

    private func check(_ result: Int32) throws {
        guard result == SQLITE_OK else {
            throw currentError()
        }
    }

    private func currentError() -> DatabaseError {
        let message = String(cString: sqlite3_errmsg(connection))
        return DatabaseError(message: message)
    }

    private static func readText(_ statement: OpaquePointer, column: Int32) -> String {
        guard let characters = sqlite3_column_text(statement, column) else {
            return ""
        }

        return String(cString: characters)
    }
}
