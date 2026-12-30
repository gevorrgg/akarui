import PhotosUI
import SwiftUI

/// Changes remain local until Save. An interrupted photo picker cannot replace a newer
/// choice, save itself, or update the identity shown behind the editor.
struct ProfileEditor: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    #if os(iOS)
    @Environment(\.dynamicTypeSize) private var typeSize
    #endif
    // Both snapshots belong to this sheet's lifetime. A sync can re-evaluate its
    // parent with a newer identity while the learner is editing these fields.
    @State private var original: LearnerIdentity
    @State private var draft: LearnerIdentity
    @State private var selectedPhoto: PhotosPickerItem?
    @State private var pickingFile = false
    @State private var preparing = false
    @State private var saving = false
    @State private var error: String?

    init(identity: LearnerIdentity) {
        _original = State(initialValue: identity)
        _draft = State(initialValue: identity)
    }

    var body: some View {
        #if os(macOS)
        VStack(spacing: 20) {
            Text("Edit Profile").font(.headline)
            fields
            HStack {
                Spacer()
                cancelButton.keyboardShortcut(.cancelAction)
                saveButton.keyboardShortcut(.defaultAction)
            }
        }
        .padding(24)
        .frame(width: 380)
        .fixedSize(horizontal: false, vertical: true)
        .interactiveDismissDisabled(saving)
        #else
        NavigationStack {
            ScrollView {
                fields.padding(20)
            }
            .background(Color(uiColor: .systemGroupedBackground))
            .navigationTitle("Edit Profile")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { cancelButton }
                ToolbarItem(placement: .confirmationAction) { saveButton }
            }
        }
        .interactiveDismissDisabled(saving)
        // A half-screen sheet leaves more than a form's worth of empty space on tall iPads.
        .presentationDetents(typeSize.isAccessibilitySize ? [.large] : [.height(320), .large])
        #endif
    }

    private var fields: some View {
        VStack(spacing: 14) {
            ProfileAvatar(identity: draft, size: 80)
            HStack {
                PhotosPicker(selection: $selectedPhoto, matching: .images) {
                    Text("Change Photo")
                }
                #if os(macOS)
                Button("Choose File…") { pickingFile = true }
                #endif
                if draft.photo != nil {
                    Button("Remove Photo", role: .destructive) { draft.photo = nil }
                }
            }
            .buttonStyle(.borderless)
            .task(id: selectedPhoto) {
                guard let selectedPhoto else { return }
                await perform {
                    guard let bytes = try await selectedPhoto.loadTransferable(type: Data.self)
                    else { throw ProfilePhoto.ImageError.unreadable }
                    let prepared = try await ProfilePhoto.prepare(bytes: bytes)
                    try Task.checkCancellation()
                    draft.photo = prepared
                }
                self.selectedPhoto = nil
            }
            #if os(macOS)
            .fileImporter(isPresented: $pickingFile, allowedContentTypes: [.image]) { result in
                Task { await perform { draft.photo = try await ProfilePhoto.prepare(file: result.get()) } }
            }
            #endif
            VStack(alignment: .leading, spacing: 6) {
                Text("Name").font(.subheadline.weight(.medium))
                HStack {
                    TextField("Name", text: $draft.name)
                        #if os(iOS)
                        .textFieldStyle(.plain)
                        .padding(.horizontal, 14)
                        .frame(minHeight: 48)
                        .background(Color(uiColor: .secondarySystemGroupedBackground),
                                    in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                        #else
                        .textFieldStyle(.roundedBorder)
                        #endif
                        .accessibilityIdentifier("profile.name")
                    Button { Task { await suggestName() } } label: {
                        Image(systemName: "die.face.5").font(.title3)
                            #if os(iOS)
                            .frame(width: 44, height: 44)
                            #endif
                            .contentShape(Rectangle())
                    }
                    .buttonStyle(.borderless)
                    .help("Suggest another name")
                    .accessibilityLabel("Suggest another name")
                    .accessibilityIdentifier("profile.suggest")
                }
                if draft.trimmedName.unicodeScalars.count > 80 {
                    Text("Use 80 characters or fewer.").foregroundStyle(.secondary)
                }
                if let error { Text(error).foregroundStyle(.red) }
            }
        }
        .disabled(preparing || saving)
    }

    private var cancelButton: some View {
        Button("Cancel") { dismiss() }
            .disabled(saving)
    }

    private var saveButton: some View {
        Button("Save") {
            saving = true
            Task {
                defer { saving = false }
                do {
                    try await state.saveIdentity(draft, replacing: original)
                    dismiss()
                } catch {
                    self.error = error.localizedDescription
                }
            }
        }
        .disabled(!draft.isValid || preparing || saving)
    }

    private func suggestName() async {
        await perform {
            let suggestion = try await LearnerIdentity.suggest(from: state.engine, previousName: draft.trimmedName)
            draft.applySuggestion(suggestion)
        }
    }

    private func perform(_ operation: () async throws -> Void) async {
        preparing = true
        defer { preparing = false }
        error = nil
        do { try await operation() }
        catch is CancellationError { return }
        catch { self.error = error.localizedDescription }
    }
}
