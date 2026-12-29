import Foundation

/// A precomputed, complete spelling of one printed piece. Keys in the pack use
/// the starting UTF-16 offset in the original; no reading is guessed by the app.
struct HiraganaSpelling: Decodable, Sendable {
    let text: String
    let romaji: String
}

/// Lists, search, Quick Reading and the reader use the same edition. Only the
/// opened document requests the potentially large spelling dictionary.
struct ReadingEdition {
    let script: ReadingScript
    let usesProjection: Bool

    init(script: ReadingScript, hasHiraganaTable: Bool) {
        self.script = script
        usesProjection = script == .hiragana && hasHiraganaTable
    }

    var tables: String {
        usesProjection ? "texts JOIN hiragana_readings h ON h.text_id = texts.id" : "texts"
    }

    var minutes: String { usesProjection ? "h.minutes" : "texts.reading_minutes" }

    var columns: String {
        let title = usesProjection ? "h.title, NULL" : "texts.title, texts.subtitle"
        let excerpt = usesProjection ? "h.excerpt, h.level" : "texts.excerpt, NULL"
        return """
            id, uid, \(title), title_english, author, origin, estimated_level, assigned_level, difficulty,
            characters, \(minutes), unique_kanji, primary_category, \(excerpt)
            """
    }

    /// An explicit source level still finds its original texts in the kana edition.
    /// With an older pack, only genuinely hiragana-only originals are eligible.
    func conditions(levels: [ReadingLevel]) -> [String] {
        var predicates: [String] = []
        if !levels.isEmpty {
            let accepted = levels.map { String($0.rawValue) }.joined(separator: ",")
            let original = "estimated_level IN (\(accepted))"
            predicates.append(usesProjection ? "(h.level IN (\(accepted)) OR \(original))" : original)
        }
        if !usesProjection, let condition = script.condition {
            predicates.append(condition)
        }
        return predicates
    }
}
