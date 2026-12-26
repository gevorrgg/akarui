import SwiftUI

/// A lesson stays in the script in which it was created. The engine parses the pasted text.
struct DeckEditor: View {
    /// What the learner types into the editor.
    struct Fields: Identifiable {
        let id = UUID()
        let script: String
        let editor: LessonEditorText
        var name = ""
        var description = ""
        var symbols = ""

        init(in library: DeckLibrary) {
            script = library.script
            editor = library.editor
        }

        init(of deck: DeckDetail) {
            script = deck.script
            editor = deck.editor
            name = deck.name
            description = deck.description
            symbols = deck.kanji.map(\.symbol).joined(separator: deck.isKana ? " " : "")
        }

        var trimmed: Fields {
            var trimmedFields = self
            trimmedFields.name = name.trimmingCharacters(in: .whitespaces)
            trimmedFields.description = description.trimmingCharacters(in: .whitespaces)
            return trimmedFields
        }

        /// The fields as the engine's `deck.create` and `deck.save` take them.
        var engineRequest: [String: JSONValue] {
            ["script": .string(script), "name": .string(name), "description": .string(description), "symbols": .string(symbols)]
        }
    }

    @Environment(\.dismiss) private var dismiss
    let title: String
    @State private var fields: Fields
    /// Saves the fields; returns whether it worked, so the editor can close.
    let save: (Fields) async -> Bool
    @State private var isSaving = false

    init(title: String, deck: Fields, save: @escaping (Fields) async -> Bool) {
        self.title = title
        _fields = State(initialValue: deck)
        self.save = save
    }

    var body: some View {
        #if os(macOS)
        VStack(alignment: .leading, spacing: 0) {
            form
            HStack {
                Spacer()
                cancelButton
                    .keyboardShortcut(.cancelAction)
                saveButton
                    .keyboardShortcut(.defaultAction)
            }
            .padding([.horizontal, .bottom], 20)
        }
        .frame(width: 460)
        .navigationTitle(title)
        #else
        // A sheet as iOS makes them: Cancel and Save in its bar.
        NavigationStack {
            form
                .navigationTitle(title)
                .navigationBarTitleDisplayMode(.inline)
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) { cancelButton }
                    ToolbarItem(placement: .confirmationAction) { saveButton }
                }
        }
        .interactiveDismissDisabled(isSaving)
        #endif
    }

    private var form: some View {
        Form {
            Section {
                TextField("Name", text: $fields.name)
                    .accessibilityIdentifier("lesson-name")
                TextField("Description", text: $fields.description, prompt: Text("Optional"))
            }

            Section {
                TextField(fields.editor.label, text: $fields.symbols, prompt: Text(fields.editor.placeholder), axis: .vertical)
                    .accessibilityLabel(fields.editor.label)
                    .accessibilityIdentifier("lesson-symbols")
                    .lineLimit(3...8)
                    .font(.title3)
            } header: {
                #if os(iOS)
                Text(fields.editor.label)
                #endif
            } footer: {
                Text(fields.editor.hint)
                    .foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
    }

    private var cancelButton: some View {
        Button("Cancel", role: .cancel) { dismiss() }
    }

    private var saveButton: some View {
        Button("Save") {
            isSaving = true
            Task {
                if await save(fields.trimmed) {
                    dismiss()
                }
                isSaving = false
            }
        }
        .disabled(fields.trimmed.name.isEmpty || isSaving)
    }
}
