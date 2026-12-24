import AVFoundation

/// Japanese pronunciation through the system's own voices (Kyoko, Otoya and the enhanced ones),
/// which speak offline. Speed and repetitions follow the settings.
///
/// The app also carries its own natural voice (RecordedSpeech): the default voice says every phrase
/// that it has recorded, and the device's voice says the rest. A device voice chosen in the settings
/// says everything.
@MainActor
final class JapaneseSpeech {
    private let synthesizer = AVSpeechSynthesizer()
    private static let pauseBetweenRepetitions: TimeInterval = 0.45

    private let recorded = RecordedSpeech()

    /// Whether the app has a natural voice of its own; it is then the default voice.
    var hasRecordedVoice: Bool { recorded != nil }

    /// Whether a Japanese voice can be used; without one, speaker buttons are not offered.
    var isAvailable: Bool { hasRecordedVoice || !japaneseVoices().isEmpty }

    /// The Japanese voices on this device, by name, for the voice setting.
    var voiceNames: [String] { japaneseVoices().map(\.name).sorted() }

    /// Listing the system's voices takes a good part of a second, and pages ask for every word
    /// they show; so the list is read once and again only when the system says voices changed
    /// (one downloaded or removed in System Settings).
    private var cachedVoices: [AVSpeechSynthesisVoice]?
    private var voicesObserver: NSObjectProtocol?

    init() {
        voicesObserver = NotificationCenter.default.addObserver(
            forName: AVSpeechSynthesizer.availableVoicesDidChangeNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            MainActor.assumeIsolated { self?.cachedVoices = nil }
        }
    }

    private func japaneseVoices() -> [AVSpeechSynthesisVoice] {
        if let cachedVoices {
            return cachedVoices
        }

        let voices = AVSpeechSynthesisVoice.speechVoices().filter { voice in voice.language.hasPrefix("ja") }
        cachedVoices = voices
        return voices
    }

    /// Says the text a number of times with a short pause between, replacing whatever was playing.
    func speak(_ text: String, speed: Double, repetitions: Int, voiceName: String) {
        let hasSomethingToSay = !text.trimmingCharacters(in: .whitespaces).isEmpty

        guard hasSomethingToSay, isAvailable else {
            return
        }

        stop()
        prepareAudioSession()

        let usesRecordedVoice = voiceName.isEmpty || chooseVoice(named: voiceName)?.name != voiceName
        if usesRecordedVoice, let recorded,
           recorded.say(text, speed: speed, repetitions: repetitions, pause: Self.pauseBetweenRepetitions) {
            return
        }

        guard !japaneseVoices().isEmpty else {
            return
        }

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

    /// On iPhone and iPad a pronunciation is asked for with a tap, so it is heard with the ring
    /// switch silent, as spoken audio, and plays over other sound (music, a podcast) without stopping it.
    private func prepareAudioSession() {
        #if os(iOS)
        let session = AVAudioSession.sharedInstance()
        try? session.setCategory(.playback, mode: .spokenAudio, options: [.mixWithOthers])
        try? session.setActive(true)
        #endif
    }

    func stop() {
        synthesizer.stopSpeaking(at: .immediate)
        recorded?.stop()
    }
}
