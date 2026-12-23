import AVFoundation

/// Japanese pronunciation through the system's own voices (Kyoko, Otoya and the enhanced ones),
/// which speak offline. Speed and repetitions follow the settings.
@MainActor
final class JapaneseSpeech {
    private let synthesizer = AVSpeechSynthesizer()
    private static let pauseBetweenRepetitions: TimeInterval = 0.45

    /// Whether a Japanese voice can be used; without one, speaker buttons are not offered.
    var isAvailable: Bool { !japaneseVoices().isEmpty }

    /// The Japanese voices on this device, by name, for the voice setting.
    var voiceNames: [String] { japaneseVoices().map(\.name).sorted() }

    private func japaneseVoices() -> [AVSpeechSynthesisVoice] {
        AVSpeechSynthesisVoice.speechVoices().filter { voice in voice.language.hasPrefix("ja") }
    }

    /// Says the text a number of times with a short pause between, replacing whatever was playing.
    func speak(_ text: String, speed: Double, repetitions: Int, voiceName: String) {
        let hasSomethingToSay = !text.trimmingCharacters(in: .whitespaces).isEmpty

        guard hasSomethingToSay, isAvailable else {
            return
        }

        stop()

        let voice = chooseVoice(named: voiceName)
        let repetitionCount = max(1, repetitions)

        for repetition in 0..<repetitionCount {
            let utterance = AVSpeechUtterance(string: text)
            utterance.voice = voice
            utterance.rate = Self.systemRate(for: speed)

            let isLast = repetition == repetitionCount - 1
            utterance.postUtteranceDelay = isLast ? 0 : Self.pauseBetweenRepetitions

            synthesizer.speak(utterance)
        }
    }

    private func chooseVoice(named voiceName: String) -> AVSpeechSynthesisVoice? {
        let voices = japaneseVoices()
        let chosenVoice = voices.first { voice in voice.name == voiceName }
        let bestQualityVoice = voices.max { first, second in first.quality.rawValue < second.quality.rawValue }

        return chosenVoice ?? bestQualityVoice ?? AVSpeechSynthesisVoice(language: "ja-JP")
    }

    /// The settings speak of 1.0 as normal speed; the system's normal rate is its default.
    private static func systemRate(for speed: Double) -> Float {
        let normalRate = Double(AVSpeechUtteranceDefaultSpeechRate)
        let requestedRate = normalRate * speed
        let allowedRate = min(Double(AVSpeechUtteranceMaximumSpeechRate), max(Double(AVSpeechUtteranceMinimumSpeechRate), requestedRate))

        return Float(allowedRate)
    }

    func stop() {
        synthesizer.stopSpeaking(at: .immediate)
    }
}
