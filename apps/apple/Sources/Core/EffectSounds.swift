import AVFoundation

/// The two quiet sounds after an answer, made from sine tones as on every other Akarui: a rising pair
/// for a right answer, one low tone for a miss.
@MainActor
final class EffectSounds {
    private struct Tone {
        let frequency: Double
        let startSeconds: Double
        let durationSeconds: Double
    }

    private static let sampleRate = 44_100.0
    private static let volume = 0.18

    private let audioEngine = AVAudioEngine()
    private let player = AVAudioPlayerNode()
    private let format = AVAudioFormat(standardFormatWithSampleRate: sampleRate, channels: 1)!
    private lazy var correctSound = createSound([Tone(frequency: 587, startSeconds: 0, durationSeconds: 0.18), Tone(frequency: 880, startSeconds: 0.09, durationSeconds: 0.28)])
    private lazy var missedSound = createSound([Tone(frequency: 247, startSeconds: 0, durationSeconds: 0.26)])
    private var isStarted = false

    func play(_ effectName: String) {
        let sound = effectName == "correct" ? correctSound : missedSound

        guard let sound, startIfNeeded() else {
            return
        }

        player.scheduleBuffer(sound, at: nil, options: .interrupts)
        player.play()
    }

    private func startIfNeeded() -> Bool {
        if isStarted {
            return true
        }

        audioEngine.attach(player)
        audioEngine.connect(player, to: audioEngine.mainMixerNode, format: format)

        do {
            try audioEngine.start()
            isStarted = true
        } catch {
            isStarted = false
        }

        return isStarted
    }

    private func createSound(_ tones: [Tone]) -> AVAudioPCMBuffer? {
        let lengthSeconds = tones.map { $0.startSeconds + $0.durationSeconds }.max() ?? 0
        let frameCount = AVAudioFrameCount(lengthSeconds * Self.sampleRate)

        guard let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: frameCount), let samples = buffer.floatChannelData?[0] else {
            return nil
        }

        buffer.frameLength = frameCount

        for index in 0..<Int(frameCount) {
            samples[index] = 0
        }

        for tone in tones {
            addTone(tone, to: samples, frameCount: Int(frameCount))
        }

        return buffer
    }

    /// A soft tone that fades in quickly and out slowly, so it never clicks.
    private func addTone(_ tone: Tone, to samples: UnsafeMutablePointer<Float>, frameCount: Int) {
        let firstFrame = Int(tone.startSeconds * Self.sampleRate)
        let toneFrameCount = Int(tone.durationSeconds * Self.sampleRate)

        for offset in 0..<toneFrameCount {
            let index = firstFrame + offset

            if index >= frameCount {
                break
            }

            let seconds = Double(offset) / Self.sampleRate
            let fadeIn = min(1, seconds / 0.01)
            let fadeOut = 1 - Double(offset) / Double(toneFrameCount)
            let wave = sin(2 * .pi * tone.frequency * seconds)

            samples[index] += Float(wave * fadeIn * fadeOut * Self.volume)
        }
    }
}
