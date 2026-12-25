import SwiftUI

/// Makes or changes a deck of the learner's own: its name, description and kanji. Kanji are typed
/// or pasted; the engine keeps each known kanji once and drops anything else.
struct DeckEditor: View {
    /// What the learner types into the editor.
    struct Fields {
        var name = ""
        var description = ""
        /// The kanji, one after another, as typed.
        var symbols = ""

        init() {}

        init(of deck: DeckDetail) {
            name = deck.name
            description = deck.description
            symbols = deck.kanji.map(\.symbol).joined()
        }

        var trimmed: Fields {
            var trimmedFields = self
            trimmedFields.name = name.trimmingCharacters(in: .whitespaces)
            trimmedFields.description = description.trimmingCharacters(in: .whitespaces)
            return trimmedFields
        }

        /// The fields as the engine's `deck.create` and `deck.save` take them.
        var engineRequest: [String: JSONValue] {
            ["name": .string(name), "description": .string(description), "symbols": .string(symbols)]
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
                TextField("Description", text: $fields.description, prompt: Text("Optional"))
            }

            Section {
                TextField("Kanji", text: $fields.symbols, prompt: Text("Type or paste kanji"), axis: .vertical)
                    .lineLimit(3...8)
                    .font(.title3)
            } footer: {
                Text("Only kanji are kept, each once. Progress with them is shared with every other lesson.")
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
