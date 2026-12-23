import SwiftUI
import UniformTypeIdentifiers

/// Every setting the engine describes, grouped as it groups them, then the learner's data: backups,
/// sync and erasing. Each control changes the setting at once; nothing is decorative.
struct SettingsPage: View {
    @Environment(AppState.self) private var state
    @State private var page: Loaded<SettingsState> = .loading

    var body: some View {
        LoadedView(loaded: page) { shownPage in
            SettingsContent(page: shownPage)
        }
        .task(id: state.progressVersion) {
            page = await Loaded.run { try await state.engine.send("settings", as: SettingsState.self) }
        }
    }
}

private struct SettingsContent: View {
    @Environment(AppState.self) private var state
    let page: SettingsState
    @State private var values: JSONValue

    init(page: SettingsState) {
        self.page = page
        _values = State(initialValue: page.values)
    }

    var body: some View {
        Page {
            ForEach(page.sections) { section in
                SectionView(section: section, values: values, change: change)
            }

            DataSection()
        }
    }

    private func change(_ setting: SettingDescription, to value: JSONValue) {
        Task {
            guard let newValues = try? await state.changeSetting(group: setting.group, key: setting.key, value: value) else {
                return
            }

            values = newValues
        }
    }
}

private struct SectionView: View {
    let section: SettingsSection
    let values: JSONValue
    let change: (SettingDescription, JSONValue) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Heading(section.title)

            if !section.explanation.isEmpty {
                MutedText(section.explanation, size: 13)
            }

            ForEach(section.settings) { setting in
                let value = values[setting.group]?[setting.key] ?? .null
                SettingRow(setting: setting, value: value) { newValue in change(setting, newValue) }
            }
        }
        .padding(.top, 12)
    }
}

private struct SettingRow: View {
    @Environment(\.akarui) private var akarui
    let setting: SettingDescription
    let value: JSONValue
    let change: (JSONValue) -> Void

    private static let wideControls: Set<String> = ["multiple-choice", "palette", "slider"]

    var body: some View {
        let isWide = Self.wideControls.contains(setting.control.type)

        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 2) {
                    Text(setting.title).foregroundStyle(akarui.colors.ink)

                    if !setting.description.isEmpty {
                        MutedText(setting.description, size: 13)
                    }
                }

                Spacer(minLength: 12)

                if !isWide {
                    SettingControlView(setting: setting, value: value, change: change)
                }
            }

            if isWide {
                SettingControlView(setting: setting, value: value, change: change)
            }
        }
        .padding(.vertical, akarui.isCompact ? 4 : 8)
    }
}

private struct SettingControlView: View {
    @Environment(AppState.self) private var state
    let setting: SettingDescription
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        switch setting.control.type {
        case "toggle":
            Toggle("", isOn: Binding(get: { value.boolValue }, set: { change(.bool($0)) }))
                .labelsHidden()
                .toggleStyle(.switch)
        case "choice":
            SingleChoice(choices: setting.control.choices ?? [], value: value, change: change)
        case "multiple-choice":
            MultipleChoice(control: setting.control, value: value, change: change)
        case "slider":
            SliderControl(control: setting.control, value: value, change: change)
        case "voice":
            VoiceChoice(value: value, change: change)
        case "palette":
            PaletteChoice(value: value, change: change)
        default:
            MutedText("Unknown control \(setting.control.type)")
        }
    }
}

private struct SingleChoice: View {
    let choices: [Choice]
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        Picker("", selection: Binding(get: { value.text }, set: choose)) {
            ForEach(choices, id: \.valueText) { choice in
                Text(choice.label).tag(choice.valueText)
            }
        }
        .labelsHidden()
        .pickerStyle(.menu)
        .fixedSize()
    }

    private func choose(_ valueText: String) {
        let chosen = choices.first { choice in choice.valueText == valueText }

        if let chosen {
            change(chosen.value)
        }
    }
}

/// Check boxes; at least one stays checked where the setting needs one (levels, kana groups).
private struct MultipleChoice: View {
    @Environment(\.akarui) private var akarui
    let control: SettingControl
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        let chosen = Set(value.arrayValue)
        let choices = control.choices ?? []

        WrappingRow(spacing: 8, lineSpacing: 8) {
            ForEach(choices, id: \.valueText) { choice in
                let isChosen = chosen.contains(choice.value)
                let isLastChosen = isChosen && chosen.count == 1
                let mustStay = (control.atLeastOne ?? false) && isLastChosen

                Button {
                    toggle(choice, isChosen: isChosen, chosen: chosen, choices: choices)
                } label: {
                    Label(choice.label, systemImage: isChosen ? "checkmark" : "plus")
                        .font(.system(size: 14, weight: isChosen ? .semibold : .regular))
                        .foregroundStyle(isChosen ? akarui.colors.ink : akarui.colors.muted)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 7)
                        .hoverHighlight(radius: Radius.control, isChosen: isChosen)
                }
                .buttonStyle(.plain)
                .disabled(mustStay)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func toggle(_ choice: Choice, isChosen: Bool, chosen: Set<JSONValue>, choices: [Choice]) {
        let newChoices = choices.filter { other in
            if other.value == choice.value {
                return !isChosen
            }

            return chosen.contains(other.value)
        }

        change(.array(newChoices.map(\.value)))
    }
}

private struct SliderControl: View {
    @Environment(\.akarui) private var akarui
    let control: SettingControl
    let value: JSONValue
    let change: (JSONValue) -> Void
    @State private var shownValue: Double?

    var body: some View {
        let minimum = control.minimum ?? 0
        let maximum = control.maximum ?? 100
        let step = control.step ?? 1
        let current = shownValue ?? value.numberValue

        HStack(spacing: 12) {
            Slider(value: Binding(get: { current }, set: { shownValue = $0 }), in: minimum...maximum, step: step) { isEditing in
                if !isEditing {
                    finish(step: step)
                }
            }

            Text(Self.format(current, as: control.format))
                .monospacedDigit()
                .foregroundStyle(akarui.colors.ink)
                .frame(minWidth: 48, alignment: .trailing)
        }
    }

    private func finish(step: Double) {
        guard let shownValue else {
            return
        }

        let isWholeNumber = step >= 1

        if isWholeNumber {
            change(JSONValue(Int(shownValue.rounded())))
        } else {
            change(.number(shownValue))
        }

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

/// The device's Japanese voices. Without one, where to add it.
private struct VoiceChoice: View {
    @Environment(AppState.self) private var state
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        if state.speech.isAvailable {
            Picker("", selection: Binding(get: { value.text }, set: { change(.string($0)) })) {
                Text("Default").tag("")

                ForEach(state.speech.voiceNames, id: \.self) { name in
                    Text(name).tag(name)
                }
            }
            .labelsHidden()
            .pickerStyle(.menu)
            .fixedSize()
        } else {
            MutedText("Add a Japanese voice in the system settings under Accessibility › Spoken Content.", size: 13)
                .frame(maxWidth: 260, alignment: .trailing)
                .multilineTextAlignment(.trailing)
        }
    }
}

private struct PaletteChoice: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let value: JSONValue
    let change: (JSONValue) -> Void

    var body: some View {
        HStack(spacing: 10) {
            ForEach(state.tokens.paletteNames, id: \.self) { paletteName in
                swatch(paletteName)
            }
        }
    }

    private func swatch(_ paletteName: String) -> some View {
        let accent = state.tokens.colors(palette: paletteName, isDark: akarui.colors.isDark).accent
        let isChosen = paletteName == value.text

        return Button {
            change(.string(paletteName))
        } label: {
            Circle()
                .fill(accent)
                .frame(width: 28, height: 28)
                .padding(4)
                .overlay(Circle().strokeBorder(isChosen ? akarui.colors.ink : .clear, lineWidth: 3))
        }
        .buttonStyle(.plain)
        .accessibilityLabel("\(paletteName) colours")
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}

/// A backup as a file the learner keeps.
struct BackupDocument: FileDocument {
    static let readableContentTypes: [UTType] = [.json]
    let text: String

    init(text: String) {
        self.text = text
    }

    init(configuration: ReadConfiguration) throws {
        let data = configuration.file.regularFileContents ?? Data()
        text = String(decoding: data, as: UTF8.self)
    }

    func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper {
        FileWrapper(regularFileWithContents: Data(text.utf8))
    }
}

/// Backups as files; sync through a shared folder; and erasing everything.
private struct DataSection: View {
    @Environment(AppState.self) private var state
    @State private var message: String?
    @State private var backupToSave: BackupDocument?
    @State private var backupFileName = "akarui-backup.json"
    @State private var isPickingBackup = false
    @State private var isPickingFolder = false
    @State private var pendingRestore: PendingRestore?
    @State private var isConfirmingErase = false

    private struct PendingRestore: Identifiable {
        let id = UUID()
        let text: String
        let inspection: BackupInspection
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Heading("Your data")
            MutedText("Progress stays on this device. Back it up as a file, or sync it with your other devices through a folder that iCloud Drive or another sync service shares.", size: 13)

            HStack(spacing: 8) {
                Button("Export a backup") { Task { await exportBackup() } }.buttonStyle(.quiet)
                Button("Restore") { isPickingBackup = true }.buttonStyle(.quiet)
            }

            HStack(spacing: 8) {
                Button(state.preferences.hasSyncFolder ? "Choose another sync folder" : "Sync through a folder") { isPickingFolder = true }
                    .buttonStyle(.quiet)

                if state.preferences.hasSyncFolder {
                    Button("Stop syncing") {
                        state.forgetSyncFolder()
                        message = "This device no longer syncs."
                    }
                    .buttonStyle(.quiet)
                }
            }

            Button("Erase all progress") { isConfirmingErase = true }.buttonStyle(.quiet)

            if let message {
                MutedText(message, size: 13)
            }
        }
        .padding(.top, 12)
        .fileExporter(isPresented: isSavingBackup, document: backupToSave, contentType: .json, defaultFilename: backupFileName) { result in
            message = Self.describeSave(result)
            backupToSave = nil
        }
        .fileImporter(isPresented: $isPickingBackup, allowedContentTypes: [.json]) { result in
            Task { await inspectBackup(result) }
        }
        .fileImporter(isPresented: $isPickingFolder, allowedContentTypes: [.folder]) { result in
            Task { await useSyncFolder(result) }
        }
        .alert("Restore this backup?", isPresented: isConfirmingRestore, presenting: pendingRestore) { restore in
            Button("Restore", role: .destructive) { Task { await importBackup(restore.text) } }
            Button("Cancel", role: .cancel) { pendingRestore = nil }
        } message: { restore in
            Text(restore.inspection.question)
        }
        .alert("Erase all progress?", isPresented: $isConfirmingErase) {
            Button("Erase", role: .destructive) { Task { await eraseProgress() } }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Every learned character and every review on this device is removed. Export a backup first if you may want it back.")
        }
    }

    private var isSavingBackup: Binding<Bool> {
        Binding(get: { backupToSave != nil }, set: { isShown in if !isShown { backupToSave = nil } })
    }

    private var isConfirmingRestore: Binding<Bool> {
        Binding(get: { pendingRestore != nil }, set: { isShown in if !isShown { pendingRestore = nil } })
    }

    private func exportBackup() async {
        guard let backup = try? await state.engine.send("backup.export", as: BackupExport.self) else {
            message = "The backup could not be made."
            return
        }

        backupFileName = backup.fileName
        backupToSave = BackupDocument(text: backup.text)
    }

    private static func describeSave(_ result: Result<URL, Error>) -> String {
        switch result {
        case .success: return "Backup saved."
        case .failure(let error): return "The backup was not saved: \(error.localizedDescription)"
        }
    }

    private func inspectBackup(_ result: Result<URL, Error>) async {
        do {
            let fileUrl = try result.get()
            let isAccessible = fileUrl.startAccessingSecurityScopedResource()
            defer { if isAccessible { fileUrl.stopAccessingSecurityScopedResource() } }

            let text = try String(contentsOf: fileUrl, encoding: .utf8)
            let inspection = try await state.engine.send("backup.inspect", ["text": .string(text)], as: BackupInspection.self)
            pendingRestore = PendingRestore(text: text, inspection: inspection)
        } catch {
            message = "This file cannot be restored: \(error.localizedDescription)"
        }
    }

    private func importBackup(_ text: String) async {
        pendingRestore = nil

        do {
            _ = try await state.engine.send("backup.import", ["text": .string(text)])
            try await state.reloadAfterProgressChange()
            message = "Backup restored."
        } catch {
            message = "The backup was not restored: \(error.localizedDescription)"
        }
    }

    private func useSyncFolder(_ result: Result<URL, Error>) async {
        do {
            let folderUrl = try result.get()
            try state.chooseSyncFolder(folderUrl)
            let syncResult = try await state.syncIfConfigured()
            message = Self.describeSync(syncResult)
        } catch {
            message = "Sync failed: \(error.localizedDescription)"
        }
    }

    /// What a finished sync tells the learner: what came from the other devices, if anything.
    private static func describeSync(_ result: SyncResult?) -> String {
        guard let result, result.hasChanges else {
            return "Synced. Nothing new from other devices."
        }

        return "Synced: \(result.addedReviewCount) reviews and \(result.updatedCharacterCount) characters from other devices."
    }

    private func eraseProgress() async {
        do {
            _ = try await state.engine.send("progress.erase")
            try await state.reloadAfterProgressChange()
            message = "Progress erased."
        } catch {
            message = "Progress was not erased: \(error.localizedDescription)"
        }
    }
}
