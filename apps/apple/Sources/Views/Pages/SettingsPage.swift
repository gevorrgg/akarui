import SwiftUI
import UniformTypeIdentifiers

/// The app's own settings: how it looks and sounds, the learner's data, and what this version is.
/// What shapes learning (levels, cards, writing, reviews) is on the Exercises page instead; the
/// engine says which section belongs where.
struct SettingsPage: View {
    @Environment(AppState.self) private var state
    @State private var settings: Loaded<SettingsState> = .loading
    /// Opened as a sheet (from Learn on a narrow screen), with a close button.
    var isSheet = false

    var body: some View {
        LoadedView(loaded: settings) { loaded in
            ApplicationSettings(loaded: loaded, isSheet: isSheet)
        }
        .task(id: state.progressVersion) {
            settings = await Loaded.run { try await state.engine.send("settings", as: SettingsState.self) }
        }
    }
}

/// The application sections with their current values; a change shows at once.
private struct ApplicationSettings: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    let loaded: SettingsState
    let isSheet: Bool
    @State private var values: JSONValue

    init(loaded: SettingsState, isSheet: Bool) {
        self.loaded = loaded
        self.isSheet = isSheet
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
        NavigationStack {
            Form {
                EngineSettingSections(sections: sections, values: values, change: change)
                DataSection()
                AboutSection()
            }
            .akaruiForm()
            .navigationTitle("Settings")
            .toolbarTitleDisplayMode(.inline)
            .toolbar {
                if isSheet {
                    ToolbarItem(placement: .topBarTrailing) {
                        CloseButton { dismiss() }
                    }
                }
            }
        }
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

#if os(macOS)
/// Credit for the recordings distributed with the Mac app.
let naturalVoiceCredit = "Natural voices: VOICEVOX:四国めたん and VOICEVOX:青山龍星, with pitch accents from Kanjium (CC BY-SA 4.0)."
#endif

/// The version, as support and bug reports need it. On the Mac this is the About window instead, and
/// the voice is credited in the Sound pane.
private struct AboutSection: View {
    var body: some View {
        FormSection(title: "About", footer: "Pronunciation uses the Japanese voices on this device.") {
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
struct DataSection: View {
    /// On the Mac, only the rows a search in Settings finds.
    var query = ""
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

    #if os(macOS)
    /// As a Mac settings pane: a row per task, with what it does, and push buttons at its end. Push
    /// buttons keep the system's text colour; the palette colours only the controls that show a choice.
    static let rowTitles = ["Backup", "Export a backup", "Restore from a backup", "Sync through a folder", "Erase all progress"]

    private func shows(_ words: String...) -> Bool {
        let trimmed = query.trimmingCharacters(in: .whitespaces)
        return trimmed.isEmpty || "Data".localizedStandardContains(trimmed) || words.contains { $0.localizedStandardContains(trimmed) }
    }

    private var actions: some View {
        FormSection(title: "", footer: query.isEmpty ? Self.explanation : "") {
            if shows("Backup", "Export a backup", "Restore from a backup") {
                LabeledContent {
                    HStack {
                        Button("Restore…") { isPickingBackup = true }
                            .accessibilityLabel("Restore from a Backup")
                        Button("Export…") { Task { await exportBackup() } }
                            .accessibilityLabel("Export a Backup")
                    }
                } label: {
                    RowLabel(title: "Backup", detail: "A file with your study progress and settings")
                }
            }

            if shows("Sync through a folder") {
                LabeledContent {
                    HStack {
                        if state.preferences.hasSyncFolder {
                            Button("Stop Syncing") {
                                state.forgetSyncFolder()
                                message = "This device no longer syncs."
                            }
                        }

                        Button(state.preferences.hasSyncFolder ? "Change Folder…" : "Choose Folder…") { isPickingFolder = true }
                            .accessibilityLabel(state.preferences.hasSyncFolder ? "Choose Another Sync Folder" : "Sync Through a Folder")
                    }
                } label: {
                    RowLabel(title: "Sync through a folder", detail: syncDetail)
                }
            }

            if let syncProblem = state.syncProblem {
                Label("The last sync did not work: \(syncProblem)", systemImage: "exclamationmark.triangle")
                    .foregroundStyle(.secondary)
            }

            if let message {
                Text(message).foregroundStyle(.secondary)
            }

            if shows("Erase all progress") {
                LabeledContent {
                    Button("Erase…", role: .destructive) { isConfirmingErase = true }
                        .accessibilityLabel("Erase All Progress")
                } label: {
                    RowLabel(title: "Erase all progress", detail: "Every learned character and review on this Mac")
                }
            }
        }
        .buttonStyle(.bordered)
        .tint(.primary)
    }

    private var syncDetail: String {
        guard state.preferences.hasSyncFolder else {
            return "Off"
        }

        guard let lastSyncedAt = state.preferences.lastSyncedAt else {
            return "On, not synced yet"
        }

        return "On, last synced \(lastSyncedAt.formatted(.relative(presentation: .named)))"
    }
    #else
    private var actions: some View {
        FormSection(title: "Your data", footer: Self.explanation) {
            Button("Export a Backup…") { Task { await exportBackup() } }
            Button("Restore from a Backup…") { isPickingBackup = true }
            Button(state.preferences.hasSyncFolder ? "Choose Another Sync Folder…" : "Sync Through a Folder…") { isPickingFolder = true }

            if state.preferences.hasSyncFolder {
                Button("Stop Syncing") {
                    state.forgetSyncFolder()
                    message = "This device no longer syncs."
                }
            }

            if let syncProblem = state.syncProblem {
                Label("The last sync did not work: \(syncProblem)", systemImage: "exclamationmark.triangle")
                    .foregroundStyle(.secondary)
            }

            if let message {
                Text(message).foregroundStyle(.secondary)
            }

            Button("Erase All Progress…", role: .destructive) { isConfirmingErase = true }
        }
    }
    #endif

    private static let explanation = "Back up your study progress as a file, or sync it through a folder shared by iCloud Drive or another service. Reading history stays on this device."

    var body: some View {
        actions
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
        let backup: BackupExport

        do {
            await state.marks.finishWriting()
            backup = try await state.engine.send("backup.export", as: BackupExport.self)
        } catch {
            message = "The backup could not be made: \(error.localizedDescription)"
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
            await state.marks.finishWriting()
            _ = try await state.engine.send("backup.import", ["text": .string(text)])
            state.marks.invalidate()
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
            await state.marks.finishWriting()
            _ = try await state.engine.send("progress.erase")
            state.marks.invalidate()
            try await state.reloadAfterProgressChange()
            message = "Progress erased."
        } catch {
            message = "Progress was not erased: \(error.localizedDescription)"
        }
    }
}
