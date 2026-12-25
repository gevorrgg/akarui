import AVFoundation

/// The engine names a word it wants said by its reading and its spelling, "かみ|神", because words read
/// alike may differ in pitch (engine/core/speech.ts).
enum SpeechName {
    private static let spellingMark: Character = "|"

    /// What a voice of the device is given to read: "かみ".
    static func reading(of speech: String) -> String {
        String(speech.prefix { character in character != spellingMark })
    }
}

/// The speech pack (npm run speech): every kana, reading and word the app says, recorded in advance
/// with a natural neural voice and shipped with the app, so that it speaks well from the first launch
/// with nothing to download. Each phrase is a clip of one long recording, found by its exact text;
/// phrases that are not in the pack (sentences, reading texts) are left to the device's voice.
@MainActor
final class RecordedSpeech {
    private struct Index: Decodable {
        let sampleRate: Double
        let clips: [String: [Int64]]
    }

    private let recording: AVAudioFile
    private let clips: [String: (start: AVAudioFramePosition, length: AVAudioFrameCount)]
    private let engine = AVAudioEngine()
    private let player = AVAudioPlayerNode()
    /// Changes the speed without changing the pitch, as the device's voice does.
    private let speedChange = AVAudioUnitTimePitch()

    /// Nil when the pack is not in the app (a build without npm run speech).
    init?(voice: String, bundle: Bundle = .main) {
        guard let recordingURL = bundle.url(forResource: "akarui-speech-\(voice)", withExtension: "caf", subdirectory: "speech"),
              let indexURL = bundle.url(forResource: "akarui-speech-\(voice)-index", withExtension: "json", subdirectory: "speech"),
              let recording = try? AVAudioFile(forReading: recordingURL),
              let indexData = try? Data(contentsOf: indexURL),
              let index = try? JSONDecoder().decode(Index.self, from: indexData) else {
            return nil
        }

        // The index counts samples at the rate the clips were made at; the file may decode at another.
        let scale = recording.processingFormat.sampleRate / index.sampleRate
        var clips: [String: (start: AVAudioFramePosition, length: AVAudioFrameCount)] = [:]
        clips.reserveCapacity(index.clips.count)
        for (phrase, place) in index.clips where place.count == 2 {
            clips[phrase] = (AVAudioFramePosition(Double(place[0]) * scale), AVAudioFrameCount(Double(place[1]) * scale))
        }

        self.recording = recording
        self.clips = clips

        engine.attach(player)
        engine.attach(speedChange)
        engine.connect(player, to: speedChange, format: recording.processingFormat)
        engine.connect(speedChange, to: engine.mainMixerNode, format: recording.processingFormat)
    }

    func canSay(_ speech: String) -> Bool {
        findClip(speech) != nil
    }

    /// The recording of this very word where it has one of its own, else the one of its reading.
    private func findClip(_ speech: String) -> (start: AVAudioFramePosition, length: AVAudioFrameCount)? {
        clips[speech] ?? clips[SpeechName.reading(of: speech)]
    }

    /// Plays the phrase's clip a number of times with a pause between, replacing whatever was playing.
    /// False when the phrase is not in the pack or cannot be played, for the device's voice to say it.
    func say(_ speech: String, speed: Double, repetitions: Int, pause: TimeInterval) -> Bool {
        guard let clip = findClip(speech), let sound = readClip(clip) else {
            return false
        }

        stop()

        do {
            if !engine.isRunning {
                try engine.start()
            }
        } catch {
            return false
        }

        speedChange.rate = Float(min(4, max(0.25, speed)))

        let repetitionCount = max(1, repetitions)
        let silence = makeSilence(seconds: pause)
        for repetition in 0..<repetitionCount {
            player.scheduleBuffer(sound)
            let isLast = repetition == repetitionCount - 1
            if !isLast, let silence {
                player.scheduleBuffer(silence)
            }
        }
        player.play()
        return true
    }

    func stop() {
        player.stop()
    }

    private func readClip(_ clip: (start: AVAudioFramePosition, length: AVAudioFrameCount)) -> AVAudioPCMBuffer? {
        guard let buffer = AVAudioPCMBuffer(pcmFormat: recording.processingFormat, frameCapacity: clip.length) else {
            return nil
        }

        do {
            recording.framePosition = clip.start
            try recording.read(into: buffer, frameCount: clip.length)
        } catch {
            return nil
        }

        return buffer.frameLength > 0 ? buffer : nil
    }

    private func makeSilence(seconds: TimeInterval) -> AVAudioPCMBuffer? {
        let frames = AVAudioFrameCount(seconds * recording.processingFormat.sampleRate)
        guard frames > 0, let buffer = AVAudioPCMBuffer(pcmFormat: recording.processingFormat, frameCapacity: frames) else {
            return nil
        }

        buffer.frameLength = frames
        for channel in 0..<Int(recording.processingFormat.channelCount) {
            buffer.floatChannelData?[channel].update(repeating: 0, count: Int(frames))
        }
        return buffer
    }
}
