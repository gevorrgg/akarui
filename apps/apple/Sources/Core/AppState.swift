import Foundation
import Observation
import SwiftUI

/// Whether the app is still opening, could not open, or is ready.
enum StartupState: Equatable {
    case opening
    case failed(String)
    case ready
}

/// What every screen shares: the engine, the saved progress, the settings, speech and sync. One per
/// app. Screens ask the engine through it and observe it.
@MainActor
@Observable
final class AppState {
    private(set) var startup: StartupState = .opening
    private(set) var settings: Settings?
    private(set) var appearance: AkaruiAppearance?

    /// Goes up whenever progress changes outside a session (import, sync, erase), so pages reload.
    private(set) var progressVersion = 0

    let preferences = DevicePreferences()
    let speech = JapaneseSpeech()
    let tokens = DesignTokens.load()

    @ObservationIgnored private let effects = EffectSounds()
    @ObservationIgnored private var engineConnection: EngineConnection?
    @ObservationIgnored private var deviceColorScheme: ColorScheme = .light

    private static let textbookFontName = "KleeOne-SemiBold"

    var engine: EngineConnection {
        guard let engineConnection else {
            preconditionFailure("The engine is used before the app has started.")
        }

        return engineConnection
    }

    func start(deviceColorScheme: ColorScheme) async {
        if startup == .ready {
            return
        }

        self.deviceColorScheme = deviceColorScheme

        do {
            let database = try ProgressDatabase.openDefault()
            let connection = try await EngineConnection.start(progress: database, hasAudio: speech.isAvailable)
            engineConnection = connection

            let settingsState = try await connection.send("settings", as: SettingsValues.self)
            useSettings(try EngineCoding.decode(Settings.self, from: settingsState.values))
            startup = .ready
        } catch {
            startup = .failed(error.localizedDescription)
        }
    }

    private func useSettings(_ newSettings: Settings) {
        settings = newSettings
        appearance = createAppearance(newSettings)
    }

    private func createAppearance(_ settings: Settings) -> AkaruiAppearance {
        let appearanceSettings = settings.appearance
        let colorScheme = chooseColorScheme(appearanceSettings.colorMode)
        let isDark = colorScheme == .dark
        let usesGothicFont = appearanceSettings.characterFont == "gothic"

        return AkaruiAppearance(
            colors: tokens.colors(palette: appearanceSettings.palette, isDark: isDark),
            characterFontName: usesGothicFont ? nil : Self.textbookFontName,
            characterSize: tokens.characterSize(appearanceSettings.characterSize),
            canvasSize: tokens.canvasSize(settings.drawing.canvasSize),
            isCompact: appearanceSettings.layout == "compact",
            usesAnimations: appearanceSettings.usesAnimations,
            colorScheme: colorScheme
        )
    }

    private func chooseColorScheme(_ colorMode: String) -> ColorScheme {
        switch colorMode {
        case "dark": return .dark
        case "light": return .light
        default: return deviceColorScheme
        }
    }

    /// The system switched between light and dark.
    func useDeviceColorScheme(_ colorScheme: ColorScheme) {
        let hasChanged = deviceColorScheme != colorScheme
        deviceColorScheme = colorScheme

        guard hasChanged, let settings else {
            return
        }

        appearance = createAppearance(settings)
    }

    /// Changes one setting; the engine checks it and returns all values as they now are.
    func changeSetting(group: String, key: String, value: JSONValue) async throws -> JSONValue {
        let arguments: [String: JSONValue] = ["group": .string(group), "key": .string(key), "value": value]
        let result = try await engine.send("settings.change", arguments, as: SettingsValues.self)
        useSettings(try EngineCoding.decode(Settings.self, from: result.values))

        return result.values
    }

    /// After an import, an erase or a profile change, settings may differ and every page reloads.
    func reloadAfterProgressChange() async throws {
        let settingsState = try await engine.send("settings", as: SettingsValues.self)
        useSettings(try EngineCoding.decode(Settings.self, from: settingsState.values))
        progressVersion += 1
    }

    func home() async throws -> HomeState {
        try await engine.send("home", as: HomeState.self)
    }

    func speak(_ text: String) {
        guard let sound = settings?.sound else {
            return
        }

        speech.speak(text, speed: sound.speed, repetitions: sound.repetitions, voiceName: sound.voiceName)
    }

    func playEffect(_ effectName: String?) {
        let playsEffects = settings?.sound.playsEffects ?? false

        guard let effectName, playsEffects else {
            return
        }

        effects.play(effectName)
    }

    // Sync

    func chooseSyncFolder(_ folderUrl: URL) throws {
        preferences.syncFolderBookmark = try FolderSync.bookmark(for: folderUrl)
    }

    func forgetSyncFolder() {
        preferences.syncFolderBookmark = nil
        preferences.lastSyncedAt = nil
    }

    @discardableResult
    func syncIfConfigured() async throws -> SyncResult? {
        guard let bookmark = preferences.syncFolderBookmark else {
            return nil
        }

        let result = try await FolderSync().sync(engine: engine, bookmark: bookmark, deviceId: preferences.deviceId)
        preferences.lastSyncedAt = Date()

        if result.hasChanges {
            progressVersion += 1
        }

        return result
    }
}
