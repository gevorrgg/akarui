import SwiftUI

enum CollectionKind: String, Hashable {
    case character, word
}

/// A separate browsing surface keeps the exam tied to the original Cards shelf, not
/// to the dictionary or a mixture of scripts. Closing it preserves filters and search.
struct CollectionBrowser: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(Navigator.self) private var navigator
    @State private var kind: CollectionKind = .character
    @State private var filter = "saved"
    @State private var search = ""
    @State private var appliedSearch = ""
    @State private var selected: CardCollection.Entry?

    var body: some View {
        NavigationStack {
            Form {
                FormSection(title: "") {
                    CollectionKindPicker(kind: $kind)
                    Picker("Show", selection: $filter) {
                        Text("All").tag("all")
                        Text("Saved").tag("saved")
                        Text("Difficult").tag("difficult")
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                }
                CollectionRows(kind: kind, filter: filter, search: appliedSearch, title: "", selected: $selected)
                    .disabled(search != appliedSearch)
            }
            .akaruiForm()
            .navigationTitle("Collections")
            #if os(iOS)
            .navigationBarTitleDisplayMode(.inline)
            .searchable(text: $search, placement: .navigationBarDrawer(displayMode: .always), prompt: "Writing, reading or meaning")
            #else
            .searchable(text: $search, prompt: "Writing, reading or meaning")
            #endif
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    CloseButton { dismiss() }
                }
            }
            .sheet(item: $selected) { entry in
                if kind == .word {
                    DictionaryWordSheet(id: entry.id)
                } else {
                    CharacterSheet(symbol: entry.text)
                }
            }
        }
        #if os(macOS)
        .frame(minWidth: 480, idealWidth: 560, minHeight: 540, idealHeight: 650)
        #endif
        .task(id: search) {
            // A lookup can scan the full dictionary. Coalesce keystrokes and prevent a tap
            // from starting practice on the previous results while typing.
            if !search.isEmpty { try? await Task.sleep(for: .milliseconds(180)) }
            guard !Task.isCancelled else { return }
            appliedSearch = search
        }
        .onChange(of: navigator.study) { _, study in
            if study != nil { dismiss() }
        }
    }
}

struct CollectionKindPicker: View {
    @Binding var kind: CollectionKind

    var body: some View {
        Picker("Cards", selection: $kind) {
            Text("Characters").tag(CollectionKind.character)
            Text("Words").tag(CollectionKind.word)
        }
        .pickerStyle(.segmented)
        .labelsHidden()
    }
}

/// A paged dictionary section shared by Cards and Difficult Cards. The engine chooses
/// the eligible practice scope from the full result, never just the visible page.
struct CollectionRows: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let kind: CollectionKind
    let filter: String
    var search = ""
    let title: String
    @Binding var selected: CardCollection.Entry?
    @State private var rows: [CardCollection.Entry] = []
    @State private var page: CardCollection?
    @State private var loaded: Query?
    @State private var loadingMore = false
    @State private var failure: String?
    @State private var retry = 0

    private struct Query: Equatable {
        let kind: CollectionKind
        let filter: String
        let search: String
        let marks: Int
        let progress: Int
        let retry: Int

        func sameScope(as current: Query) -> Bool {
            kind == current.kind && filter == current.filter && search == current.search
        }
    }

    private var query: Query {
        Query(kind: kind, filter: filter, search: search, marks: state.marks.revision,
              progress: state.progressVersion, retry: retry)
    }

    var body: some View {
        FormSection(title: title) {
            if let failure {
                Text(failure).foregroundStyle(.secondary)
                Button("Try Again") { retry += 1 }
            } else if let page, let loaded, loaded.sameScope(as: query) {
                if rows.isEmpty {
                    Text(page.emptyText).foregroundStyle(.secondary)
                } else {
                    if let quickId = page.quickId {
                        Button {
                            navigator.startSession(focus: SessionFocus(quickId: quickId, search: search))
                        } label: {
                            Label("Practise Collection · \(page.total)", systemImage: "play.fill")
                        }
                        .accessibilityIdentifier("collection.practice")
                        .disabled(loaded != query)
                    }
                    ForEach(rows) { entry in
                        CollectionRow(entry: entry) { selected = entry }
                    }
                    if rows.count < page.total {
                        Button("Load More · \(rows.count) of \(page.total)") {
                            loadingMore = true
                        }
                        .disabled(loadingMore || loaded != query)
                    }
                }
            } else {
                ProgressView()
            }
        }
        .task(id: query) {
            let requested = query
            loadingMore = false
            failure = nil
            // A changed mark can remove a row on any loaded page. Refresh the visible
            // prefix together, not the whole dictionary or just the page containing it.
            let visible = loaded?.sameScope(as: requested) == true ? rows.count : 0
            await load(requested, startingWith: [], through: visible)
        }
        .task(id: loadingMore) {
            guard loadingMore, loaded == query else { return }
            await load(query, startingWith: rows, through: rows.count + 1)
            loadingMore = false
        }
    }

    private func load(_ requested: Query, startingWith previous: [CardCollection.Entry], through count: Int) async {
        do {
            var entries = previous
            while !Task.isCancelled {
                let request: [String: JSONValue] = [
                    "kind": .string(requested.kind.rawValue), "filter": .string(requested.filter),
                    "search": .string(requested.search), "offset": JSONValue(entries.count), "limit": 60
                ]
                let result = try await state.engine.send("collections", request, as: CardCollection.self)
                guard !Task.isCancelled, requested == query else { return }
                entries += result.entries
                if entries.count >= count || entries.count >= result.total || result.entries.isEmpty {
                    rows = entries
                    page = result
                    loaded = requested
                    return
                }
            }
        } catch {
            if !Task.isCancelled, requested == query { failure = error.localizedDescription }
        }
    }
}

private struct CollectionRow: View {
    let entry: CardCollection.Entry
    let open: () -> Void

    var body: some View {
        HStack(spacing: 8) {
            Button(action: open) {
                VStack(alignment: .leading, spacing: 3) {
                    Text(verbatim: entry.text).font(.title3)
                    if !entry.reading.isEmpty && entry.reading != entry.text {
                        Text(verbatim: entry.reading).font(.callout)
                    }
                    if !entry.meaning.isEmpty { Text(verbatim: entry.meaning) }
                    if !entry.missText.isEmpty { Text(verbatim: entry.missText).font(.caption) }
                }
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("collection.entry." + entry.text)
            .accessibilityHint("Opens the card")
            CardMarkButtons(mark: entry.mark)
        }
    }
}

/// A word is looked up by engine ID even when its surface form is a single kanji.
struct DictionaryWordSheet: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    let id: String
    @State private var word: WordPresentation?
    @State private var failure: String?

    var body: some View {
        NavigationStack {
            Page {
                if let word {
                    WordCard(word: word, speak: state.speakIfAvailable)
                } else if let failure {
                    CenteredMessage(text: failure)
                } else {
                    ProgressView()
                }
            }
            .navigationTitle("Word")
            #if os(iOS)
            .navigationBarTitleDisplayMode(.inline)
            #endif
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    CloseButton { dismiss() }
                        .accessibilityIdentifier("word.close")
                }
                if let mark = word?.mark {
                    ToolbarItem(placement: .primaryAction) {
                        CardMarkButtons(mark: mark)
                    }
                }
            }
        }
        #if os(macOS)
        .frame(minWidth: 420, idealWidth: 460, minHeight: 420, idealHeight: 500)
        #endif
        .task(id: id) {
            do {
                word = try await state.engine.send("word.detail", ["id": .string(id)], as: WordPresentation.self)
            } catch {
                failure = error.localizedDescription
            }
        }
    }
}
