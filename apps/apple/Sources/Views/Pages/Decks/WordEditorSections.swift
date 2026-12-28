import SwiftUI

/// The editor keeps only the identity and a label for each choice, never a copy of the
/// dictionary entry or word progress. Two words with the same reading are distinct.
struct LessonWord: Identifiable, Equatable {
    let id: String
    let text: String
    let reading: String

    var label: String { reading.isEmpty || text == reading ? text : text + " · " + reading }
}

/// Search inside the same form as the name and description. Explicit move actions
/// supplement drag-and-drop for keyboard, VoiceOver and touch users.
struct WordEditorSections: View {
    @Environment(AppState.self) private var state
    @Binding var selection: [LessonWord]
    @State private var search = ""
    @State private var offset = 0
    @State private var results: BrowseState?
    @State private var loadedKey = ""
    private let pageSize = 8

    private var requestKey: String { "\(offset)|\(search)" }

    var body: some View {
        Section("Words · \(selection.count)") {
            if selection.isEmpty {
                Text("Choose words from the dictionary below.").foregroundStyle(.secondary)
            }
            ForEach(selection) { word in
                selectedWord(word)
            }
            .onMove { source, destination in selection.move(fromOffsets: source, toOffset: destination) }
        }
        Section("Dictionary") {
            TextField("Search words", text: $search, prompt: Text("Writing, reading or meaning"))
                .accessibilityIdentifier("lesson-word-search")
                .onChange(of: search) { offset = 0 }
                .task(id: requestKey) { await searchDictionary() }
            if let results, loadedKey == requestKey {
                if results.entries.isEmpty { Text(results.emptyText).foregroundStyle(.secondary) }
                ForEach(results.entries) { entry in
                    dictionaryResult(entry)
                }
                if results.resultCount > pageSize {
                    HStack {
                        Button("Previous") { offset -= pageSize }.disabled(offset == 0)
                        Spacer()
                        Text("\(offset + 1)–\(offset + results.entries.count) of \(results.resultCount)").monospacedDigit()
                        Spacer()
                        Button("Next") { offset += pageSize }.disabled(offset + results.entries.count >= results.resultCount)
                    }
                    .buttonStyle(.borderless)
                }
            } else if loadedKey == requestKey {
                Button("Try Again") { Task { await searchDictionary() } }
            } else {
                ProgressView()
            }
        }
    }

    @ViewBuilder
    private func selectedWord(_ word: LessonWord) -> some View {
        if let index = selection.firstIndex(of: word) {
            HStack {
                Text(verbatim: word.label)
                    .fixedSize(horizontal: false, vertical: true)
                    .frame(maxWidth: .infinity, alignment: .leading)
                editorButton("Move \(word.text) up", icon: "chevron.up") { move(word, by: -1) }
                    .disabled(index == 0)
                editorButton("Move \(word.text) down", icon: "chevron.down") { move(word, by: 1) }
                    .disabled(index == selection.count - 1)
                editorButton("Remove \(word.text)", icon: "minus.circle") {
                    selection.removeAll { $0.id == word.id }
                }
            }
        }
    }

    private func move(_ word: LessonWord, by change: Int) {
        guard let index = selection.firstIndex(of: word), selection.indices.contains(index + change) else { return }
        selection.swapAt(index, index + change)
    }

    private func editorButton(_ title: String, icon: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Label(title, systemImage: icon)
                .labelStyle(.iconOnly)
                #if os(iOS)
                .frame(minWidth: 40, minHeight: 44)
                #endif
                .contentShape(Rectangle())
        }
        .buttonStyle(.borderless)
        .help(title)
    }

    private func dictionaryResult(_ entry: CardCollection.Entry) -> some View {
        let word = LessonWord(id: entry.id, text: entry.text, reading: entry.reading)
        let included = selection.contains { $0.id == entry.id }
        return Button {
            guard !selection.contains(where: { $0.id == word.id }) else { return }
            selection.append(word)
        } label: {
            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text(verbatim: word.label).font(.headline)
                    Text(verbatim: entry.meaning).foregroundStyle(.secondary)
                }
                .fixedSize(horizontal: false, vertical: true)
                .multilineTextAlignment(.leading)
                .frame(maxWidth: .infinity, alignment: .leading)
                Image(systemName: included ? "checkmark" : "plus.circle")
                    .foregroundStyle(Color.accentColor)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel((included ? "Added " : "Add ") + word.label + ", " + entry.meaning)
        .accessibilityIdentifier("lesson.add." + entry.text)
        .disabled(included)
    }

    private func searchDictionary() async {
        let requested = requestKey
        if !search.isEmpty { try? await Task.sleep(for: .milliseconds(160)) }
        guard !Task.isCancelled, requested == requestKey else { return }
        let request: [String: JSONValue] = [
            "script": "words", "search": .string(search), "limit": JSONValue(pageSize), "offset": JSONValue(offset)
        ]
        let loaded = await state.attempt("Looking up words") { try await state.engine.cards(request) }
        guard !Task.isCancelled, requested == requestKey else { return }
        results = loaded
        loadedKey = requested
    }
}
