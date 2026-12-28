import AVFoundation
import XCTest
@testable import Akarui_iOS

/// Hosted by the iPhone/iPad app so these checks read the resources the learner actually gets.
@MainActor
final class MobileSpeechTests: XCTestCase {
    func testFastReplacementKeepsTheChosenRecordingForStarterWords() async throws {
        let speech = JapaneseSpeech()
        try XCTSkipIf(!speech.hasRecordedVoice && ProcessInfo.processInfo.environment["AKARUI_EXPECT_VOICES"] != "1",
                      "Install the optional speech packs to test output selection.")
        defer { speech.stop() }
        for name in ["female", "male"] {
            for key in ["ア", "キャ", "アイウエア", "エア", "こんにちは", "にほん", "にっぽん", "おとな"] {
                let started = XCTestExpectation(description: "Only the new recording starts")
                started.assertForOverFulfill = true
                speech.onPlayback = { phrase, voice, isRecording in
                    XCTAssertEqual(phrase, key)
                    XCTAssertEqual(voice, name)
                    XCTAssertTrue(isRecording)
                    started.fulfill()
                }
                speech.speak("ねこ", speed: 1, repetitions: 2, voiceName: name == "female" ? "male" : "female")
                speech.speak(key, speed: 1, repetitions: 1, voiceName: name)
                let result = await XCTWaiter.fulfillment(of: [started], timeout: 8)
                XCTAssertEqual(result, .completed)
            }
        }
    }

    func testBothRecordingsPlayThroughTheDeviceOutput() async throws {
        let voices = RecordedSpeech.voicesInBundle()
        try XCTSkipIf(voices.isEmpty && ProcessInfo.processInfo.environment["AKARUI_EXPECT_VOICES"] != "1",
                      "Optional speech pack not installed. Run npm run packs to exercise recorded audio.")
        XCTAssertEqual(voices, ["female", "male"])
        let session = AVAudioSession.sharedInstance()
        try session.setCategory(.playback, mode: .spokenAudio, options: [.mixWithOthers])
        try session.setActive(true)

        for name in voices {
            let recording = try XCTUnwrap(RecordedSpeech(voice: name))
            defer { recording.stop() }
            XCTAssertTrue(recording.canSay("あ"))
            XCTAssertFalse(recording.say("今日はいい天気です。", speed: 1, repetitions: 1, pause: 0))
            let played = XCTestExpectation(description: "The \(name) clip reached the output")
            let started = recording.say("うつくしい", speed: 1, repetitions: 1, pause: 0) { event in
                if event == .dataPlayedBack { played.fulfill() }
            }
            XCTAssertTrue(started)
            let result = await XCTWaiter.fulfillment(of: [played], timeout: 10)
            XCTAssertEqual(result, .completed)
        }
    }

    func testMissingPhraseAndExplicitDeviceVoiceUseJapaneseSpeech() async throws {
        let synthesizer = AVSpeechSynthesizer()
        let speech = JapaneseSpeech(synthesizer: synthesizer)
        guard let deviceName = speech.voiceNames.first else {
            throw XCTSkip("This device has no Japanese system voice installed.")
        }
        for (voice, phrase) in [("female", "今日はいい天気です。"), (deviceName, "あ")] {
            let observer = JapaneseUtteranceObserver(expectedText: phrase)
            synthesizer.delegate = observer
            defer { speech.stop() }
            speech.speak(phrase, speed: 1, repetitions: 1, voiceName: voice)
            let result = await XCTWaiter.fulfillment(of: [observer.started], timeout: 12)
            XCTAssertEqual(result, .completed)
            withExtendedLifetime(observer) {}
        }
    }
}

/// Confirm that the real synthesizer received Japanese, not just that a recording was missing.
private final class JapaneseUtteranceObserver: NSObject, AVSpeechSynthesizerDelegate {
    let started = XCTestExpectation(description: "Japanese device speech started")
    let expectedText: String

    init(expectedText: String) {
        self.expectedText = expectedText
    }

    func speechSynthesizer(_ synthesizer: AVSpeechSynthesizer, didStart utterance: AVSpeechUtterance) {
        XCTAssertEqual(utterance.speechString, expectedText)
        XCTAssertEqual(utterance.voice?.language.hasPrefix("ja"), true)
        started.fulfill()
    }
}
