import Foundation

/// The answers to each kind of question, in the shape the engine expects.
enum Answers {
    static func choice(_ value: String?) -> JSONValue {
        guard let value else {
            return .null
        }

        return .string(value)
    }

    static func selection(_ values: [String]) -> JSONValue { texts(values) }

    static func typing(_ text: String) -> JSONValue { .string(text) }

    static func drawing(_ judgedDrawing: JSONValue) -> JSONValue { judgedDrawing }

    /// A word written by hand: the judged drawing of each of its kanji, in order.
    static func wordDrawing(_ judgedDrawings: [JSONValue], hasSeenReading: Bool) -> JSONValue {
        .object(["drawings": .array(judgedDrawings), "hasSeenReading": .bool(hasSeenReading)])
    }

    static func strokeOrder(_ strokeIndex: Int) -> JSONValue { .number(Double(strokeIndex)) }

    static func pairing(mistakenPairIds: [String], mistakenAnswers: [String: String] = [:]) -> JSONValue {
        .object(["mistakenIds": texts(mistakenPairIds),
                 "mistakenAnswers": .object(mistakenAnswers.mapValues(JSONValue.string))])
    }

    static func tiles(_ tilesInOrder: [String]) -> JSONValue { texts(tilesInOrder) }

    static func cardRecall(_ rememberedRows: [String: Bool]) -> JSONValue {
        let rows = rememberedRows.mapValues { isRemembered in JSONValue.bool(isRemembered) }
        return .object(rows)
    }

    static func proofreading(_ rowOrNone: String) -> JSONValue { .string(rowOrNone) }

    static func passage(_ pickedSymbols: [String: String]) -> JSONValue {
        let picks = pickedSymbols.mapValues { symbol in JSONValue.string(symbol) }
        return .object(picks)
    }

    static func wordSprint(_ foundWords: [String]) -> JSONValue { texts(foundWords) }

    private static func texts(_ values: [String]) -> JSONValue {
        .array(values.map { JSONValue.string($0) })
    }
}

extension JSONValue {
    init(_ value: String) { self = .string(value) }
    init(_ value: Int) { self = .number(Double(value)) }
    init(_ value: Double) { self = .number(value) }
    init(_ value: Bool) { self = .bool(value) }
    init(_ values: [String]) { self = .array(values.map { JSONValue.string($0) }) }
}
