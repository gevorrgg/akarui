import Foundation
import Observation

/// The learner's choices for Quick Reading. Every one is optional: nothing chosen means any topic,
/// and a difficulty and length that suit the learner.
struct QuickReadingSettings: Hashable, Sendable {
    var category: String?
    var level: ReadingLevel?
    var length: QuickReadingLength = .automatic
    /// Never widened: a learner who asks for kana only gets kana only.
    var script: ReadingScript = .any
}

enum QuickReadingLength: String, CaseIterable, Identifiable, Hashable, Sendable {
    case automatic
    case short
    case medium
    case long

    var id: String { rawValue }

    var name: String {
        switch self {
        case .automatic: return "Automatic"
        case .short: return "Short (up to 5 min)"
        case .medium: return "Medium (5–15 min)"
        case .long: return "Long (15–45 min)"
        }
    }

    func minutes(for level: ReadingLevel) -> ClosedRange<Int> {
        switch self {
        case .short: return 1...5
        case .medium: return 5...15
        case .long: return 15...45
        case .automatic:
            switch level {
            case .beginner, .n5: return 1...4
            case .n4: return 1...7
            case .n3: return 2...12
            case .n2: return 3...18
            case .n1, .advanced: return 5...25
            }
        }
    }
}

struct QuickReadingChoice: Sendable, Identifiable {
    let text: ReadingTextSummary
    let targetLevel: ReadingLevel
    /// Kanji occurrences the learner knows, weighted by how well they know them.
    let knownKanjiShare: Double
    let newKanji: [String]
    let knownWordShare: Double
    let isHarderThanWanted: Bool
    /// Why this text, in a sentence or two.
    let reasons: [String]

    var id: String { text.uid }
}

/// Quick Reading: picks the best text of the library for this learner, now. It is deterministic: the
/// same library, progress, history and choices always give the same text, and nothing is generated.
///
/// 1. The learner's level comes from how many kanji are strong in Cards (JLPT-sized steps).
/// 2. Require all explicit filters, even when the cycle is exhausted. Automatic difficulty also accepts
///    one level easier. Never change the script, even if that leaves no match.
/// 3. Each candidate is scored from its precomputed profile:
///      known kanji      45%   share of its kanji occurrences the learner knows (about 95% is best)
///      known words      25%   share of its content words the learner can be expected to know
///      level            15%   distance from the wanted level
///      length           10%   inside the wanted reading time
///      topic             5%   categories of texts the learner finished lately
///    and less for texts already finished (much less) or opened (a little).
/// 4. The best score wins; ties go to the lower id (the easier text).
enum QuickReading {
    static let idealKanjiShare = 0.95
    static let idealWordShare = 0.9
    static let candidateCount = 300

    /// JLPT-sized steps of strong kanji: about 100 for N5, 300 for N4, 650 for N3, 1,000 for N2, 2,000 for N1.
    static func learnerLevel(strongKanji: Int) -> ReadingLevel {
        switch strongKanji {
        case ..<20: return .beginner
        case ..<100: return .n5
        case ..<300: return .n4
        case ..<650: return .n3
        case ..<1000: return .n2
        case ..<2000: return .n1
        default: return .advanced
        }
    }

    /// The middle of AKARUI's difficulty band for each level (tools/reading/pipeline/difficulty.ts).
    static func targetDifficulty(_ level: ReadingLevel) -> Double {
        switch level {
        case .beginner: return 6
        case .n5: return 18
        case .n4: return 28
        case .n3: return 37
        case .n2: return 47
        case .n1: return 57
        case .advanced: return 67
        }
    }

    static func choose(
        library: ReadingLibrary,
        profile: ReaderProfile,
        history: ReadingHistory.Snapshot,
        settings: QuickReadingSettings,
        skipping skipped: Set<String>
    ) async throws -> QuickReadingChoice? {
        let learnerLevel = learnerLevel(strongKanji: profile.strongKanjiCount)
        let target = settings.level ?? learnerLevel
        let minutes = settings.length.minutes(for: target)
        let easier = ReadingLevel(step: target.step - 1)
        let preferred: Set<ReadingLevel> = settings.level == nil ? [target, easier] : [target]

        func matching(_ range: ClosedRange<Int>?) async throws -> [ReadingTextSummary] {
            // Skipped UIDs must not use up the query's limit and hide further exact matches.
            let found = try await library.candidates(
                levels: Array(preferred), minutes: range, category: settings.category, script: settings.script,
                targetDifficulty: targetDifficulty(target), limit: candidateCount + skipped.count
            )
            return Array(found.lazy.filter { !skipped.contains($0.uid) }.prefix(candidateCount))
        }

        var candidates = try await matching(minutes)
        if candidates.isEmpty && settings.length == .automatic {
            candidates = try await matching(nil)
        }
        guard !candidates.isEmpty else {
            return nil
        }

        let profiles = try await library.profiles(ids: candidates.map(\.id), withVocabulary: true)
        let words = try await library.vocabularyFactsTable()
        let likedCategories = try await recentlyFinishedCategories(history: history.newestFirst, library: library)

        var best: (score: Double, choice: QuickReadingChoice)?

        for text in candidates {
            guard let textProfile = profiles[text.id] else {
                continue
            }

            let kanji = kanjiShare(textProfile, profile: profile)
            let wordShare = knownWordShare(textProfile, words: words, profile: profile)
            // Projected glyphs no longer block decoding. Still use the real word and
            // character profile for familiarity; the reading aid teaches nothing by itself.
            let kanjiFit = fit(text.isHiraganaEdition ? 1 : kanji.share, ideal: idealKanjiShare)
            let wordFit = fit(wordShare, ideal: idealWordShare)
            // The practice band widens eligibility, not the source's fit. Prefer simpler prose.
            let level = text.level
            let levelFit = max(0, 1 - Double(abs(level.step - target.step)) * 0.35) - (level > target ? 0.1 : 0)
            let lengthFit = minutes.contains(text.readingMinutes) ? 1 : max(0, 1 - Double(distance(text.readingMinutes, minutes)) / Double(max(5, minutes.upperBound)))
            let topicFit = text.primaryCategory.map { likedCategories.contains($0) ? 1.0 : 0.0 } ?? 0
            var score = 0.45 * kanjiFit + 0.25 * wordFit + 0.15 * levelFit + 0.10 * lengthFit + 0.05 * topicFit

            if let entry = history.byUid[text.uid] {
                score -= entry.finishedAt != nil ? 0.6 : 0.15
            }

            let isBetter = best.map { score > $0.score + 1e-9 || (abs(score - $0.score) <= 1e-9 && text.id < $0.choice.text.id) } ?? true

            if isBetter {
                let kanjiAreHard = !text.isHiraganaEdition && kanji.share < idealKanjiShare - 0.12
                let practiceLevel = text.hiraganaLevel ?? level
                let isHarder = kanjiAreHard || practiceLevel > target || wordShare < idealWordShare - 0.15
                let choice = QuickReadingChoice(
                    text: text, targetLevel: target, knownKanjiShare: kanji.share, newKanji: kanji.new, knownWordShare: wordShare,
                    isHarderThanWanted: isHarder,
                    reasons: reasons(text: text, target: target, isAutomatic: settings.level == nil, kanjiShare: kanji.share, newKanji: kanji.new, wordShare: wordShare, learnerLevel: learnerLevel)
                )
                best = (score, choice)
            }
        }

        return best?.choice
    }

    /// 1 at the ideal; a text easier than ideal loses a little, a harder one loses quickly.
    static func fit(_ share: Double, ideal: Double) -> Double {
        share >= ideal ? 1 - (share - ideal) * 0.5 : max(0, 1 - (ideal - share) * 3)
    }

    static func distance(_ value: Int, _ range: ClosedRange<Int>) -> Int {
        value < range.lowerBound ? range.lowerBound - value : max(0, value - range.upperBound)
    }

    /// The kanji occurrences the learner knows, weighted by familiarity; a text without kanji is
    /// all known. Also the kanji the learner has not met, commonest in the text first.
    static func kanjiShare(_ textProfile: ReadingLibrary.TextProfile, profile: ReaderProfile) -> (share: Double, new: [String]) {
        let total = textProfile.kanji.reduce(0) { $0 + $1.count }

        guard total > 0 else {
            return (1, [])
        }

        let known = textProfile.kanji.reduce(0.0) { $0 + Double($1.count) * profile.familiarity($1.symbol) }
        let new = textProfile.kanji.filter { profile.strengths[$0.symbol] == nil }.sorted { $0.count > $1.count }.map(\.symbol)

        return (known / Double(total), new)
    }

    /// Content words the learner can be expected to know: an AKARUI word whose kanji they know, a
    /// common word whose kanji they know, or a common word in kana. Particles and endings do not count.
    static func knownWordShare(_ textProfile: ReadingLibrary.TextProfile, words: [Int: ReadingLibrary.VocabularyFacts], profile: ReaderProfile) -> Double {
        var total = 0
        var known = 0.0

        for (id, count) in textProfile.vocabulary {
            guard let word = words[id] else {
                continue
            }

            total += count
            let kanjiKnown = word.kanji.isEmpty ? 1 : word.kanji.map(profile.familiarity).min() ?? 0
            let isExpected = word.isAkaruiWord || word.isCommon
            let isKanaWord = word.isKanaOnly && word.isCommon
            known += Double(count) * (isKanaWord ? 1 : isExpected ? kanjiKnown : kanjiKnown * 0.5)
        }

        return total > 0 ? known / Double(total) : 1
    }

    private static func recentlyFinishedCategories(history: [ReadingHistory.Entry], library: ReadingLibrary) async throws -> Set<String> {
        var categories = Set<String>()

        for entry in history.lazy.filter({ $0.finishedAt != nil }).prefix(10) {
            if let summary = try await library.summary(uid: entry.uid) {
                categories.formUnion(try await library.categories(ofText: summary.id))
            }
        }

        return categories
    }

    private static func reasons(text: ReadingTextSummary, target: ReadingLevel, isAutomatic: Bool, kanjiShare: Double, newKanji: [String], wordShare: Double, learnerLevel: ReadingLevel) -> [String] {
        var reasons: [String] = []
        let percent = Int((kanjiShare * 100).rounded())

        if text.isHiraganaEdition {
            reasons.append("Hiragana Only · Original level: \(text.level.name).")
        } else if text.uniqueKanji == 0 {
            reasons.append("Written in kana only.")
        } else {
            reasons.append("You know about \(percent)% of its kanji" + (newKanji.isEmpty ? "." : "; \(newKanji.count) are new to you."))
        }

        reasons.append("About \(Int((wordShare * 100).rounded()))% of its words should be familiar.")
        if isAutomatic {
            reasons.append("Your estimated level is \(learnerLevel.name), based on the kanji you know.")
        } else if text.hiraganaLevel == target {
            reasons.append("The hiragana edition matches \(target.name).")
        } else if text.level == target {
            reasons.append("At the level you chose (\(target.name)).")
        } else {
            reasons.append("You chose \(target.name); this text is \(text.level.name).")
        }
        return reasons
    }
}

/// Retains the exact offered text when the lazy row is removed (including while reading or searching).
@MainActor
@Observable
final class QuickReadingSession {
    private(set) var choice: QuickReadingChoice?
    private(set) var foundNothing = false
    private(set) var isChoosing = false
    private var settings: QuickReadingSettings?
    private var offeredUIDs = Set<String>()
    private var generation = 0

    func use(_ filters: QuickReadingSettings) {
        guard filters != settings else { return }
        settings = filters
        generation += 1
        choice = nil
        offeredUIDs = []
        foundNothing = false
        isChoosing = false
    }

    /// Replace the result and the skip list together. Returning to the same filters after changing
    /// them is a new cycle, so comparing filter values alone cannot reject a stale response.
    func find(for filters: QuickReadingSettings, choose: (Set<String>) async throws -> QuickReadingChoice?) async rethrows {
        guard settings == filters, !isChoosing else { return }
        let request = generation
        isChoosing = true
        defer { if generation == request { isChoosing = false } }

        var skipped = offeredUIDs
        var next = try await choose(skipped)
        guard request == generation, !Task.isCancelled else { return }
        if next == nil && !skipped.isEmpty {
            skipped = []
            next = try await choose(skipped)
            guard request == generation, !Task.isCancelled else { return }
        }

        if let next { skipped.insert(next.text.uid) }
        offeredUIDs = skipped
        choice = next
        foundNothing = next == nil
    }
}
