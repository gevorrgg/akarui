import SwiftUI

/// The engine supplies both this learner's four slots and the original four. Every
/// edit, including restoring the defaults, stays in the draft until Done succeeds.
struct QuickPracticeEditor: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    @State private var menu: PracticeMenu?
    @State private var draft: [PracticePin] = []
    @State private var replacing: PracticePin?
    @State private var saving = false
    let didSave: ([PracticePin]) -> Void

    var body: some View {
        NavigationStack {
            Group {
                if let menu {
                    #if os(iOS)
                    // Use a real push so the system back swipe returns to the unsaved draft.
                    slots(in: menu)
                        .navigationDestination(item: $replacing) { pin in
                            replacements(for: pin, from: menu)
                                .navigationTitle("Replace Exercise")
                                .navigationBarTitleDisplayMode(.inline)
                        }
                    #else
                    if let replacing {
                        replacements(for: replacing, from: menu)
                    } else {
                        slots(in: menu)
                    }
                    #endif
                } else {
                    ProgressView()
                }
            }
            .disabled(saving)
            #if os(iOS)
            .navigationTitle("Quick Practice")
            .navigationBarTitleDisplayMode(.inline)
            #else
            .navigationTitle(replacing == nil ? "Quick Practice" : "Replace Exercise")
            #endif
            .toolbar {
                if replacing == nil {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Cancel") { dismiss() }.disabled(saving)
                    }
                    ToolbarItem(placement: .confirmationAction) {
                        Button("Done") { Task { await save() } }
                            .disabled(menu == nil || saving)
                    }
                }
                #if os(macOS)
                if replacing != nil {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Back") { replacing = nil }
                    }
                }
                #endif
            }
        }
        #if os(macOS)
        .frame(minWidth: 370, idealWidth: 420, minHeight: 330, idealHeight: 374)
        #endif
        .interactiveDismissDisabled(saving)
        .task {
            guard menu == nil else { return }
            let loaded = await state.attempt("Loading shortcuts") {
                try await state.engine.send("quick.list", as: PracticeMenu.self)
            }
            guard !Task.isCancelled else { return }
            guard let loaded else { dismiss(); return }
            draft = loaded.pinned
            menu = loaded
        }
    }

    private func slots(in menu: PracticeMenu) -> some View {
        List {
            Section {
                ForEach(draft) { pin in
                    slot(pin)
                }
                .onMove { draft.move(fromOffsets: $0, toOffset: $1) }
            } header: {
                Text("Choose an exercise to replace it, or drag to reorder.")
            }
            Section {
                Button("Restore Defaults") {
                    draft = menu.defaults
                }
                .buttonStyle(.borderless)
            }
        }
        #if os(iOS)
        .environment(\.editMode, .constant(.active))
        #endif
    }

    private func slot(_ pin: PracticePin) -> some View {
        HStack(spacing: 12) {
            #if os(macOS)
            // Leave the grip outside the button so AppKit can begin a native list drag.
            Image(systemName: "line.3.horizontal")
                .foregroundStyle(.secondary)
                .help("Drag to reorder")
                .accessibilityHidden(true)
            #endif
            Button {
                replacing = pin
            } label: {
                HStack {
                    exerciseLabel(pin)
                    Image(systemName: "chevron.right")
                        .font(.footnote.weight(.semibold))
                        .foregroundStyle(.secondary)
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Replace " + pin.name)
        }
    }

    private func replacements(for pin: PracticePin, from menu: PracticeMenu) -> some View {
        let used = Set(draft.map(\.id))
        let available = menu.choices.filter { $0.available && !used.contains($0.id) }
        return List {
            Section("Replace \(pin.name) with") {
                ForEach(available) { choice in
                    Button {
                        guard let index = draft.firstIndex(of: pin) else { return }
                        draft[index] = choice
                        replacing = nil
                    } label: {
                        exerciseLabel(choice)
                            .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel(choice.name)
                }
            }
        }
    }

    private func exerciseLabel(_ pin: PracticePin) -> some View {
        Label {
            Text(pin.name).multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
        } icon: {
            Image(systemName: pin.icon).foregroundStyle(Color.accentColor)
        }
        .frame(maxWidth: .infinity, minHeight: 32, alignment: .leading)
    }

    private func save() async {
        guard !saving else { return }
        guard draft != menu?.pinned else { dismiss(); return }
        saving = true
        defer { saving = false }
        await state.attempt("Saving shortcuts") {
            let saved = try await state.engine.send("quick.save", ["ids": JSONValue(draft.map(\.id))], as: PracticeMenu.self)
            didSave(saved.pinned)
            dismiss()
        }
    }
}
