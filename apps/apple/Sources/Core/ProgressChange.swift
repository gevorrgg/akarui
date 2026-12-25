import Foundation

/// One change to the saved progress, as the engine reports it with every response. The host saves
/// them before handing the result to the interface, so nothing shown is ever unsaved.
enum ProgressChange {
    case saveCharacter(JSONValue)
    case deleteCharacter(String)
    case saveWord(JSONValue)
    case deleteWord(String)
    case saveGeneral(JSONValue)
    case addReviews([JSONValue])
    /// An import or an erase: everything is replaced by the file the engine made.
    case replaceEverything(JSONValue)

    static func read(_ change: JSONValue) throws -> ProgressChange {
        let kind = change["kind"]?.text ?? ""

        switch kind {
        case "save-character": return .saveCharacter(change["progress"] ?? .null)
        case "delete-character": return .deleteCharacter(change["symbol"]?.text ?? "")
        case "save-word": return .saveWord(change["progress"] ?? .null)
        case "delete-word": return .deleteWord(change["text"]?.text ?? "")
        case "save-general": return .saveGeneral(change["general"] ?? .null)
        case "add-reviews": return .addReviews(change["reviews"]?.arrayValue ?? [])
        case "replace-everything": return .replaceEverything(change["file"] ?? .null)
        default: throw EngineError(code: "internal", message: "The engine reported an unknown change \"\(kind)\".")
        }
    }

    func apply(to database: ProgressDatabase) throws {
        switch self {
        case .saveCharacter(let progress):
            let symbol = progress["symbol"]?.text ?? ""
            try database.saveCharacter(symbol: symbol, progressText: try Self.text(of: progress))

        case .deleteCharacter(let symbol):
            try database.deleteCharacter(symbol: symbol)

        case .saveWord(let progress):
            let word = progress["text"]?.text ?? ""
            try database.saveWord(word, progressText: try Self.text(of: progress))

        case .deleteWord(let word):
            try database.deleteWord(word)

        case .saveGeneral(let general):
            try database.saveGeneral(try Self.text(of: general))

        case .addReviews(let reviews):
            try database.addReviews(try reviews.map(Self.readReview))

        case .replaceEverything(let file):
            try database.deleteEverything()
            try ProgressChange.saveGeneral(file["general"] ?? .null).apply(to: database)
            try ProgressChange.addReviews(file["reviews"]?.arrayValue ?? []).apply(to: database)

            for progress in file["characters"]?.arrayValue ?? [] {
                try ProgressChange.saveCharacter(progress).apply(to: database)
            }

            for progress in file["words"]?.arrayValue ?? [] {
                try ProgressChange.saveWord(progress).apply(to: database)
            }
        }
    }

    /// A review without its character, skill, score or time is refused rather than saved half-empty,
    /// which rolls back the whole response it came with.
    private static func readReview(_ review: JSONValue) throws -> ReviewRow {
        guard
            case .string(let symbol) = review["symbol"], !symbol.isEmpty,
            case .string(let skill) = review["skill"], !skill.isEmpty,
            case .number(let score) = review["score"],
            case .number(let reviewedAt) = review["reviewedAt"], reviewedAt.isFinite
        else {
            throw EngineError(code: "internal", message: "The engine reported an incomplete review.")
        }

        return ReviewRow(symbol: symbol, skill: skill, exerciseId: review["exerciseId"]?.text ?? "", score: score, reviewedAt: reviewedAt)
    }

    private static func text(of value: JSONValue) throws -> String {
        let data = try EngineCoding.encoder.encode(value)
        return String(decoding: data, as: UTF8.self)
    }
}
