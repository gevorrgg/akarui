import SwiftUI

// Native form rows for the settings the engine describes (spec/ENGINE-PROTOCOL.md, `settings`).
// The app's settings and the Exercises page both draw them, each with the sections of its scope.

/// A grouped form in the learner's palette: the page colour behind it, the surface colour for rows.
struct AkaruiFormStyle: ViewModifier {
    @Environment(\.akarui) private var akarui
    @Environment(\.formUsesSystemColors) private var usesSystemColors

    func body(content: Content) -> some View {
        if usesSystemColors {
            content.formStyle(.grouped)
        } else {
            content
                .formStyle(.grouped)
                .scrollContentBackground(.hidden)
                .background(akarui.colors.page)
        }
    }
}

extension EnvironmentValues {
    /// On in the Mac Settings window, which looks like System Settings: system backgrounds, not the
    /// palette's page and surface colours.
    @Entry var formUsesSystemColors = false
}

extension View {
    func akaruiForm() -> some View {
        modifier(AkaruiFormStyle())
    }
}

/// A form section whose rows have the palette's surface colour, with an optional explanation under it.
struct FormSection<Content: View>: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.formUsesSystemColors) private var usesSystemColors
    let title: String
    var footer = ""
    @ViewBuilder let content: () -> Content

    var body: some View {
        Section {
            content()
                .listRowBackground(usesSystemColors ? nil : akarui.colors.surface)
        } header: {
            if !title.isEmpty {
                Text(title)
            }
        } footer: {
            if !footer.isEmpty {
                Text(footer)
            }
        }
    }
}

/// A row's title, with what it does in smaller text under it.
struct RowLabel: View {
    let title: String
    var detail = ""
    var detailLineLimit: Int? = nil
    var spacing: CGFloat = 2

    var body: some View {
        VStack(alignment: .leading, spacing: spacing) {
            Text(title)

            if !detail.isEmpty {
                Text(detail)
                    .lineLimit(detailLineLimit)
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
    }
}

/// The sections of one scope, each setting with the control its description asks for.
struct EngineSettingSections: View {
    let sections: [SettingsSection]
    let values: JSONValue
    /// Off where the section's title is already shown, as by the tab of a Mac settings pane.
    var showsTitles = true
    /// A note on what these settings apply to, under the first section.
    var firstFooter = ""
    /// Only the settings that match this search, if there is one.
    var query = ""
    let change: (SettingDescription, JSONValue) -> Void

    var body: some View {
        ForEach(sections) { section in
            let isFirst = section.id == sections.first?.id
            let footer = [section.explanation, isFirst ? firstFooter : ""].filter { !$0.isEmpty }.joined(separator: " ")
            let settings = section.settings.filter { setting in setting.matches(query) }

            if !settings.isEmpty {
                FormSection(title: showsTitles ? section.title : "", footer: query.isEmpty ? footer : "") {
                    ForEach(settings) { setting in
                        SettingFormRow(setting: setting, value: values[setting.group]?[setting.key] ?? .null) { newValue in
                            change(setting, newValue)
                        }
                    }
                }
            }
        }
    }
}

extension SettingDescription {
    /// Whether a search finds this setting: by its name, what it does, or one of its choices.
    func matches(_ query: String) -> Bool {
        let query = query.trimmingCharacters(in: .whitespaces)

        guard !query.isEmpty else {
            return true
        }

        let words = [title, description] + (control.choices ?? []).map(\.label)
        return words.contains { word in word.localizedStandardContains(query) }
    }
}

/// One setting as a native form row. Each control changes the setting at once; nothing is decorative.
struct SettingFormRow: View {
    let setting: SettingDescription
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        control.accessibilityIdentifier("setting.\(setting.group).\(setting.key)")
    }

    @ViewBuilder private var control: some View {
        let label = RowLabel(title: setting.title, detail: setting.description)

        switch setting.control.type {
        case "toggle":
            Toggle(isOn: Binding(get: { value.boolValue }, set: { change(.bool($0)) })) { label }
                .akaruiSwitch()
        case "choice":
            ChoicePicker(choices: setting.control.choices ?? [], value: value, change: change) { label }
        case "voice":
            VoiceChoice(recordedVoices: setting.control.choices ?? [], value: value, change: change) { label }
        case "slider":
            #if os(macOS)
            // As in System Settings: the slider at the end of its row.
            LabeledContent {
                SliderControl(control: setting.control, value: value, change: change)
                    .frame(width: 240)
            } label: {
                label
            }
            #else
            VStack(alignment: .leading, spacing: 6) {
                label
                SliderControl(control: setting.control, value: value, change: change)
            }
            #endif
        case "multiple-choice":
            VStack(alignment: .leading, spacing: 8) {
                label
                ChipChoices(
                    choices: setting.control.choices ?? [],
                    chosen: value.arrayValue,
                    mustKeepOne: setting.control.atLeastOne ?? false,
                    change: { change(.array($0)) }
                )
            }
        case "palette":
            #if os(macOS)
            // As the accent colours of System Settings: the label, then one row of swatches.
            LabeledContent {
                PaletteChoice(choices: setting.control.choices ?? [], value: value, change: change)
            } label: {
                label
            }
            #else
            VStack(alignment: .leading, spacing: 8) {
                label
                PaletteChoice(choices: setting.control.choices ?? [], value: value, change: change)
            }
            #endif
        default:
            LabeledContent(setting.title, value: "Needs a newer version of Akarui")
        }
    }
}

extension View {
    /// A switch in the palette's strong accent; on the Mac the small size System Settings uses.
    func akaruiSwitch() -> some View {
        modifier(AkaruiSwitch())
    }
}

private struct AkaruiSwitch: ViewModifier {
    @Environment(\.akarui) private var akarui

    func body(content: Content) -> some View {
        content
            .toggleStyle(.switch)
            .tint(akarui.colors.switchTrack)
            #if os(macOS)
            .controlSize(.small)
            #endif
    }
}

/// A pop-up menu of the choices, in the native style of each platform.
struct ChoicePicker<Label: View>: View {
    let choices: [Choice]
    let value: JSONValue
    let change: (JSONValue) -> Void
    @ViewBuilder let label: () -> Label

    var body: some View {
        Picker(selection: Binding(get: { value.text }, set: choose)) {
            ForEach(choices, id: \.valueText) { choice in
                Text(choice.label).tag(choice.valueText)
            }
        } label: {
            label()
        }
        .pickerStyle(.menu)
    }

    private func choose(_ valueText: String) {
        if let chosen = choices.first(where: { choice in choice.valueText == valueText }) {
            change(chosen.value)
        }
    }
}

/// Toggled chips, for choosing several (levels, kana groups, skills). Where one must stay chosen, the
/// last chosen one cannot be turned off.
struct ChipChoices: View {
    @Environment(\.akarui) private var akarui
    let choices: [Choice]
    let chosen: [JSONValue]
    let mustKeepOne: Bool
    let change: ([JSONValue]) -> Void

    var body: some View {
        let chosenSet = Set(chosen)

        WrappingRow(spacing: 8, lineSpacing: 8, isLeading: true) {
            ForEach(choices, id: \.valueText) { choice in
                let isChosen = chosenSet.contains(choice.value)
                let mustStay = mustKeepOne && isChosen && chosenSet.count == 1

                Button {
                    toggle(choice, isChosen: isChosen, chosen: chosenSet)
                } label: {
                    // Not a Label: in a list row it takes the list's icon layout and loses its title.
                    HStack(spacing: 5) {
                        Image(systemName: isChosen ? "checkmark" : "plus")
                            .imageScale(.small)
                            .accessibilityHidden(true)
                        Text(choice.label)
                    }
                    .font(.subheadline.weight(isChosen ? .semibold : .regular))
                    .fixedSize()
                        .foregroundStyle(isChosen ? akarui.colors.accent : akarui.colors.muted)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 7)
                        .hoverHighlight(radius: Radius.control, isChosen: isChosen)
                }
                .buttonStyle(.plain)
                .disabled(mustStay)
                .accessibilityAddTraits(isChosen ? .isSelected : [])
                .accessibilityHint(mustStay ? "At least one stays chosen" : "")
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func toggle(_ choice: Choice, isChosen: Bool, chosen: Set<JSONValue>) {
        let newChoices = choices.filter { other in
            other.value == choice.value ? !isChosen : chosen.contains(other.value)
        }

        change(newChoices.map(\.value))
    }
}

/// Reset only this slider. Its recommended value comes from the unedited engine preset.
struct RecommendedValue: View {
    let value: String
    let reset: () -> Void

    var body: some View {
        HStack {
            Text("Recommended: \(value)")
            Button("Reset", action: reset).buttonStyle(.borderless)
                .accessibilityLabel("Reset to \(value)")
        }
            .font(.footnote)
            .foregroundStyle(.secondary)
            .monospacedDigit()
            .fixedSize(horizontal: false, vertical: true)
    }
}

/// A slider that changes the setting when it is let go, with the value beside it.
struct SliderControl: View {
    let control: SettingControl
    let value: JSONValue
    let change: (JSONValue) -> Void
    @State private var shownValue: Double?

    var body: some View {
        let minimum = control.minimum ?? 0
        let maximum = control.maximum ?? 100
        let step = control.step ?? 1
        let current = shownValue ?? value.numberValue

        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 12) {
                Slider(value: Binding(get: { current }, set: { shownValue = $0 }), in: minimum...maximum, step: step) { isEditing in
                    if !isEditing {
                        finish(step: step)
                    }
                }
                .accessibilityValue(Self.format(current, as: control.format))

                Text(Self.format(current, as: control.format))
                    .monospacedDigit()
                    .frame(minWidth: 48, alignment: .trailing)
                    .accessibilityHidden(true)
            }

            if let recommended = control.recommended {
                RecommendedValue(value: Self.format(recommended, as: control.format)) {
                    shownValue = nil
                    change(.number(recommended))
                }
            }
        }
    }

    private func finish(step: Double) {
        guard let shownValue else {
            return
        }

        change(step >= 1 ? JSONValue(Int(shownValue.rounded())) : .number(shownValue))
        self.shownValue = nil
    }

    static func format(_ value: Double, as format: String?) -> String {
        switch format {
        case "percent": return "\(Int((value * 100).rounded()))%"
        case "speed": return String(format: "%.1f×", value)
        default: return String(Int(value.rounded()))
        }
    }
}

/// The app's own natural voices that this build has (female and male, as the engine names them), then
/// the device's Japanese voices. Without any voice, where to add one.
struct VoiceChoice<Label: View>: View {
    @Environment(AppState.self) private var state
    /// The recorded voices the engine offers; only those in this build are shown.
    let recordedVoices: [Choice]
    let value: JSONValue
    let change: (JSONValue) -> Void
    @ViewBuilder let label: () -> Label

    private var recordedVoicesInThisBuild: [Choice] {
        recordedVoices.filter { voice in state.speech.recordedVoiceNames.contains(voice.valueText) }
    }

    /// A restored recording name or a voice removed by the OS may not be in this picker.
    /// Show the same fallback as playback, without overwriting the saved choice.
    private var selectedVoice: String {
        if state.speech.recordedVoiceNames.contains(value.text) || state.speech.voiceNames.contains(value.text) {
            return value.text
        }
        return state.speech.recordedVoiceNames.first ?? recordedVoices.first?.valueText ?? ""
    }

    var body: some View {
        if state.speech.isAvailable {
            Picker(selection: Binding(get: { selectedVoice }, set: { change(.string($0)) })) {
                ForEach(recordedVoicesInThisBuild, id: \.valueText) { voice in
                    Text(voice.label).tag(voice.valueText)
                }

                if recordedVoicesInThisBuild.isEmpty {
                    // A build without the speech pack: the default value then means the device's best voice.
                    Text("Best on this device").tag(recordedVoices.first?.valueText ?? "")
                    deviceVoices
                } else if !state.speech.voiceNames.isEmpty {
                    Section("Device voices") { deviceVoices }
                }
            } label: {
                label()
            }
            .pickerStyle(.menu)
        } else {
            VStack(alignment: .leading, spacing: 2) {
                label()
                Text(howToAddAVoice)
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private var deviceVoices: some View {
        ForEach(state.speech.voiceNames, id: \.self) { name in
            Text(name).tag(name)
        }
    }
}

#if os(macOS)
private let howToAddAVoice = "No Japanese voice yet: add one in System Settings › Accessibility › Spoken Content › System Voice."
#else
private let howToAddAVoice = "No Japanese voice yet: add one in Settings › Accessibility › Spoken Content › Voices."
#endif

/// The colour themes as swatches of their accent.
struct PaletteChoice: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let choices: [Choice]
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        #if os(macOS)
        HStack(spacing: 4) { swatches }
        #else
        // Distribute the available width without wrapping or shrinking the entire control.
        HStack(spacing: 0) { swatches }
            .frame(maxWidth: .infinity, alignment: .leading)
        #endif
    }

    private var swatches: some View {
        ForEach(choices, id: \.valueText) { choice in
            swatch(choice.valueText)
                #if os(iOS)
                .frame(maxWidth: 40)
                #endif
        }
    }

    #if os(macOS)
    private let swatchSize: CGFloat = 18
    #else
    private let swatchSize: CGFloat = 26
    #endif

    private func swatch(_ paletteName: String) -> some View {
        let colors = state.tokens.colors(palette: paletteName, isDark: akarui.colors.isDark)
        let isChosen = paletteName == value.text

        return Button {
            change(.string(paletteName))
        } label: {
            // The chosen colour has a ring of its own colour around it, a little apart, as on the Mac.
            Circle()
                .fill(colors.accentFill)
                .overlay(Circle().strokeBorder(Color.primary.opacity(0.12), lineWidth: 0.5))
                .aspectRatio(1, contentMode: .fit)
                .frame(maxWidth: swatchSize, maxHeight: swatchSize)
                .padding(3)
                .overlay(Circle().strokeBorder(isChosen ? colors.accent : .clear, lineWidth: 2))
                .contentShape(Circle())
        }
        .buttonStyle(.plain)
        .help(paletteName.capitalized)
        .accessibilityLabel("\(paletteName.capitalized) colours")
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}
