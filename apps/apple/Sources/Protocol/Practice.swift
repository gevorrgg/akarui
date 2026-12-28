import Foundation

/// Pins are dashboard shortcuts, not the exercises favoured by the scheduler.
struct PracticePin: Codable, Hashable, Sendable, Identifiable {
    let id: String
    let name: String
    let available: Bool

    var icon: String {
        switch id {
        case "characters": "character.book.closed"
        case "words": "text.book.closed"
        case "handwriting": "pencil.and.scribble"
        case "listening": "headphones"
        case "difficult", "difficult-characters", "difficult-words": "flag"
        case "saved-characters", "saved-words": "bookmark"
        default: "rectangle.on.rectangle"
        }
    }
}

struct PracticeMenu: Codable, Hashable, Sendable {
    let choices: [PracticePin]
    let pinned: [PracticePin]
    let defaults: [PracticePin]
}

struct ConfusedPair: Codable, Sendable, Hashable, Identifiable {
    let symbols: [String]
    let count: Int
    let labels: [String]
    let sounds: [String]
    var id: String { symbols.joined(separator: "|") }
}

struct ExamOptions: Decodable, Sendable {
    struct Mode: Decodable, Sendable {
        let value: String
        let label: String
        let count: Int
    }
    let category: String
    let count: Int
    let modes: [Mode]
    let mode: String
    let questionCount: Int
}

/// History rows are compact. Only the just-finished exam includes the submitted answers.
struct ExamRecord: Codable, Sendable, Hashable {
    struct Skill: Codable, Sendable, Hashable {
        let name: String
        let scoreText: String
    }
    struct Mistake: Codable, Sendable, Hashable {
        var wordId: String? = nil
        let symbol: String
        let answer: String
        let correct: String
    }
    let date: String
    let category: String
    let mode: String
    let questionCount: Int
    let rightCount: Int
    let scoreText: String
    let changeText: String
    @DefaultList<Skill> var skills: [Skill]
    @DefaultList<Mistake> var mistakes: [Mistake]
}
