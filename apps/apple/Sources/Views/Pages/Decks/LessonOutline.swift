import Foundation
import Observation

/// Only explicit choices are stored locally. The course, progress and current
/// stage come exclusively from the engine, not from these disclosure preferences.
@Observable @MainActor
final class PathDisclosures {
    private static let preferenceKey = "decks.path.disclosures"
    private let preferences: UserDefaults?
    private var selections: [String: Bool]
    private var touchedThisVisit: Set<String> = []

    init(preferences: UserDefaults? = PathDisclosures.localPreferences) {
        self.preferences = preferences
        selections = preferences?.dictionary(forKey: Self.preferenceKey) as? [String: Bool] ?? [:]
    }

    private func address(_ level: DeckLevel, shelf: String) -> String {
        shelf == "path" ? String(level.id) : shelf + "." + String(level.id)
    }

    func isExpanded(_ level: DeckLevel, shelf: String = "path") -> Bool {
        // Start on the actual lesson even if this chapter was closed yesterday.
        // A deliberate collapse during this visit always wins over later refreshes.
        let key = address(level, shelf: shelf)
        if shelf == "path", level.isCurrent, !touchedThisVisit.contains(key) { return true }
        return selections[key] ?? (shelf != "path" || level.isCurrent)
    }

    func toggle(_ level: DeckLevel, shelf: String = "path") {
        selections[address(level, shelf: shelf)] = !isExpanded(level, shelf: shelf)
        touchedThisVisit.insert(address(level, shelf: shelf))
        preferences?.set(selections, forKey: Self.preferenceKey)
    }

    /// A disposable test profile must not close any section of the user's course.
    private static var localPreferences: UserDefaults? {
        #if DEBUG
        let arguments = ProcessInfo.processInfo.arguments
        if let name = arguments.firstIndex(of: "-AkaruiTestProgress"), arguments.indices.contains(name + 1) {
            return UserDefaults(suiteName: "app.akarui.test.path." + arguments[name + 1])
        }
        if arguments.contains("-AkaruiFreshProgress") { return nil }
        #endif
        return .standard
    }
}

/// Prepare homogeneous, stable lazy-stack targets. A collapsed stage contributes
/// just one heading, even if it includes hundreds of unstarted lessons.
struct LessonOutline {
    enum Row: Identifiable {
        case heading(id: String, title: String)
        case stage(DeckLevel, expanded: Bool)
        case topic(firstLesson: String, title: String, firstInStage: Bool)
        case lesson(DeckSummary, first: Bool, last: Bool)
        case note(id: String, text: String)

        var id: String {
            switch self {
            case .heading(let id, _): "heading." + id
            case .stage(let level, _): "stage.\(level.id)"
            case .topic(let firstLesson, _, _): "topic." + firstLesson
            case .lesson(let lesson, _, _): lesson.id
            case .note(let id, _): "note." + id
            }
        }
    }

    private(set) var rows: [Row] = []
    private(set) var initialTarget: String?
    private(set) var currentLesson: String?
    let searching: Bool

    @MainActor
    init(library: DeckLibrary, disclosures: PathDisclosures) {
        searching = library.results != nil
        if let results = library.results {
            rows.append(.heading(id: "results", title: "Lessons"))
            appendLessons(results)
            return
        }

        if let custom = library.custom, !custom.isEmpty {
            rows.append(.heading(id: "custom", title: "My Lessons"))
            appendLessons(custom)
        }

        for level in library.levels ?? [] {
            let expanded = disclosures.isExpanded(level, shelf: library.script)
            rows.append(.stage(level, expanded: expanded))
            if level.isCurrent {
                let target = level.decks.first(where: \.isCurrent)
                initialTarget = expanded ? target?.id : rows.last?.id
                currentLesson = target?.id
            }
            if expanded {
                appendLessons(level.decks, showsTopics: library.script == "path")
                if library.isKana && !level.description.isEmpty {
                    rows.append(.note(id: String(level.id), text: level.description))
                }
            }
        }
    }

    /// Only neighbours in the same topic share an inset divider. A caption
    /// belongs to the stage, never to a clickable lesson or its Peek gesture.
    private mutating func appendLessons(_ lessons: [DeckSummary], showsTopics: Bool = false) {
        for (index, lesson) in lessons.enumerated() {
            let topic = showsTopics ? lesson.topicHeading : nil
            if let topic {
                rows.append(.topic(firstLesson: lesson.id, title: topic, firstInStage: index == 0))
            }
            let endsGroup = index == lessons.count - 1 || (showsTopics && lessons[index + 1].topicHeading != nil)
            rows.append(.lesson(lesson, first: index == 0 || topic != nil, last: endsGroup))
        }
    }
}
