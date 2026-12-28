import Foundation

/// An opaque engine identity, never reconstructed from a prompt, glyph or chosen answer.
struct CardMark: Codable, Hashable, Identifiable, Sendable {
    let id: String
    var difficult: Bool
    var saved: Bool

    enum Field: String, Sendable {
        case difficult, saved
    }

    subscript(_ field: Field) -> Bool {
        get { field == .difficult ? difficult : saved }
        set {
            if field == .difficult { difficult = newValue }
            else { saved = newValue }
        }
    }
}

/// Only the engine knows whether a dictionary lookup is unambiguous.
struct MarkLookup: Decodable, Sendable {
    let mark: CardMark?
}

/// In a multi-answer question targets only become available after judging.
struct MarkedTarget: Decodable, Hashable, Identifiable, Sendable {
    let text: String
    let mark: CardMark
    var id: String { mark.id }
}

/// A page of the learner's dictionary, filtered and ordered by the engine.
struct CardCollection: Decodable, Sendable {
    struct Entry: Codable, Hashable, Identifiable, Sendable {
        let text: String
        let reading: String
        let meaning: String
        let mark: CardMark
        let missText: String
        var strength: Double? = nil
        var isIntroduced: Bool? = nil
        var id: String { mark.id }
    }

    let entries: [Entry]
    let total: Int
    let emptyText: String
    let quickId: String?
}
