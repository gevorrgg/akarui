import SwiftUI

/// The app's own settings: how it looks and sounds, and what this version is.
/// What shapes learning (levels, cards, writing, reviews) is on the Exercises page instead; the
/// engine says which section belongs where.
struct SettingsPage: View {
    @Environment(AppState.self) private var state

    var body: some View {
        if let presentation = state.settingsPage {
            ApplicationSettings(loaded: presentation)
        }
    }
}

/// The application sections with their current values; a change shows at once.
private struct ApplicationSettings: View {
    @Environment(AppState.self) private var state
    let loaded: SettingsState
    @State private var values: JSONValue

    init(loaded: SettingsState) {
        self.loaded = loaded
        _values = State(initialValue: loaded.values)
    }

    private var sections: [SettingsSection] {
        loaded.sections.filter { section in !section.isForLearning }
    }

    var body: some View {
        #if os(macOS)
        // Laid out as System Settings: a sidebar of panes, the chosen one beside it.
        MacSettingsWindow(sections: sections, values: values, change: change)
            .onChange(of: loaded.values) { _, newValues in values = newValues }
        #else
        Form {
            EngineSettingSections(sections: sections, values: values, change: change)
            AboutSection()
        }
        .akaruiForm()
        .navigationTitle("Settings")
        .toolbarTitleDisplayMode(.inline)
        .onChange(of: loaded.values) { _, newValues in values = newValues }
        #endif
    }

    private func change(_ setting: SettingDescription, to value: JSONValue) {
        Task {
            let newValues = await state.attempt("Changing “\(setting.title)”") {
                try await state.changeSetting(group: setting.group, key: setting.key, value: value)
            }

            if let newValues {
                values = newValues
            }
        }
    }
}

/// Credit for the recordings distributed with the app.
let naturalVoiceCredit = "Natural voices: VOICEVOX:四国めたん and VOICEVOX:青山龍星, with pitch accents from Kanjium (CC BY-SA 4.0)."

/// The version, as support and bug reports need it. On the Mac this is the About window instead, and
/// the voice is credited in the Sound pane.
private struct AboutSection: View {
    @Environment(AppState.self) private var state

    var body: some View {
        FormSection(title: "About", footer: state.speech.hasRecordedVoice ? naturalVoiceCredit : "Pronunciation uses the Japanese voices on this device.") {
            LabeledContent("Version", value: Self.version)
        }
    }

    private static var version: String {
        let info = Bundle.main.infoDictionary ?? [:]
        let shortVersion = info["CFBundleShortVersionString"] as? String ?? "?"
        let build = info["CFBundleVersion"] as? String ?? "?"

        return "\(shortVersion) (\(build))"
    }
}
