import XCTest
@testable import Akarui_macOS

/// The parts of the Apple app that read what the engine sends, checked with the engine's own shapes.
final class ProtocolTests: XCTestCase {
    func testMissingFieldsTakeTheirDefaults() throws {
        let json = #"{"kind":"on","label":"On","stem":"ジ","spoken":"じ"}"#
        let reading = try JSONDecoder().decode(ReadingPresentation.self, from: Data(json.utf8))

        XCTAssertEqual(reading.okurigana, "")
        XCTAssertEqual(reading.romaji, "")
        XCTAssertFalse(reading.isRare)
    }

    func testQuestionsAreToldApartByKind() throws {
        let json = #"""
        {"kind":"choice","symbol":"字","skill":"meaning","instruction":"What does it mean?",
         "prompt":{"kind":"card","symbol":"字"},
         "options":[{"value":"a","label":"character"},{"value":"b","label":"tree"}],
         "solution":"a"}
        """#
        let question = try JSONDecoder().decode(Question.self, from: Data(json.utf8))

        XCTAssertEqual(question.symbol, "字")

        guard case .choice(let choice) = question.kind else {
            return XCTFail("A choice question was read as another kind.")
        }

        XCTAssertEqual(choice.layout, "list")
        XCTAssertEqual(choice.options.first?.style, "text")

        guard case .card(let card) = choice.prompt else {
            return XCTFail("The card prompt was read as another kind.")
        }

        XCTAssertFalse(card.showsRows)
    }

    func testAWordToWriteIsReadWithItsParts() throws {
        let json = #"""
        {"kind":"word-drawing","symbol":"食","skill":"writing","instruction":"Write the missing word.",
         "meaning":"to eat","reading":"たべる",
         "prompt":{"kind":"text","text":"I eat bread."},
         "parts":[{"text":"食","isDrawn":true},{"text":"べる","isDrawn":false}]}
        """#
        let question = try JSONDecoder().decode(Question.self, from: Data(json.utf8))

        guard case .wordDrawing(let wordDrawing) = question.kind else {
            return XCTFail("A word to write was read as another kind.")
        }

        XCTAssertEqual(wordDrawing.reading, "たべる")
        XCTAssertEqual(wordDrawing.parts.map(\.isDrawn), [true, false])
    }

    func testAMissedAnswerIsReadWithItsCorrectAnswer() throws {
        let json = #"""
        {"score":0,"isPassed":false,"canBeOverruled":true,"explanation":"",
         "correctAnswer":{"text":"食べる","reading":"たべる","meaning":"to eat","speech":"たべる"},
         "speakNow":"たべる","soundEffect":"wrong","evaluation":{"score":0},
         "progress":{"answeredCount":1,"totalCount":20,"share":0.05,"label":"1 / 20"}}
        """#
        let feedback = try JSONDecoder().decode(Feedback.self, from: Data(json.utf8))

        XCTAssertEqual(feedback.correctAnswer.meaning, "to eat")
        XCTAssertTrue(feedback.canBeOverruled)
    }

    func testAWordWrittenByHandSaysWhetherItsReadingWasSeen() {
        let answer = Answers.wordDrawing([["drawn": true]], hasSeenReading: true)

        XCTAssertEqual(answer["drawings"]?.arrayValue.count, 1)
        XCTAssertEqual(answer["hasSeenReading"], .bool(true))
    }

    func testAnswersHaveTheShapeTheEngineExpects() throws {
        let pairing = Answers.pairing(mistakenPairIds: ["p1"])
        XCTAssertEqual(pairing["mistakenIds"]?.arrayValue, [.string("p1")])

        let noChoice = Answers.choice(nil)
        XCTAssertEqual(noChoice, .null)
    }

    func testFuriganaMarkupIsSplitIntoSegments() {
        let segments = FuriganaMarkup.parse("[{漢字|かんじ}]を書く")

        XCTAssertEqual(segments.count, 2)
        XCTAssertEqual(segments[0].text, "漢字")
        XCTAssertEqual(segments[0].reading, "かんじ")
        XCTAssertTrue(segments[0].isTarget)
        XCTAssertEqual(segments[1].text, "を書く")
        XCTAssertFalse(segments[1].isTarget)
    }

    func testKanjiVgPathDataIsReadWithRelativeCurves() {
        let path = SvgPath.parse("M10,20c0,0 10,0 20,0l0,10")
        let bounds = path.boundingRect

        XCTAssertEqual(bounds.minX, 10, accuracy: 0.001)
        XCTAssertEqual(bounds.maxX, 30, accuracy: 0.001)
        XCTAssertEqual(bounds.maxY, 30, accuracy: 0.001)
        XCTAssertEqual(SvgPath.length(of: path), 30, accuracy: 0.5)
    }

    func testColorsAreReadFromHex() {
        let withAlpha = DesignTokens.parseColor("#0a84ff80")
        let withoutAlpha = DesignTokens.parseColor("#0a84ff")

        XCTAssertNotEqual(withAlpha, withoutAlpha)
    }
}
