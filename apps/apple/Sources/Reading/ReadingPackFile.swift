import Foundation
import SQLite3

/// A reading pack opened read-only: plain SQLite statements and the two encodings the pack uses,
/// raw DEFLATE and unsigned LEB128 numbers (see tools/reading/pipeline/pack.ts). Used from one
/// actor only, so it needs no locking of its own.
final class ReadingPackFile {
    private var connection: OpaquePointer?

    init(url: URL) throws {
        let flags = SQLITE_OPEN_READONLY | SQLITE_OPEN_NOMUTEX
        // immutable=1: the bundled pack never changes, so SQLite skips locking and change checks.
        var components = URLComponents(url: url, resolvingAgainstBaseURL: false)
        components?.queryItems = [URLQueryItem(name: "immutable", value: "1")]
        let uri = components?.url?.absoluteString ?? url.absoluteString

        guard sqlite3_open_v2(uri, &connection, flags | SQLITE_OPEN_URI, nil) == SQLITE_OK else {
            sqlite3_close(connection)
            throw DatabaseError(message: "The reading library cannot be opened.")
        }
    }

    deinit {
        sqlite3_close(connection)
    }

    enum Value {
        case text(String)
        case integer(Int64)
        case real(Double)
    }

    /// Runs a query and reads each row; values bind to ? in order.
    func query(_ sql: String, _ values: [Value] = [], row readRow: (Row) throws -> Void) throws {
        var statement: OpaquePointer?

        guard sqlite3_prepare_v2(connection, sql, -1, &statement, nil) == SQLITE_OK, let statement else {
            throw DatabaseError(message: String(cString: sqlite3_errmsg(connection)))
        }

        defer { sqlite3_finalize(statement) }

        for (index, value) in values.enumerated() {
            let position = Int32(index + 1)

            switch value {
            case .text(let text): sqlite3_bind_text(statement, position, text, -1, Self.transient)
            case .integer(let number): sqlite3_bind_int64(statement, position, number)
            case .real(let number): sqlite3_bind_double(statement, position, number)
            }
        }

        while true {
            let result = sqlite3_step(statement)

            if result == SQLITE_DONE {
                return
            }

            guard result == SQLITE_ROW else {
                throw DatabaseError(message: String(cString: sqlite3_errmsg(connection)))
            }

            try readRow(Row(statement: statement))
        }
    }

    private static let transient = unsafeBitCast(-1, to: sqlite3_destructor_type.self)

    struct Row {
        let statement: OpaquePointer

        func text(_ column: Int32) -> String {
            sqlite3_column_text(statement, column).map { String(cString: $0) } ?? ""
        }

        func optionalText(_ column: Int32) -> String? {
            // Older offline packs lack the appended contextual and passage columns.
            guard column < sqlite3_column_count(statement), sqlite3_column_type(statement, column) != SQLITE_NULL else {
                return nil
            }
            return text(column)
        }

        func int(_ column: Int32) -> Int {
            Int(sqlite3_column_int64(statement, column))
        }

        func optionalInt(_ column: Int32) -> Int? {
            sqlite3_column_type(statement, column) == SQLITE_NULL ? nil : int(column)
        }

        func double(_ column: Int32) -> Double {
            sqlite3_column_double(statement, column)
        }

        func data(_ column: Int32) -> Data {
            guard let bytes = sqlite3_column_blob(statement, column) else {
                return Data()
            }

            return Data(bytes: bytes, count: Int(sqlite3_column_bytes(statement, column)))
        }
    }
}

enum PackDecoding {
    /// Raw DEFLATE, which is what Apple calls zlib.
    static func inflate(_ data: Data) throws -> Data {
        if data.isEmpty {
            return data
        }

        return try (data as NSData).decompressed(using: .zlib) as Data
    }

    /// N, then N × (id gap, count): the profiles and postings of the pack.
    static func counts(_ compressed: Data) throws -> [(id: Int, count: Int)] {
        var reader = VarintReader(try inflate(compressed))
        let total = reader.next()
        var pairs: [(id: Int, count: Int)] = []
        pairs.reserveCapacity(total)
        var id = 0

        for _ in 0..<total {
            id += reader.next()
            pairs.append((id, reader.next()))
        }

        return pairs
    }
}

/// Unsigned LEB128, seven bits at a time, lowest first.
struct VarintReader {
    private let bytes: [UInt8]
    private var position = 0

    init(_ data: Data) {
        bytes = [UInt8](data)
    }

    var isAtEnd: Bool { position >= bytes.count }

    mutating func next() -> Int {
        var value = 0
        var shift = 0

        while position < bytes.count {
            let byte = bytes[position]
            position += 1
            value |= Int(byte & 0x7f) << shift

            if byte & 0x80 == 0 {
                break
            }

            shift += 7
        }

        return value
    }
}
