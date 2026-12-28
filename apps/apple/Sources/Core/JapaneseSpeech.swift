import AVFoundation

/// Japanese pronunciation through the system's own voices (Kyoko, Otoya and the enhanced ones),
/// which speak offline. Speed and repetitions follow the settings.
///
/// The app also carries its own natural voices (RecordedSpeech), female and male: the chosen one says
/// every phrase that it has recorded, and the device's voice says the rest. A device voice chosen in
/// the settings says everything.
@MainActor
final class JapaneseSpeech {
    private let synthesizer: AVSpeechSynthesizer
    #if os(iOS)
    private var pendingPronunciation: Task<Void, Never>?
    private static let audioQueue = DispatchQueue(label: "app.akarui.speech.activation", qos: .userInitiated)
    #endif
    private static let pauseBetweenRepetitions: TimeInterval = 0.45

    /// The natural voices in this build, by their value in the settings, sorted.
    let recordedVoiceNames = RecordedSpeech.voicesInBundle()

    /// Each recorded voice is opened the first time it speaks, so that only the one in use is in memory.
    private var openedRecordedVoices: [String: RecordedSpeech] = [:]
    private var playingRecordedVoice: RecordedSpeech?

    /// Whether the app has a natural voice of its own; one is then the default voice.
    var hasRecordedVoice: Bool { !recordedVoiceNames.isEmpty }

    /// Whether a Japanese voice can be used; without one, speaker buttons are not offered.
    var isAvailable: Bool { hasRecordedVoice || !japaneseVoices().isEmpty }

    /// The Japanese voices on this device, by name, for the voice setting.
    var voiceNames: [String] { japaneseVoices().map(\.name).sorted() }

    /// Listing the system's voices takes a good part of a second, and pages ask for every word
    /// they show; so the list is read once and again only when the system says voices changed
    /// (one downloaded or removed in System Settings).
    private var cachedVoices: [AVSpeechSynthesisVoice]?
    private var voicesObserver: NSObjectProtocol?

    init(synthesizer: AVSpeechSynthesizer = AVSpeechSynthesizer()) {
        self.synthesizer = synthesizer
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
        #if os(iOS)
        // Audio activation can wait for the system's audio server. Do not hold
        // up a tap, the next card or a drawing while the route is being prepared.
        pendingPronunciation = Task { [weak self] in
            guard !Task.isCancelled else { return }
            await Self.prepareAudioSession()
            guard !Task.isCancelled else { return }
            self?.play(text, speed: speed, repetitions: repetitions, voiceName: voiceName)
        }
        #else
        play(text, speed: speed, repetitions: repetitions, voiceName: voiceName)
        #endif
    }

    private func play(_ text: String, speed: Double, repetitions: Int, voiceName: String) {
        if let recorded = recordedVoice(for: voiceName),
           recorded.say(text, speed: speed, repetitions: repetitions, pause: Self.pauseBetweenRepetitions) {
            playingRecordedVoice = recorded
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

    /// The recorded voice of that name, or another one when this build does not have it.
    private func recordedVoice(for voiceName: String) -> RecordedSpeech? {
        // Do not enumerate installed system voices on the first tap for a bundled voice.
        let hasChosenVoice = recordedVoiceNames.contains(voiceName)
        if !hasChosenVoice, japaneseVoices().contains(where: { $0.name == voiceName }) {
            return nil
        }
        guard let name = hasChosenVoice ? voiceName : recordedVoiceNames.first else {
            return nil
        }

        if let opened = openedRecordedVoices[name] {
            return opened
        }

        let opened = RecordedSpeech(voice: name)
        openedRecordedVoices[name] = opened
        return opened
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

    #if os(iOS)
    /// Spoken audio remains audible in silent mode without interrupting other apps.
    /// Serialise category and activation changes across consecutive taps, including
    /// on iOS versions without the asynchronous AVAudioSession activation API.
    private static func prepareAudioSession() async {
        await withCheckedContinuation { continuation in
            audioQueue.async {
                let session = AVAudioSession.sharedInstance()
                try? session.setCategory(.playback, mode: .spokenAudio, options: [.mixWithOthers])
                try? session.setActive(true)
                continuation.resume()
            }
        }
    }
    #endif

    func stop() {
        #if os(iOS)
        pendingPronunciation?.cancel()
        pendingPronunciation = nil
        #endif
        synthesizer.stopSpeaking(at: .immediate)
        playingRecordedVoice?.stop()
    }
}
