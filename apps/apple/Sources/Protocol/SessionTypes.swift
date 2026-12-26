import Foundation

// Session types ("profiles" in the engine): what a session asks, how hard, and which exercises.
// See engine/core/profiles.ts and the profile commands in spec/ENGINE-PROTOCOL.md.

/// One session type, kept as the JSON the engine sent so that fields a newer engine adds survive an
/// edit here. The properties read and change the fields this app shows.
struct SessionType: Hashable, Sendable {
    private(set) var json: [String: JSONValue]

    init(json: JSONValue) {
        self.json = json.objectValue
    }

    var asJSON: JSONValue { .object(json) }

    var id: String { json["id"]?.text ?? "" }

    var name: String {
        get { json["name"]?.text ?? "" }
        set { json["name"] = .string(newValue) }
    }

    var description: String { json["description"]?.text ?? "" }

    var questionCount: Int {
        get { Int(json["questionCount"]?.numberValue ?? 20) }
        set { json["questionCount"] = JSONValue(newValue) }
    }

    var difficulty: String {
        get { json["difficulty"]?.text ?? "adaptive" }
        set { json["difficulty"] = .string(newValue) }
    }

    var recallShare: Int {
        get { Int(json["recallShare"]?.numberValue ?? 50) }
        set { json["recallShare"] = JSONValue(newValue) }
    }

    func share(of category: String) -> Int {
        Int(json["categoryShares"]?[category]?.numberValue ?? 0)
    }

    mutating func setShare(_ share: Int, of category: String) {
        var shares = json["categoryShares"]?.objectValue ?? [:]
        shares[category] = JSONValue(share)
        json["categoryShares"] = .object(shares)
    }

    var totalShare: Int {
        json["categoryShares"]?.objectValue.values.reduce(0) { total, share in total + Int(share.numberValue) } ?? 0
    }

    var adaptsToWeakSkills: Bool {
        get { json["adaptsToWeakSkills"]?.boolValue ?? false }
        set { json["adaptsToWeakSkills"] = .bool(newValue) }
    }

    var source: String {
        get { json["source"]?.text ?? "new-and-known" }
        set { json["source"] = .string(newValue) }
    }

    var customSymbols: String {
        get { json["customSymbols"]?.text ?? "" }
        set { json["customSymbols"] = .string(newValue) }
    }

    var order: String {
        get { json["order"]?.text ?? "recommended" }
        set { json["order"] = .string(newValue) }
    }

    var maximumStrokes: Int {
        get { Int(json["maximumStrokes"]?.numberValue ?? 0) }
        set { json["maximumStrokes"] = JSONValue(newValue) }
    }

    var skipsMastered: Bool {
        get { json["skipsMastered"]?.boolValue ?? false }
        set { json["skipsMastered"] = .bool(newValue) }
    }

    var enabledSkills: [String] {
        get { json["enabledSkills"]?.arrayValue.map(\.text) ?? [] }
        set { json["enabledSkills"] = .array(newValue.map(JSONValue.string)) }
    }

    func isEnabled(exercise id: String) -> Bool {
        !(json["disabledExerciseIds"]?.arrayValue.contains(.string(id)) ?? false)
    }

    mutating func setEnabled(_ isEnabled: Bool, exercise id: String) {
        let others = (json["disabledExerciseIds"]?.arrayValue ?? []).filter { $0 != .string(id) }
        json["disabledExerciseIds"] = .array(isEnabled ? others : others + [.string(id)])
    }

    func frequency(of id: String) -> String {
        json["exerciseFrequencies"]?[id]?.text ?? "normal"
    }

    mutating func setFrequency(_ frequency: String, of id: String) {
        var frequencies = json["exerciseFrequencies"]?.objectValue ?? [:]
        frequencies[id] = .string(frequency)
        json["exerciseFrequencies"] = .object(frequencies)
    }

    func exactCount(of id: String) -> Int {
        Int(json["exactQuestionCounts"]?[id]?.numberValue ?? 0)
    }

    mutating func setExactCount(_ count: Int, of id: String) {
        var counts = json["exactQuestionCounts"]?.objectValue ?? [:]
        counts[id] = JSONValue(count)
        json["exactQuestionCounts"] = .object(counts)
    }
}

/// A category of exercises with what it trains, or a skill.
struct NamedChoice: Codable, Hashable, Sendable {
    let value: String
    let label: String
    @DefaultText var description: String
}

/// The labelled choices of a session type, as the engine names them.
struct SessionTypeChoices: Decodable, Hashable, Sendable {
    let difficulty: [NamedChoice]
    let source: [NamedChoice]
    let order: [NamedChoice]
    let frequency: [NamedChoice]
}

/// A read-only reference mix, independent of edits to this session type.
struct RecommendedMix: Decodable, Hashable, Sendable {
    let recallShare: Int
    let categoryShares: [String: Int]
}

/// The answer to profile.get.
struct SessionTypeDetail: Decodable, Hashable, Sendable {
    let profile: JSONValue
    let recommended: RecommendedMix
    let isBuiltIn: Bool
    let categories: [NamedChoice]
    let skills: [NamedChoice]
    let choices: SessionTypeChoices
}

/// The answer to profile.save.
struct SavedSessionType: Decodable, Sendable {
    let profile: JSONValue
}

/// The answer to profile.copy: the session types, with the new one in use.
struct CopiedSessionType: Decodable, Sendable {
    let activeProfileId: String
    let profiles: [ProfileSummary]
    let profile: JSONValue
}
