import SwiftUI
import XCTest
@testable import Akarui_macOS

final class ReadingPassageTests: XCTestCase {
    @MainActor
    func testHoverStaysOffDuringScrollAndMomentum() {
        let hover = ReaderHover()
        var first = false
        var second = false
        let firstHighlight = Binding(get: { first }, set: { first = $0 })
        let secondHighlight = Binding(get: { second }, set: { second = $0 })
        hover.update(word: 7, inside: true, highlight: firstHighlight)
        XCTAssertTrue(first)
        hover.setScrolling(true)
        XCTAssertFalse(first)
        hover.update(word: 11, inside: true, highlight: secondHighlight)
        XCTAssertFalse(second)
        hover.setScrolling(false)
        hover.update(word: 11, inside: true, highlight: secondHighlight)
        hover.update(word: 7, inside: false, highlight: firstHighlight)
        XCTAssertTrue(second)
        hover.reset()
        XCTAssertFalse(second)
    }

    func testSentenceGapsAreRelativeToThePreviousEnd() {
        // Two paragraphs of three and two UTF-16 units, separated by one line break.
        let structure = PackedTextStructure.decode(Data([1, 2, 6, 4, 2, 0, 3, 1, 2, 0, 0]))
        XCTAssertEqual(structure.sentences, [0..<3, 4..<6])
    }

    func testRepeatedWordsAndSelectionInBothDirections() {
        let body = "「これ を ください。それも ください。」"
        let passages = ReadingPassages(
            body: Array(body.utf16), sentences: [0..<11, 11..<21],
            alignments: [
                .init(start: 1, end: 10, translation: "This one, please.", sentence: true),
                .init(start: 11, end: 19, translation: "That one too, please.", sentence: true),
                .init(start: 11, end: 14, translation: "That one too", sentence: false),
            ]
        )
        let first = ReadingPiece(id: 0, start: 1, text: "これ", ruby: [], form: nil, kanji: [])
        let second = ReadingPiece(id: 1, start: 11, text: "それ", ruby: [], form: nil, kanji: [])
        let particle = ReadingPiece(id: 2, start: 13, text: "も", ruby: [], form: nil, kanji: [])
        let last = ReadingPiece(id: 3, start: 15, text: "ください", ruby: [], form: nil, kanji: [])
        let held = passages.select(last)
        XCTAssertEqual(passages.excerpt(held.range), "それも ください。」")
        XCTAssertEqual(passages.translation(held.range), "That one too, please.")
        XCTAssertEqual(passages.translation(passages.select(second).through(particle).range), "That one too")
        XCTAssertEqual(held.through(first).range, passages.select(first).through(last).range)
        XCTAssertEqual(passages.translation(held.through(first).range), "This one, please. That one too, please.")
        XCTAssertNil(passages.translation(held.through(particle).range))
        XCTAssertNil(passages.translation(first.range))
    }

    func testOneRubyDoesNotBorrowTheFirstWordsIdentity() throws {
        let body = Array("明日".utf16)
        var structure = PackedTextStructure()
        structure.paragraphs = [.init(length: 2, isHeading: false)]
        structure.words = [.init(start: 0, length: 1, formID: 1), .init(start: 1, length: 1, formID: 2)]
        structure.sourceFurigana = [.init(start: 0, length: 2, confidence: 0)]
        let form = ReadingForm(vocabularyId: 42, surface: "明", ruby: [], confidence: nil,
                               pronunciation: "めい", romaji: "mei", meaning: "bright")
        var builder = ReadingParagraphBuilder(body: body, structure: structure, sourceReadings: ["あした"], forms: [1: form])
        let piece = try XCTUnwrap(builder.build().first?.pieces.first)
        XCTAssertEqual(piece.range, 0..<2)
        XCTAssertEqual(piece.pronunciation, "あした")
        XCTAssertNil(piece.form)
        XCTAssertNil(piece.vocabularyId)
    }

    func testHiraganaSelectionKeepsOriginalOffsetsWordIDsAndTranslation() throws {
        let body = Array("学校へ。".utf16)
        var structure = PackedTextStructure()
        structure.paragraphs = [.init(length: body.count, isHeading: false)]
        structure.words = [.init(start: 0, length: 2, formID: 1), .init(start: 2, length: 1, formID: 2)]
        let school = ReadingForm(vocabularyId: 17, surface: "学校", ruby: [(0, 2, "がっこう")], confidence: 1,
                                 pronunciation: nil, romaji: nil, meaning: "school")
        let particle = ReadingForm(vocabularyId: 21, surface: "へ", ruby: [], confidence: nil,
                                   pronunciation: "え", romaji: "e", meaning: "towards")
        var builder = ReadingParagraphBuilder(body: body, structure: structure, sourceReadings: [], forms: [1: school, 2: particle])
        builder.projection = ["0": HiraganaSpelling(text: "がっこう", romaji: "gakkou")]
        let pieces = try XCTUnwrap(builder.build().first?.pieces)
        XCTAssertTrue(pieces.allSatisfy { $0.ruby.isEmpty })
        XCTAssertEqual(pieces[0].text, "学校")
        XCTAssertEqual(pieces[0].displayText, "がっこう")
        XCTAssertEqual(pieces[0].romaji, "gakkou")
        XCTAssertEqual(pieces[0].pronunciation, "がっこう")
        XCTAssertEqual(pieces[0].vocabularyId, 17)
        XCTAssertEqual(pieces[1].pronunciation, "え")
        XCTAssertEqual(pieces[1].start, 2)
        let passages = ReadingPassages(body: body, sentences: [0..<4],
                                       alignments: [.init(start: 0, end: 3, translation: "To school.", sentence: true)],
                                       changes: builder.spellingChanges)
        let phrase = passages.select(pieces[1]).through(pieces[0])
        XCTAssertEqual(passages.excerpt(phrase.range), "がっこうへ")
        XCTAssertEqual(passages.translation(phrase.range), "To school.")
    }

    func testAozoraHiraganaEditionKeepsItsIdentityThroughoutTheRealBook() async throws {
        guard let url = Bundle.main.url(forResource: ReadingLibrary.packName, withExtension: "sqlite") else {
            throw XCTSkip("The optional reading pack is not bundled.")
        }
        let pack = try ReadingPackFile(url: url)
        var supportsEditions = false
        try pack.query("SELECT 1 FROM sqlite_master WHERE name = 'hiragana_readings'") { _ in supportsEditions = true }
        guard supportsEditions else { throw XCTSkip("This reading pack predates the hiragana editions.") }

        let library = try ReadingLibrary(url: url)
        let uid = "aozora:055356"
        let candidates = try await library.candidates(
            levels: [.beginner], minutes: 15...45, category: nil, script: .hiragana,
            targetDifficulty: QuickReading.targetDifficulty(.beginner), limit: QuickReading.candidateCount
        )
        let summary = try XCTUnwrap(candidates.first { $0.uid == uid })
        XCTAssertEqual(summary.title, "ひよりげた")
        XCTAssertEqual(summary.level, .n4)
        XCTAssertEqual(summary.hiraganaLevel, .beginner)
        let matched = try await library.page(.init(search: summary.title, level: .n4, script: .hiragana), offset: 0, limit: 20)
        XCTAssertTrue(matched.texts.contains { $0.uid == uid })
        let original = try await library.document(uid: uid) { words in Array(words.prefix(2)) }
        XCTAssertFalse(original.kanji.isEmpty)
        XCTAssertFalse(original.lemmas.isEmpty)
        XCTAssertEqual(original.practiceWords, Array(original.lemmas.prefix(2)))
        let edition = try await library.document(uid: uid, hiraganaOnly: true)
        let source = original.paragraphs.flatMap(\.pieces)
        let kana = edition.paragraphs.flatMap(\.pieces)
        XCTAssertEqual(source.map(\.range), kana.map(\.range))
        XCTAssertEqual(source.map(\.vocabularyId), kana.map(\.vocabularyId))
        XCTAssertTrue(kana.contains { $0.text != $0.displayText })
        XCTAssertTrue(kana.allSatisfy { $0.ruby.isEmpty })
        let moon = try XCTUnwrap(kana.first { $0.text == "月" })
        let moonSentence = edition.passages.select(moon).range
        XCTAssertTrue(edition.passages.excerpt(moonSentence).hasPrefix("つきが"))
        XCTAssertEqual(edition.passages.translation(moonSentence), "When the moon came out, the wet bamboo leaves glistened.")
        let text = edition.passages.excerpt(edition.passages.body.indices)
        XCTAssertTrue(text.unicodeScalars.allSatisfy {
            (0x3041...0x3096).contains($0.value) || $0.value == 0x30fc ||
                $0.properties.isWhitespace || CharacterSet.punctuationCharacters.contains($0)
        })
    }

    func testShoppingInTheBundledPack() async throws {
        guard let url = Bundle.main.url(forResource: ReadingLibrary.packName, withExtension: "sqlite") else {
            throw XCTSkip("The optional reading pack is not bundled.")
        }
        let library = try ReadingLibrary(url: url)
        guard try await library.summary(uid: "akarui:hiragana-013") != nil else {
            throw XCTSkip("This checkout bundles the older reading pack without translations.")
        }
        let document = try await library.document(uid: "akarui:hiragana-011")
        let pieces = document.paragraphs.flatMap(\.pieces)
        XCTAssertTrue(pieces.contains { $0.text == "たまご" })
        let requests = pieces.filter { $0.text == "ください" }
        XCTAssertEqual(requests.count, 2)
        for request in requests {
            XCTAssertEqual(request.pronunciation, "ください")
            XCTAssertEqual(request.form?.romaji, "kudasai")
            XCTAssertEqual(request.form?.meaning, "please give me …")
            let id = try XCTUnwrap(request.vocabularyId)
            let entry = try await library.vocabulary(id: id)
            XCTAssertEqual(entry?.lemma, "くださる")
        }
        let amount = try XCTUnwrap(pieces.first { $0.text == "さんびゃくえん" })
        XCTAssertEqual(amount.form?.romaji, "sanbyaku en")
        XCTAssertEqual(amount.form?.meaning, "300 yen")
        XCTAssertEqual(document.passages.translation(amount.range), "300 yen")
        let request = try XCTUnwrap(requests.last)
        let milk = try XCTUnwrap(pieces.first { $0.text == "ぎゅうにゅう" })
        XCTAssertEqual(document.passages.translation(document.passages.select(milk).through(request).range), "Some milk too, please.")
        XCTAssertEqual(document.passages.translation(document.passages.select(request).range), "And some milk too, please.”")
    }
}
