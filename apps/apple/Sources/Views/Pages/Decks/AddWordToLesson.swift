import SwiftUI

/// Fetch the learner's current lessons only when the picker opens. A card can stay
/// open across a sync or edits made elsewhere. The engine appends idempotently by ID.
struct AddWordToLesson: View {
    @Environment(AppState.self) private var state
    let wordId: String
    let text: String
    @State private var showingPicker = false
    @State private var library: DeckLibrary?
    @State private var creating: DeckEditor.Fields?
    @State private var addedTo: String?
    @State private var saving = false

    var body: some View {
        VStack(spacing: 4) {
            Button {
                showingPicker = true
            } label: {
                Label("Add to Lesson", systemImage: "plus.rectangle.on.folder")
            }
            .buttonStyle(.bordered)
            .disabled(saving)
            .popover(isPresented: $showingPicker) { picker }
            .sheet(item: $creating) { fields in
                DeckEditor(title: "New Lesson", deck: fields) { draft in
                    await save(command: "deck.create", request: draft.engineRequest)
                }
            }
            if let addedTo {
                Label(addedTo, systemImage: "checkmark")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private var picker: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("My Lessons").font(.headline)
                Spacer()
                CloseButton { showingPicker = false }.keyboardShortcut(.cancelAction)
            }
            if let library {
                Button {
                    var draft = DeckEditor.Fields(in: library)
                    draft.words = [LessonWord(id: wordId, text: text, reading: "")]
                    showingPicker = false
                    creating = draft
                } label: {
                    Label("New Lesson", systemImage: "plus")
                }
                .buttonStyle(.borderless)
                if let lessons = library.custom, !lessons.isEmpty {
                    Divider()
                    ScrollView {
                        LazyVStack(alignment: .leading, spacing: 4) {
                            ForEach(lessons) { lesson in lessonButton(lesson) }
                        }
                    }
                    // AppKit sizes a popover from its ideal height, which is zero for a
                    // lazy scroll view. Short lists fit; longer titles and lists can scroll.
                    .frame(height: min(260, CGFloat(lessons.count) * 48))
                }
            } else {
                ProgressView().frame(maxWidth: .infinity)
            }
        }
        .padding(16)
        .frame(idealWidth: 300, maxWidth: 340)
        .presentationCompactAdaptation(.popover)
        .task {
            library = nil
            let loaded = await state.attempt("Opening word lessons") {
                try await state.engine.lessons(script: "words")
            }
            guard !Task.isCancelled else { return }
            if let loaded { library = loaded }
            else { showingPicker = false }
        }
    }

    private func lessonButton(_ lesson: DeckSummary) -> some View {
        let included = lesson.wordIds.contains(wordId)
        return Button {
            showingPicker = false
            saving = true
            Task {
                let request: [String: JSONValue] = ["id": .string(lesson.id), "wordId": .string(wordId)]
                _ = await save(command: "deck.add-word", request: request)
                saving = false
            }
        } label: {
            HStack {
                Text(lesson.name)
                    .fixedSize(horizontal: false, vertical: true)
                    .multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, minHeight: 36, alignment: .leading)
                if included { Image(systemName: "checkmark") }
            }
            .contentShape(Rectangle())
        }
        .accessibilityAddTraits(included ? .isSelected : [])
        .buttonStyle(HoverRowStyle())
        .disabled(included || saving)
    }

    private func save(command: String, request: [String: JSONValue]) async -> Bool {
        let saved = await state.attempt("Adding the word to a lesson") {
            try await state.engine.send(command, request, as: DeckDetail.self)
        }
        guard let saved else { return false }
        state.wordLessonsVersion += 1
        addedTo = saved.name
        return true
    }
}
