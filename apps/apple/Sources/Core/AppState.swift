import Foundation
import Observation
import SwiftUI

/// Whether the app is still opening, could not open, or is ready.
enum StartupState: Equatable {
    case opening
    case failed(String)
    case ready
}

/// A failure the learner should know about: what they were doing, and what went wrong.
struct AppProblem: Identifiable, Equatable {
    let id = UUID()
    let action: String
    let reason: String
}

/// What every screen shares: the engine, the saved progress, the settings, speech and sync. One per
/// app. Screens ask the engine through it and observe it.
@MainActor
@Observable
final class AppState {
    private(set) var startup: StartupState = .opening
    private(set) var settings: Settings?
    private(set) var settingsPage: SettingsState?
    private(set) var appearance: AkaruiAppearance?
    private(set) var identity: LearnerIdentity?
    @ObservationIgnored private var identityRequest = 0

    /// Cards starts on the study script. Lessons owns an independent browsing location.
    var libraryScript = "kanji"

    /// Goes up whenever progress has changed (a session, an import, sync, an erase), so pages reload.
    private(set) var progressVersion = 0
    @ObservationIgnored private var dashboardDay = Calendar.current.startOfDay(for: Date())

    /// A suspended window may miss midnight. Expire both Learn and My Path on return.
    func refreshStudyDay() {
        let today = Calendar.current.startOfDay(for: Date())
        guard today != dashboardDay else { return }
        dashboardDay = today
        engine.libraryPages.invalidateAll()
        progressVersion += 1
    }
    /// Word details can add to a lesson without going through the library view.
    var wordLessonsVersion = 0
    /// Counts changes of session types, so that Learn and Exercises show the one in use.
    private(set) var sessionTypesVersion = 0

    /// The failure being shown, if any. Nothing the learner asked for fails silently.
    var problem: AppProblem?

    /// Why the last automatic sync failed; shown with the sync settings rather than interrupting.
    private(set) var syncProblem: String?

    let marks = CardMarkStore()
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

    func start(deviceColorScheme: ColorScheme, initialPage: AppPage = .learn) async {
        if startup == .ready {
            return
        }

        self.deviceColorScheme = deviceColorScheme

        do {
            let database = try ProgressDatabase.openDefault()
            let connection = try await EngineConnection.start(
                progress: database, hasAudio: speech.isAvailable, widgetPublisher: .forApplication()
            )
            engineConnection = connection
            #if DEBUG
            try await SampleProgressForScreenshots.restoreIfAsked(into: connection)
            #endif

            try await refreshIdentity()
            let presentation = try await connection.send("settings", as: SettingsState.self)
            try applySettings(presentation)
            #if os(iOS)
            try await prepareFirstPage(initialPage)
            #endif
            startup = .ready
        } catch {
            startup = .failed(error.localizedDescription)
        }
    }

    /// Keep the schema that arrived at launch. Values are replaced atomically on a
    /// confirmed write, import, sync or course update, without reloading on a tab visit.
    private func applySettings(_ presentation: SettingsState) throws {
        let newSettings = try EngineCoding.decode(Settings.self, from: presentation.values)
        settingsPage = presentation
        if settings?.study.script != newSettings.study.script {
            libraryScript = newSettings.study.script
        }
        #if os(iOS)
        if preferences.launchColorMode != newSettings.appearance.colorMode {
            preferences.launchColorMode = newSettings.appearance.colorMode
        }
        #endif
        settings = newSettings
        show(createAppearance(newSettings))
    }

    /// A new look fades in over the whole window on the Mac; other changes (sizes, spacing) apply
    /// as they are.
    private func show(_ newAppearance: AkaruiAppearance) {
        guard newAppearance != appearance else {
            return
        }

        #if os(macOS)
        if let appearance, appearance.colors != newAppearance.colors || appearance.colorScheme != newAppearance.colorScheme,
           appearance.usesAnimations && newAppearance.usesAnimations {
            // The colours change at once under the cover, which fades instead of them.
            ThemeCrossfade.changeTheme(wasDark: appearance.colorScheme == .dark, isDark: newAppearance.colorScheme == .dark) {
                var transaction = Transaction()
                transaction.disablesAnimations = true
                withTransaction(transaction) { self.appearance = newAppearance }
            }
            return
        }
        #endif

        appearance = newAppearance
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

        show(createAppearance(settings))
    }

    /// Changes one setting; the engine checks it and returns all values as they now are.
    func changeSetting(group: String, key: String, value: JSONValue) async throws -> JSONValue {
        let arguments: [String: JSONValue] = ["group": .string(group), "key": .string(key), "value": value]
        let result = try await engine.send("settings.change", arguments, as: SettingsValues.self)
        if let settingsPage { try applySettings(SettingsState(values: result.values, sections: settingsPage.sections)) }

        return result.values
    }

    /// After a session type was changed, chosen, copied or deleted.
    func sessionTypesChanged() {
        sessionTypesVersion += 1
    }

    /// Sessions, marks and sync can finish an alphabet. Read the new plan before refreshing pages.
    func reloadAfterProgressChange() async throws {
        let presentation = try await engine.send("settings", as: SettingsState.self)
        try applySettings(presentation)
        progressVersion += 1
    }

    /// Loading a profile or changing its name never increments the learning revision.
    func refreshIdentity() async throws {
        identityRequest += 1
        let request = identityRequest
        let refreshed = try await LearnerIdentity.load(from: engine)
        if identityRequest == request { identity = refreshed }
    }

    func saveIdentity(_ draft: LearnerIdentity, replacing original: LearnerIdentity) async throws {
        let changes = draft.changes(from: original)
        guard !changes.isEmpty else { return }
        identityRequest += 1
        let request = identityRequest
        let saved = try await draft.saving(in: engine, changes: changes)
        if identityRequest == request { identity = saved }
    }

    // Failures

    /// Runs something the learner asked for; if it fails, says so instead of silently doing nothing.
    @discardableResult
    func attempt<Value>(_ action: String, _ work: () async throws -> Value) async -> Value? {
        do {
            return try await work()
        } catch is CancellationError {
            return nil
        } catch {
            report(error, while: action)
            return nil
        }
    }

    func report(_ error: Error, while action: String) {
        problem = AppProblem(action: action, reason: error.localizedDescription)
    }

    func home() async throws -> HomeState {
        try await engine.home()
    }

    func speak(_ text: String) {
        guard let sound = settings?.sound else {
            return
        }

        speech.speak(text, speed: sound.speed, repetitions: sound.repetitions, voiceName: sound.voiceName)
    }

    /// Plays Japanese text for a speaker button; nil when the device has no Japanese voice, and the
    /// button is then not offered.
    var speakIfAvailable: ((String) -> Void)? {
        guard speech.isAvailable else {
            return nil
        }

        return { text in self.speak(text) }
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
        syncProblem = nil
    }

    /// Syncs on opening and on leaving the app. A failure is kept for the sync settings to show,
    /// as it is not something the learner did just now.
    func syncInBackground() async {
        do {
            try await syncIfConfigured()
            syncProblem = nil
        } catch {
            syncProblem = error.localizedDescription
        }
    }

    @discardableResult
    func syncIfConfigured() async throws -> SyncResult? {
        guard let bookmark = preferences.syncFolderBookmark else {
            return nil
        }

        await marks.finishWriting()
        let result = try await FolderSync().sync(engine: engine, bookmark: bookmark, deviceId: preferences.deviceId) {
            await self.marks.invalidate()
            try await self.refreshIdentity()
            try await self.reloadAfterProgressChange()
        }
        preferences.lastSyncedAt = Date()

        return result
    }
}
