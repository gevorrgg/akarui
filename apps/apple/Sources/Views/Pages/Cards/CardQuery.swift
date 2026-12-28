import Foundation

/// Filtering applies to the entire active category. Only the visible dictionary page is
/// bounded; an exam always receives the unpaged scope, including the Saved constraint.
struct CardQuery: Equatable {
    var level = 5
    var filter = "all"
    var search = ""
    var savedOnly = false
    var offset = 0

    static let pageSize = 60

    func engineRequest(script: String) -> [String: JSONValue] {
        var request: [String: JSONValue] = [
            "script": .string(script),
            "filter": .string(filter),
            "search": .string(search),
            "savedOnly": .bool(savedOnly),
        ]
        if script == "kanji" { request["level"] = JSONValue(level) }
        return request
    }

    func browseRequest(script: String) -> [String: JSONValue] {
        var request = engineRequest(script: script)
        if script == "words" {
            request["limit"] = JSONValue(Self.pageSize)
            if offset > 0 { request["offset"] = JSONValue(offset) }
        }
        return request
    }
}
