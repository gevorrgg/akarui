import Foundation

/// The reading library: the bundled pack (content-packs/reading/akarui-reading.sqlite, built by
/// `npm run reading`), read on an actor of its own so the interface never waits. Lists, filters and
/// searches read only the small indexed tables; a text's body is read and decoded when it is opened.
actor ReadingLibrary {
    static let packName = "akarui-reading"

    private let file: ReadingPackFile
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
        file = try ReadingPackFile(url: url)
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

    private static let summaryColumns = """
        id, uid, title, subtitle, title_english, author, origin, estimated_level, assigned_level, difficulty,
        characters, reading_minutes, unique_kanji, primary_category, excerpt
        """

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
            excerpt: row.text(14)
        )
    }

    /// One page of the library, easiest first, or of search results, best first.
    func page(_ filter: ReadingFilter, offset: Int, limit: Int) throws -> (texts: [ReadingTextSummary], total: Int) {
        let search = filter.search.trimmingCharacters(in: .whitespacesAndNewlines)

        if !search.isEmpty {
            let ranked = try searchTextIds(search)
            let allowed = try filteredIds(level: filter.level, category: filter.category, script: filter.script, among: ranked)
            let pageIds = Array(allowed.dropFirst(offset).prefix(limit))
            let summaries = try summaries(ids: pageIds)
            return (pageIds.compactMap { id in summaries[id] }, allowed.count)
        }

        var conditions: [String] = []
        var values: [ReadingPackFile.Value] = []

        if let level = filter.level {
            conditions.append("estimated_level = ?")
            values.append(.integer(Int64(level.rawValue)))
        }

        if let category = filter.category {
            conditions.append("id IN (SELECT text_id FROM text_categories WHERE category = ?)")
            values.append(.text(category))
        }

        if let script = filter.script.condition {
            conditions.append(script)
        }

        let whereClause = conditions.isEmpty ? "" : "WHERE " + conditions.joined(separator: " AND ")
        var total = 0
        try file.query("SELECT COUNT(*) FROM texts \(whereClause)", values) { row in total = row.int(0) }

        var texts: [ReadingTextSummary] = []
        // Ids follow difficulty, easiest first (see the build).
        try file.query("SELECT \(Self.summaryColumns) FROM texts \(whereClause) ORDER BY id LIMIT ? OFFSET ?", values + [.integer(Int64(limit)), .integer(Int64(offset))]) { row in
            texts.append(Self.readSummary(row))
        }

        return (texts, total)
    }

    func summaries(ids: [Int]) throws -> [Int: ReadingTextSummary] {
        var found: [Int: ReadingTextSummary] = [:]

        for chunk in ids.chunked(into: 500) {
            let marks = chunk.map { _ in "?" }.joined(separator: ",")
            try file.query("SELECT \(Self.summaryColumns) FROM texts WHERE id IN (\(marks))", chunk.map { .integer(Int64($0)) }) { row in
                let summary = Self.readSummary(row)
                found[summary.id] = summary
            }
        }

        return found
    }

    func summary(uid: String) throws -> ReadingTextSummary? {
        var found: ReadingTextSummary?
        try file.query("SELECT \(Self.summaryColumns) FROM texts WHERE uid = ?", [.text(uid)]) { row in found = Self.readSummary(row) }
        return found
    }

    private func filteredIds(level: ReadingLevel?, category: String?, script: ReadingScript, among ranked: [Int]) throws -> [Int] {
        guard level != nil || category != nil || script != .any else {
            return ranked
        }

        var allowed = Set<Int>()
        var conditions: [String] = []
        var values: [ReadingPackFile.Value] = []

        if let level {
            conditions.append("estimated_level = ?")
            values.append(.integer(Int64(level.rawValue)))
        }

        if let category {
            conditions.append("id IN (SELECT text_id FROM text_categories WHERE category = ?)")
            values.append(.text(category))
        }

        if let script = script.condition {
            conditions.append(script)
        }

        try file.query("SELECT id FROM texts WHERE " + conditions.joined(separator: " AND "), values) { row in allowed.insert(row.int(0)) }
        return ranked.filter(allowed.contains)
    }

    // Search: titles and authors, then the words and kanji the texts contain.

    /// Texts that match every part of the search (parts are separated by spaces), best first: a
    /// match in the title or author first, then by how often the words or kanji occur.
    private func searchTextIds(_ search: String) throws -> [Int] {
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
        var conditions = ["estimated_level IN (\(levels.map { String($0.rawValue) }.joined(separator: ",")))"]
        var values: [ReadingPackFile.Value] = []

        if let minutes {
            conditions.append("reading_minutes BETWEEN ? AND ?")
            values += [.integer(Int64(minutes.lowerBound)), .integer(Int64(minutes.upperBound))]
        }

        if let category {
            conditions.append("id IN (SELECT text_id FROM text_categories WHERE category = ?)")
            values.append(.text(category))
        }

        if let script = script.condition {
            conditions.append(script)
        }

        var texts: [ReadingTextSummary] = []
        let sql = "SELECT \(Self.summaryColumns) FROM texts WHERE \(conditions.joined(separator: " AND ")) ORDER BY ABS(difficulty - ?), id LIMIT ?"
        try file.query(sql, values + [.real(targetDifficulty), .integer(Int64(limit))]) { row in texts.append(Self.readSummary(row)) }
        return texts
    }

    func categories(ofText id: Int) throws -> [String] {
        var categories: [String] = []
        try file.query("SELECT category FROM text_categories WHERE text_id = ?", [.integer(Int64(id))]) { row in categories.append(row.text(0)) }
        return categories
    }

    // Opening a text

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

    func document(uid: String) throws -> ReadingDocument {
        guard let summary = try summary(uid: uid) else {
            throw DatabaseError(message: "This text is no longer in the library.")
        }

        var body = Data()
        var structure = Data()
        var readings = Data()
        var translation: String?
        try file.query("SELECT body, structure, readings, translation FROM text_content WHERE text_id = ?", [.integer(Int64(summary.id))]) { row in
            body = try PackDecoding.inflate(row.data(0))
            structure = try PackDecoding.inflate(row.data(1))
            readings = try PackDecoding.inflate(row.data(2))
            translation = row.optionalText(3)
        }

        let units = Array((String(data: body, encoding: .utf8) ?? "").utf16)
        let readingList = (String(data: readings, encoding: .utf8) ?? "").split(separator: "\u{1F}", omittingEmptySubsequences: false).map(String.init)
        let decoded = Self.decodeStructure(structure)
        let forms = try loadForms(Set(decoded.tokens.map(\.form).filter { $0 >= 0 }))
        let paragraphs = Self.buildParagraphs(units: units, decoded: decoded, explicitReadings: readingList, forms: forms)

        return ReadingDocument(
            summary: summary,
            paragraphs: paragraphs,
            sentenceCount: decoded.sentenceCount,
            provenance: try provenance(of: summary.id),
            keywords: try keywords(of: summary.id),
            categories: try categories(ofText: summary.id),
            translation: translation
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
            try file.query("SELECT id, vocabulary_id, surface, ruby, confidence FROM forms WHERE id IN (\(marks))", chunk.map { .integer(Int64($0)) }) { row in
                let ruby = (row.optionalText(3) ?? "").split(separator: ";").compactMap { part -> (offset: Int, length: Int, reading: String)? in
                    let fields = part.split(separator: ",", maxSplits: 2).map(String.init)
                    guard fields.count == 3, let offset = Int(fields[0]), let length = Int(fields[1]) else { return nil }
                    return (offset, length, fields[2])
                }
                forms[row.int(0)] = ReadingForm(vocabularyId: row.optionalInt(1), surface: row.text(2), ruby: ruby, confidence: row.optionalInt(4))
            }
        }

        return forms
    }

    // The structure blob (see tools/reading/pipeline/pack.ts)

    struct DecodedStructure: Sendable {
        var paragraphs: [(length: Int, isHeading: Bool)] = []
        var sentenceCount = 0
        var tokens: [(start: Int, length: Int, form: Int)] = []
        var explicitRuby: [(start: Int, length: Int, confidence: Int)] = []
    }

    static func decodeStructure(_ data: Data) -> DecodedStructure {
        var reader = VarintReader(data)
        var decoded = DecodedStructure()
        _ = reader.next()

        for _ in 0..<reader.next() {
            let value = reader.next()
            decoded.paragraphs.append((value / 2, value % 2 == 1))
        }

        decoded.sentenceCount = reader.next()

        for _ in 0..<decoded.sentenceCount {
            _ = reader.next()
            _ = reader.next()
        }

        var end = 0

        for _ in 0..<reader.next() {
            let start = end + reader.next()
            let length = reader.next()
            decoded.tokens.append((start, length, reader.next() - 1))
            end = start + length
        }

        end = 0

        for _ in 0..<reader.next() {
            let start = end + reader.next()
            let length = reader.next()
            decoded.explicitRuby.append((start, length, reader.next()))
            end = start + length
        }

        return decoded
    }

    /// Splits the body into paragraphs of pieces. A piece is a word, except that words under one
    /// furigana of their own (a number compound, or a reading the source gives over two words) are
    /// joined, so that the reading sits over all of them.
    static func buildParagraphs(units: [UInt16], decoded: DecodedStructure, explicitReadings: [String], forms: [Int: ReadingForm]) -> [ReadingParagraph] {
        func text(_ start: Int, _ length: Int) -> String {
            let end = min(units.count, start + length)
            return start < end ? String(decoding: units[start..<end], as: UTF16.self) : ""
        }

        func kanji(in text: String) -> [String] {
            var seen = Set<String>()
            return text.unicodeScalars.filter(ReaderProfile.isKanji).map { String($0) }.filter { seen.insert($0).inserted }
        }

        var paragraphs: [ReadingParagraph] = []
        var tokenIndex = 0
        var rubyIndex = 0
        var paragraphStart = 0
        var pieceNumber = 0

        for (paragraphNumber, paragraph) in decoded.paragraphs.enumerated() {
            let paragraphEnd = paragraphStart + paragraph.length
            var pieces: [ReadingPiece] = []
            var position = paragraphStart

            func addPiece(start: Int, end: Int, vocabularyId: Int?, ruby: [(offset: Int, length: Int, reading: String, isFromSource: Bool)]) {
                guard end > start else { return }
                let pieceText = text(start, end - start)
                pieces.append(ReadingPiece(id: pieceNumber, text: pieceText, ruby: ruby, vocabularyId: vocabularyId, kanji: kanji(in: pieceText)))
                pieceNumber += 1
            }

            while tokenIndex < decoded.tokens.count, decoded.tokens[tokenIndex].start < paragraphEnd {
                let token = decoded.tokens[tokenIndex]

                if token.start > position {
                    addPiece(start: position, end: token.start, vocabularyId: nil, ruby: [])
                }

                while rubyIndex < decoded.explicitRuby.count, decoded.explicitRuby[rubyIndex].start + decoded.explicitRuby[rubyIndex].length <= token.start {
                    rubyIndex += 1
                }

                var pieceEnd = token.start + token.length
                var pieceVocabulary = token.form >= 0 ? forms[token.form]?.vocabularyId : nil
                var ruby: [(offset: Int, length: Int, reading: String, isFromSource: Bool)] = []
                var lastToken = tokenIndex
                var explicit = rubyIndex

                // Furigana of its own over this word: take in every word it covers.
                while explicit < decoded.explicitRuby.count, decoded.explicitRuby[explicit].start < pieceEnd {
                    let annotation = decoded.explicitRuby[explicit]
                    pieceEnd = max(pieceEnd, annotation.start + annotation.length)

                    while lastToken + 1 < decoded.tokens.count, decoded.tokens[lastToken + 1].start < pieceEnd {
                        lastToken += 1
                        pieceEnd = max(pieceEnd, decoded.tokens[lastToken].start + decoded.tokens[lastToken].length)
                        if pieceVocabulary == nil, decoded.tokens[lastToken].form >= 0 { pieceVocabulary = forms[decoded.tokens[lastToken].form]?.vocabularyId }
                    }

                    let reading = explicit < explicitReadings.count ? explicitReadings[explicit] : ""
                    ruby.append((annotation.start - token.start, annotation.length, reading, annotation.confidence == 0))
                    explicit += 1
                }

                if ruby.isEmpty, token.form >= 0, let form = forms[token.form] {
                    ruby = form.ruby.map { ($0.offset, $0.length, $0.reading, false) }
                }

                addPiece(start: token.start, end: min(pieceEnd, paragraphEnd), vocabularyId: pieceVocabulary, ruby: ruby)
                position = min(pieceEnd, paragraphEnd)
                tokenIndex = lastToken + 1
                rubyIndex = explicit
            }

            if position < paragraphEnd {
                addPiece(start: position, end: paragraphEnd, vocabularyId: nil, ruby: [])
            }

            paragraphs.append(ReadingParagraph(id: paragraphNumber, isHeading: paragraph.isHeading, pieces: pieces))
            paragraphStart = paragraphEnd + 1
        }

        return paragraphs
    }
}

extension Array {
    func chunked(into size: Int) -> [[Element]] {
        stride(from: 0, to: count, by: size).map { start in Array(self[start..<Swift.min(count, start + size)]) }
    }
}
