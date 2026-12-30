import SwiftUI
import UniformTypeIdentifiers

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

    private var actions: some View {
        VStack(alignment: .leading, spacing: 0) {
            Heading("Data").accessibilityAddTraits(.isHeader).padding(.bottom, 6)
            #if os(iOS)
            VStack(alignment: .leading, spacing: 0) { transferActions }
                .padding(.horizontal, 16)
                .padding(.vertical, 4)
                .mobileContentCard()
                .padding(.top, 6)
            #else
            transferActions
            #endif
            if let syncProblem = state.syncProblem {
                Label("The last sync did not work: \(syncProblem)", systemImage: "exclamationmark.triangle")
                    .foregroundStyle(.secondary)
            }
            Text(Self.explanation).font(.footnote).foregroundStyle(.secondary).padding(.vertical, 8)
            if let message { Text(message).foregroundStyle(.secondary).padding(.vertical, 4) }
            Button("Erase All Progress…", role: .destructive) { isConfirmingErase = true }
                .buttonStyle(.borderless)
                .accessibilityLabel("Erase All Progress")
                #if os(iOS)
                .frame(minHeight: 44)
                #else
                .padding(.vertical, 8)
                #endif
        }
    }

    @ViewBuilder
    private var transferActions: some View {
        dataAction("Backup", symbol: "square.and.arrow.up", label: "Export a Backup") {
            Task { await exportBackup() }
        }
        Divider()
        dataAction("Restore", symbol: "square.and.arrow.down", label: "Restore from a Backup") {
            isPickingBackup = true
        }
        Divider()
        dataAction("Sync", symbol: "arrow.triangle.2.circlepath", detail: syncDetail,
                   label: state.preferences.hasSyncFolder ? "Choose Another Sync Folder" : "Sync Through a Folder") {
            isPickingFolder = true
        }
        if state.preferences.hasSyncFolder {
            Button("Stop Syncing") {
                state.forgetSyncFolder()
                message = "This device no longer syncs."
            }
            .buttonStyle(.borderless)
            .padding(.vertical, 8)
        }
    }

    private func dataAction(_ title: String, symbol: String, detail: String = "", label: String,
                            action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 10) {
                Image(systemName: symbol)
                    .foregroundStyle(.tint)
                    .frame(width: 24)
                RowLabel(title: title, detail: detail).frame(maxWidth: .infinity, alignment: .leading)
                Image(systemName: "chevron.right").font(.footnote.weight(.medium)).foregroundStyle(.tertiary)
            }
            #if os(iOS)
            .frame(minHeight: 44)
            #else
            .frame(minHeight: 38)
            #endif
            .contentShape(Rectangle())
        }
        .buttonStyle(HoverRowStyle())
        .accessibilityLabel(label)
        .accessibilityValue(detail)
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
            Text("This removes all study progress on this device and restarts the course with hiragana, then katakana and kanji. Export a backup first if you might want your progress back.")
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
            let text = try await Self.readBackup(fileUrl)
            let inspection = try await state.engine.send("backup.inspect", ["text": .string(text)], as: BackupInspection.self)
            pendingRestore = PendingRestore(text: text, inspection: inspection)
        } catch {
            message = "This file cannot be restored: \(error.localizedDescription)"
        }
    }

    private nonisolated static func readBackup(_ url: URL) async throws -> String {
        let accessible = url.startAccessingSecurityScopedResource()
        defer { if accessible { url.stopAccessingSecurityScopedResource() } }
        return try String(contentsOf: url, encoding: .utf8)
    }

    private func importBackup(_ text: String) async {
        pendingRestore = nil

        do {
            await state.marks.finishWriting()
            _ = try await state.engine.send("backup.import", ["text": .string(text)])
            state.marks.invalidate()
            try await state.refreshIdentity()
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
            try await state.refreshIdentity()
            try await state.reloadAfterProgressChange()
            message = "Progress erased."
        } catch {
            message = "Progress was not erased: \(error.localizedDescription)"
        }
    }
}
