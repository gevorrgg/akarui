import Foundation

// The learner's settings as the engine keeps them. See engine/core/settings.ts.

struct StudySettings: Codable, Hashable, Sendable {
    let script: String
    @DefaultList<Int> var levels: [Int]
    @DefaultList<String> var kanaGroups: [String]
    let newPerDay: Int
    let questionsPerDay: Int
    let desiredRetention: Double
    let relearningMinutes: Int
    let longestIntervalDays: Int
    let questionsBeforeRetry: Int
}

struct AppearanceSettings: Codable, Hashable, Sendable {
    let colorMode: String
    let palette: String
    let characterFont: String
    let characterSize: String
    let layout: String
    let usesAnimations: Bool
}

struct SoundSettings: Codable, Hashable, Sendable {
    let playsAutomatically: Bool
    let speed: Double
    let repetitions: Int
    /// Which of the app's own voices speaks: "female" or "male".
    let voice: String
    @DefaultText var voiceName: String
    let playsEffects: Bool
}

struct CardSettings: Codable, Hashable, Sendable {
    let showsMeaning: Bool
    let showsReadings: Bool
    let showsRomaji: Bool
    let readingOrder: String
}

struct DrawingSettings: Codable, Hashable, Sendable {
    let showsGrid: Bool
    let helpsWithOrder: Bool
    let showsDirection: Bool
    let judging: String
    let strictness: String
    let canvasSize: String
    let clearsAutomatically: Bool
}

struct Settings: Codable, Hashable, Sendable {
    let study: StudySettings
    let appearance: AppearanceSettings
    let sound: SoundSettings
    let card: CardSettings
    let drawing: DrawingSettings
}

/// The settings page: the same values as raw JSON for the controls, and the sections.
struct SettingsState: Codable, Sendable {
    let values: JSONValue
    let sections: [SettingsSection]
}

struct SettingsValues: Codable, Sendable {
    let values: JSONValue
}

/// A change of appearance repaints the whole window; other settings only reach the engine.
enum AppearanceChange {
    static func isBetween(_ before: Settings?, _ after: Settings) -> Bool {
        guard let before else {
            return false
        }

        let appearanceDiffers = before.appearance != after.appearance
        let canvasSizeDiffers = before.drawing.canvasSize != after.drawing.canvasSize

        return appearanceDiffers || canvasSizeDiffers
    }
}
