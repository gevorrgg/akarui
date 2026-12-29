import Foundation

/// The reading library: the bundled pack (content-packs/reading/akarui-reading.sqlite, built by
/// `npm run reading`), read on an actor of its own so the interface never waits. Lists, filters and
/// searches read only the small indexed tables; a text's body is read and decoded when it is opened.
actor ReadingLibrary {
    static let packName = "akarui-reading"

    private let file: ReadingPackFile
    private let hasHiraganaTable: Bool
    private var kanjiSymbols: [Int: String] = [:]
    private var kanjiIds: [String: Int] = [:]
    private var akaruiKanjiLevels: [String: Int] = [:]
    private var vocabularyFacts: [Int: VocabularyFacts]?
    private var cachedCategories: [ReadingCategory]?

    /// What Quick Reading needs to know of each word to judge whether the learner can read it.
    struct VocabularyFacts: Sendable {
        let kanji: [String]
        let isAkaruiWord: Bool
        let isCommon: Bool
        let isKanaOnly: Bool
    }

    init(url: URL) throws {
        let pack = try ReadingPackFile(url: url)
        var supportsProjection = false
        try pack.query("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'hiragana_readings'") { _ in
            supportsProjection = true
        }
        file = pack
        hasHiraganaTable = supportsProjection
    }

    static func openBundled() throws -> ReadingLibrary {
        guard let url = Bundle.main.url(forResource: packName, withExtension: "sqlite") else {
            throw DatabaseError(message: "The reading library is missing from the app. Build it with npm run reading.")
        }

        return try ReadingLibrary(url: url)
    }

    // Facts about the pack

    func textCount() throws -> Int {
        var count = 0
        try file.query("SELECT COUNT(*) FROM texts") { row in count = row.int(0) }
        return count
    }

    func categories() throws -> [ReadingCategory] {
        if let cachedCategories {
            return cachedCategories
        }

        var categories: [ReadingCategory] = []
        try file.query("SELECT id, name, text_count FROM categories WHERE text_count > 0 ORDER BY name") { row in
            categories.append(ReadingCategory(id: row.text(0), name: row.text(1), textCount: row.int(2)))
        }
        cachedCategories = categories
        return categories
    }

    private func loadKanji() throws {
        guard kanjiSymbols.isEmpty else {
            return
        }

        try file.query("SELECT id, symbol, akarui_level FROM kanji") { row in
            let symbol = row.text(1)
            kanjiSymbols[row.int(0)] = symbol
            kanjiIds[symbol] = row.int(0)

            if let level = row.optionalInt(2) {
                akaruiKanjiLevels[symbol] = level
            }
        }
    }

    /// Whether AKARUI teaches this kanji, so that it has a character page and can be studied.
    func isAkaruiKanji(_ symbol: String) throws -> Bool {
        try loadKanji()
        return akaruiKanjiLevels[symbol] != nil
    }

    // Lists

    private func edition(_ script: ReadingScript) -> ReadingEdition {
        ReadingEdition(script: script, hasHiraganaTable: hasHiraganaTable)
    }

    private static func readSummary(_ row: ReadingPackFile.Row) -> ReadingTextSummary {
        ReadingTextSummary(
            id: row.int(0),
            uid: row.text(1),
            title: row.text(2),
            subtitle: row.optionalText(3),
            titleEnglish: row.optionalText(4),
            author: row.text(5),
            origin: row.text(6),
            level: ReadingLevel(rawValue: row.int(7)) ?? .advanced,
            assignedLevel: row.optionalInt(8).flatMap(ReadingLevel.init(rawValue:)),
            difficulty: row.double(9),
            characters: row.int(10),
            readingMinutes: row.int(11),
            uniqueKanji: row.int(12),
            primaryCategory: row.optionalText(13),
            excerpt: row.text(14),
            hiraganaLevel: row.optionalInt(15).flatMap(ReadingLevel.init(rawValue:))
        )
    }

    /// One page of the library, easiest first, or of search results, best first.
    func page(_ filter: ReadingFilter, offset: Int, limit: Int) throws -> (texts: [ReadingTextSummary], total: Int) {
        let search = filter.search.trimmingCharacters(in: .whitespacesAndNewlines)
        let edition = edition(filter.script)
        var conditions = edition.conditions(levels: [filter.level].compactMap { $0 })
        var values: [ReadingPackFile.Value] = []

        if let category = filter.category {
            conditions.append("id IN (SELECT text_id FROM text_categories WHERE category = ?)")
            values.append(.text(category))
        }

        let whereClause = conditions.isEmpty ? "" : "WHERE " + conditions.joined(separator: " AND ")
        if !search.isEmpty {
            var ranked = try searchTextIds(search, includeHiragana: edition.usesProjection)
            if !conditions.isEmpty || edition.usesProjection {
                var allowed = Set<Int>()
                try file.query("SELECT id FROM \(edition.tables) \(whereClause)", values) { row in allowed.insert(row.int(0)) }
                ranked = ranked.filter(allowed.contains)
            }
            let pageIds = Array(ranked.dropFirst(offset).prefix(limit))
            let summaries = try summaries(ids: pageIds, script: filter.script)
            return (pageIds.compactMap { id in summaries[id] }, ranked.count)
        }
        var total = 0
        try file.query("SELECT COUNT(*) FROM \(edition.tables) \(whereClause)", values) { row in total = row.int(0) }

        var texts: [ReadingTextSummary] = []
        // Ids follow difficulty, easiest first (see the build).
        try file.query("SELECT \(edition.columns) FROM \(edition.tables) \(whereClause) ORDER BY id LIMIT ? OFFSET ?", values + [.integer(Int64(limit)), .integer(Int64(offset))]) { row in
            texts.append(Self.readSummary(row))
        }

        return (texts, total)
    }

    func summaries(ids: [Int], script: ReadingScript = .any) throws -> [Int: ReadingTextSummary] {
        let edition = edition(script)
        var found: [Int: ReadingTextSummary] = [:]

        for chunk in ids.chunked(into: 500) {
            let marks = chunk.map { _ in "?" }.joined(separator: ",")
            try file.query("SELECT \(edition.columns) FROM \(edition.tables) WHERE id IN (\(marks))", chunk.map { .integer(Int64($0)) }) { row in
                let summary = Self.readSummary(row)
                found[summary.id] = summary
            }
        }

        return found
    }

    func summary(uid: String, hiraganaOnly: Bool = false) throws -> ReadingTextSummary? {
        let edition = edition(hiraganaOnly ? .hiragana : .any)
        var found: ReadingTextSummary?
        let conditions = (["uid = ?"] + edition.conditions(levels: [])).joined(separator: " AND ")
        try file.query("SELECT \(edition.columns) FROM \(edition.tables) WHERE \(conditions)", [.text(uid)]) { row in found = Self.readSummary(row) }
        return found
    }

    // Search: titles and authors, then the words and kanji the texts contain.

    /// Texts that match every part of the search (parts are separated by spaces), best first: a
    /// match in the title or author first, then by how often the words or kanji occur.
    private func searchTextIds(_ search: String, includeHiragana: Bool) throws -> [Int] {
        try loadKanji()
        let parts = search.split(whereSeparator: \.isWhitespace).map(String.init)
        var scores: [Int: Double] = [:]
        var isFirstPart = true

        for part in parts {
            var partScores: [Int: Double] = [:]
            let pattern = "%\(part)%"

            try file.query("SELECT id FROM texts WHERE title LIKE ? OR author LIKE ? OR title_english LIKE ? OR subtitle LIKE ? OR author_reading LIKE ?", Array(repeating: .text(pattern), count: 5)) { row in
                partScores[row.int(0), default: 0] += 1_000_000
            }
            if includeHiragana {
                try file.query("SELECT text_id FROM hiragana_readings WHERE title LIKE ? OR excerpt LIKE ?", [.text(pattern), .text(pattern)]) { row in
                    partScores[row.int(0), default: 0] += 1_000_000
                }
            }

            for vocabularyId in try matchingVocabulary(part) {
                for posting in try postings(table: "vocabulary_postings", column: "vocabulary_id", id: vocabularyId) {
                    partScores[posting.id, default: 0] += Double(posting.count)
                }
            }

            // A lone kanji, or kanji the words did not catch, are searched as characters.
            let kanji = part.unicodeScalars.filter(ReaderProfile.isKanji).map { String($0) }

            if part.count == 1 || partScores.isEmpty {
                for symbol in kanji {
                    guard let kanjiId = kanjiIds[symbol] else {
                        continue
                    }

                    for posting in try postings(table: "kanji_postings", column: "kanji_id", id: kanjiId) {
                        partScores[posting.id, default: 0] += Double(posting.count) / Double(max(1, kanji.count))
                    }
                }
            }

            if isFirstPart {
                scores = partScores
                isFirstPart = false
            } else {
                scores = scores.filter { id, _ in partScores[id] != nil }.mapValues { $0 }
                for (id, score) in partScores where scores[id] != nil {
                    scores[id, default: 0] += score
                }
            }
        }

        return scores.sorted { first, second in first.value == second.value ? first.key < second.key : first.value > second.value }.map(\.key)
    }

    /// Words whose dictionary form, reading or a written form is the search, then those that begin with it.
    private func matchingVocabulary(_ part: String) throws -> [Int] {
        var ids: [Int] = []
        var seen = Set<Int>()
        let hiragana = part.applyingTransform(.hiraganaToKatakana, reverse: true) ?? part

        func add(_ row: ReadingPackFile.Row) {
            let id = row.int(0)
            if seen.insert(id).inserted { ids.append(id) }
        }

        try file.query("SELECT id FROM vocabulary WHERE lemma = ? OR reading = ? ORDER BY occurrences DESC LIMIT 30", [.text(part), .text(hiragana)], row: add)
        try file.query("SELECT DISTINCT vocabulary_id FROM forms WHERE surface = ? AND vocabulary_id IS NOT NULL LIMIT 30", [.text(part)], row: add)

        if ids.isEmpty && part.count >= 2 {
            try file.query("SELECT id FROM vocabulary WHERE lemma >= ? AND lemma < ? ORDER BY occurrences DESC LIMIT 20", [.text(part), .text(part + "\u{10FFFF}")], row: add)
        }

        return ids
    }

    private func postings(table: String, column: String, id: Int) throws -> [(id: Int, count: Int)] {
        var data: Data?
        try file.query("SELECT texts FROM \(table) WHERE \(column) = ?", [.integer(Int64(id))]) { row in data = row.data(0) }
        return try data.map(PackDecoding.counts) ?? []
    }

    // Profiles, for the share of known kanji and for Quick Reading

    struct TextProfile: Sendable {
        let kanji: [(symbol: String, count: Int)]
        let vocabulary: [(id: Int, count: Int)]
    }

    func profiles(ids: [Int], withVocabulary: Bool) throws -> [Int: TextProfile] {
        try loadKanji()
        var profiles: [Int: TextProfile] = [:]
        let columns = withVocabulary ? "text_id, kanji, vocabulary" : "text_id, kanji"

        for chunk in ids.chunked(into: 500) {
            let marks = chunk.map { _ in "?" }.joined(separator: ",")
            try file.query("SELECT \(columns) FROM text_profiles WHERE text_id IN (\(marks))", chunk.map { .integer(Int64($0)) }) { row in
                let kanji = try PackDecoding.counts(row.data(1)).map { pair in (symbol: kanjiSymbols[pair.id] ?? "", count: pair.count) }
                let vocabulary = withVocabulary ? try PackDecoding.counts(row.data(2)) : []
                profiles[row.int(0)] = TextProfile(kanji: kanji, vocabulary: vocabulary)
            }
        }

        return profiles
    }

    /// Every content word's kanji and how common it is, read once.
    func vocabularyFactsTable() throws -> [Int: VocabularyFacts] {
        if let vocabularyFacts {
            return vocabularyFacts
        }

        var facts: [Int: VocabularyFacts] = [:]
        try file.query("SELECT id, kanji, is_akarui_word, is_common, is_kana_only FROM vocabulary WHERE is_content_word = 1") { row in
            facts[row.int(0)] = VocabularyFacts(kanji: row.text(1).map(String.init), isAkaruiWord: row.int(2) == 1, isCommon: row.int(3) == 1, isKanaOnly: row.int(4) == 1)
        }
        vocabularyFacts = facts
        return facts
    }

    /// Quick Reading's candidates: texts of these levels, in this length and topic, nearest the
    /// target difficulty first.
    func candidates(levels: [ReadingLevel], minutes: ClosedRange<Int>?, category: String?, script: ReadingScript = .any, targetDifficulty: Double, limit: Int) throws -> [ReadingTextSummary] {
        guard !levels.isEmpty else { return [] }
        let edition = edition(script)
        var conditions = edition.conditions(levels: levels)
        var values: [ReadingPackFile.Value] = []

        if let minutes {
            conditions.append("\(edition.minutes) BETWEEN ? AND ?")
            values += [.integer(Int64(minutes.lowerBound)), .integer(Int64(minutes.upperBound))]
        }

        if let category {
            conditions.append("id IN (SELECT text_id FROM text_categories WHERE category = ?)")
            values.append(.text(category))
        }

        var texts: [ReadingTextSummary] = []
        let order = edition.usesProjection ? "difficulty, id" : "ABS(difficulty - ?), id"
        if !edition.usesProjection { values.append(.real(targetDifficulty)) }
        let sql = "SELECT \(edition.columns) FROM \(edition.tables) WHERE \(conditions.joined(separator: " AND ")) ORDER BY \(order) LIMIT ?"
        try file.query(sql, values + [.integer(Int64(limit))]) { row in texts.append(Self.readSummary(row)) }
        return texts
    }

    func categories(ofText id: Int) throws -> [String] {
        var categories: [String] = []
        try file.query("SELECT category FROM text_categories WHERE text_id = ?", [.integer(Int64(id))]) { row in categories.append(row.text(0)) }
        return categories
    }

    // Opening a text

    /// Read only the selected text's vocabulary, in batches, without decompressing other stories.
    private func lemmas(for identifiers: [Int]) throws -> [String] {
        var words: [String] = []
        for part in identifiers.chunked(into: 400) {
            let marks = part.map { _ in "?" }.joined(separator: ",")
            try file.query("SELECT DISTINCT lemma FROM vocabulary WHERE is_content_word = 1 AND id IN (\(marks))",
                           part.map { .integer(Int64($0)) }) { row in words.append(row.text(0)) }
        }
        return words
    }

    func vocabulary(id: Int) throws -> ReadingVocabulary? {
        var found: ReadingVocabulary?
        try file.query("SELECT id, lemma, reading, part_of_speech, gloss, is_akarui_word, is_common, kanji FROM vocabulary WHERE id = ?", [.integer(Int64(id))]) { row in
            found = ReadingVocabulary(
                id: row.int(0), lemma: row.text(1), reading: row.optionalText(2), partOfSpeech: row.text(3), gloss: row.optionalText(4),
                isAkaruiWord: row.int(5) == 1, isCommon: row.int(6) == 1, kanji: row.text(7).map(String.init)
            )
        }
        return found
    }

    /// Resolve the optional practice action while decoding the text. Inserting
    /// header rows after the first paragraph is on screen moves the whole book.
    func document(uid: String, hiraganaOnly: Bool = false,
                  practice: @Sendable ([String]) async -> [String] = { _ in [] }) async throws -> ReadingDocument {
        guard let summary = try summary(uid: uid, hiraganaOnly: hiraganaOnly) else {
            throw DatabaseError(message: "This text is no longer in the library.")
        }

        let profile = try? profiles(ids: [summary.id], withVocabulary: true)[summary.id]
        let words = (try? lemmas(for: profile?.vocabulary.map(\.id) ?? [])) ?? []
        async let practiceWords = practice(words)

        var body = Data()
        var structure = Data()
        var readings = Data()
        var translation: String?
        var alignments: [ReadingPassages.Alignment] = []
        // The first eight columns are common to both editions (including byte counts).
        try file.query("SELECT * FROM text_content WHERE text_id = ?", [.integer(Int64(summary.id))]) { row in
            body = try PackDecoding.inflate(row.data(1))
            structure = try PackDecoding.inflate(row.data(3))
            readings = try PackDecoding.inflate(row.data(5))
            translation = row.optionalText(7)
            if let json = row.optionalText(8) {
                alignments = try JSONDecoder().decode([ReadingPassages.Alignment].self, from: Data(json.utf8))
            }
        }

        let bodyUnits = Array((String(data: body, encoding: .utf8) ?? "").utf16)
        // The source's readings are separated by the unit separator character.
        let sourceReadings = (String(data: readings, encoding: .utf8) ?? "").split(separator: "\u{1F}", omittingEmptySubsequences: false).map(String.init)
        let decoded = PackedTextStructure.decode(structure)
        let forms = try loadForms(Set(decoded.words.filter(\.hasForm).map(\.formID)))
        var builder = ReadingParagraphBuilder(body: bodyUnits, structure: decoded, sourceReadings: sourceReadings, forms: forms)
        if summary.isHiraganaEdition {
            try file.query("SELECT projection FROM hiragana_readings WHERE text_id = ?", [.integer(Int64(summary.id))]) { row in
                builder.projection = try JSONDecoder().decode([String: HiraganaSpelling].self, from: Data(row.text(0).utf8))
            }
        }
        let paragraphs = builder.build()

        return ReadingDocument(
            summary: summary,
            kanji: profile?.kanji.map(\.symbol) ?? [],
            lemmas: words,
            practiceWords: await practiceWords,
            paragraphs: paragraphs,
            sentenceCount: decoded.sentences.count,
            provenance: try provenance(of: summary.id),
            keywords: try keywords(of: summary.id),
            categories: try categories(ofText: summary.id),
            translation: translation,
            passages: ReadingPassages(body: bodyUnits, sentences: decoded.sentences, alignments: alignments,
                                      changes: builder.spellingChanges)
        )
    }

    private func keywords(of id: Int) throws -> [String] {
        var keywords: [String] = []
        try file.query("SELECT keywords FROM texts WHERE id = ?", [.integer(Int64(id))]) { row in
            keywords = row.text(0).split(separator: " ").map(String.init)
        }
        return keywords
    }

    private func provenance(of id: Int) throws -> ReadingProvenance {
        var provenance: ReadingProvenance?
        let sql = """
            SELECT s.name, s.url, t.source_url, t.licence, t.attribution, t.origin, t.publication, t.processing_notes, t.imported_at,
                   t.difficulty, t.difficulty_version, t.assigned_level, s.notes
            FROM texts t JOIN sources s ON s.id = t.source_id WHERE t.id = ?
            """
        try file.query(sql, [.integer(Int64(id))]) { row in
            let publication = (try? JSONSerialization.jsonObject(with: Data(row.text(6).utf8))) as? [String: String] ?? [:]
            var notes = (try? JSONSerialization.jsonObject(with: Data(row.text(7).utf8))) as? [String] ?? []
            if let sourceNotes = row.optionalText(12) { notes.append(sourceNotes) }
            let assigned = row.optionalInt(11).flatMap(ReadingLevel.init(rawValue:))
            let difficultyNote = "Difficulty \(Int(row.double(9).rounded())) of 100 (AKARUI estimate, version \(row.int(10)))" + (assigned.map { "; written for \($0.name)" } ?? "")

            provenance = ReadingProvenance(
                sourceName: row.text(0), sourceUrl: row.text(1), textUrl: row.text(2), licence: row.text(3), attribution: row.text(4),
                origin: row.text(5), publication: publication.filter { !$0.value.isEmpty }, processingNotes: notes, importedAt: row.text(8),
                difficultyNote: difficultyNote
            )
        }

        guard let provenance else {
            throw DatabaseError(message: "The text's source is missing from the library.")
        }

        return provenance
    }

    private func loadForms(_ ids: Set<Int>) throws -> [Int: ReadingForm] {
        var forms: [Int: ReadingForm] = [:]

        for chunk in Array(ids).chunked(into: 500) {
            let marks = chunk.map { _ in "?" }.joined(separator: ",")
            try file.query("SELECT * FROM forms WHERE id IN (\(marks))", chunk.map { .integer(Int64($0)) }) { row in
                let ruby = (row.optionalText(3) ?? "").split(separator: ";").compactMap { part -> (offset: Int, length: Int, reading: String)? in
                    let fields = part.split(separator: ",", maxSplits: 2).map(String.init)
                    guard fields.count == 3, let offset = Int(fields[0]), let length = Int(fields[1]) else { return nil }
                    return (offset, length, fields[2])
                }
                forms[row.int(0)] = ReadingForm(
                    vocabularyId: row.optionalInt(1), surface: row.text(2), ruby: ruby, confidence: row.optionalInt(4),
                    pronunciation: row.optionalText(5), romaji: row.optionalText(6), meaning: row.optionalText(7)
                )
            }
        }

        return forms
    }
}

extension Array {
    /// The array cut into consecutive pieces of at most `size` elements.
    func chunked(into size: Int) -> [[Element]] {
        stride(from: 0, to: count, by: size).map { start in Array(self[start..<Swift.min(count, start + size)]) }
    }
}
