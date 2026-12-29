import SwiftUI

/// The reader: one text, paragraph by paragraph, with furigana over its words.
///
/// Clicking a word shows what it is and its kanji, each of which can be added to My list or opened.
/// The reader remembers where the learner was, and Mark as Read records the text as finished.
struct Reader: View {
    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let uid: String
    var hiraganaOnly = false
    #if os(macOS)
    var inLibrary = false
    @Environment(Navigator.self) private var navigator
    @Environment(\.isCoveredBySession) private var studying
    #endif
    let openCharacter: (String) -> Void

    @AppStorage("reading.furigana") private var furiganaModeName = FuriganaMode.newKanji.rawValue
    @AppStorage("reading.textSize") private var textSize = 20.0
    // A returning reader can render immediately. Keep its own copy through
    // the native Back animation, after the navigation history has been popped.
    @State private var presentedDocument: ReadingDocument?
    private var document: ReadingDocument? {
        presentedDocument ?? reading.retainedDocument(uid: uid, hiraganaOnly: hiraganaOnly)
    }
    @State private var problem: String?
    @State private var selection: PassageSelection?

    @ViewBuilder private var titledPage: some View {
        #if os(macOS)
        if inLibrary {
            // The window owns the title even while the reader is kept offscreen.
            page
        } else {
            page.navigationTitle(document?.summary.title ?? "")
        }
        #else
        page.navigationTitle(document?.summary.title ?? "")
        #endif
    }

    private var page: some View {
        Group {
            if let document {
                text(of: document)
            } else if let problem {
                ContentUnavailableView("This Text Cannot Be Opened", systemImage: "doc.questionmark", description: Text(problem))
            } else {
                LoadingIndicator()
            }
        }
        .background(akarui.colors.page)
        .softWindowTop()
    }

    var body: some View {
        titledPage
        .revealDestination(ready: document != nil || problem != nil)
        .toolbar {
            #if os(macOS)
            if inLibrary && showsToolbar {
                ToolbarItem(placement: .navigation) {
                    Button { navigator.readingPath.removeAll() } label: {
                        Label("Back", systemImage: "chevron.backward")
                    }
                    .keyboardShortcut("[", modifiers: .command)
                    .help("Back (⌘[)")
                }
            }
            #endif
            if showsToolbar {
                ReaderToolbar(
                    furiganaModeName: $furiganaModeName,
                    textSize: $textSize,
                    isFinished: isFinished,
                    isTextOpen: document != nil,
                    allowsFurigana: !hiraganaOnly,
                    toggleFinished: toggleFinished
                )
            }
        }
        #if os(iOS)
        // The text has the whole screen, as in Books.
        .toolbar(.hidden, for: .tabBar)
        #endif
        .task(id: PageRoute.text(uid, hiraganaOnly: hiraganaOnly)) { await openDocument() }
    }

    private var showsToolbar: Bool {
        #if os(macOS)
        !inLibrary || (navigator.page == .reading && !studying)
        #else
        true
        #endif
    }

    private var isFinished: Bool { reading.entry(uid)?.finishedAt != nil }

    private var furiganaMode: FuriganaMode { FuriganaMode(rawValue: furiganaModeName) ?? .newKanji }

    private func openDocument() async {
        do {
            let opened = try await reading.openDocument(uid: uid, hiraganaOnly: hiraganaOnly, engine: state.engine)
            guard !Task.isCancelled else { return }
            presentedDocument = opened
        } catch is CancellationError {
            return
        } catch {
            guard !Task.isCancelled else { return }
            problem = error.localizedDescription
        }
    }

    private func toggleFinished() {
        Task { await reading.setFinished(uid, !isFinished) }
    }

    private func text(of document: ReadingDocument) -> some View {
        ScrollViewReader { scroller in
            ScrollView {
                LazyVStack(alignment: .leading, spacing: textSize * 0.7) {
                    ReaderTextHeader(document: document, textSize: textSize)
                        .padding(.bottom, 12)

                    ReadingPractice(kanji: document.kanji, words: document.lemmas, initialWords: document.practiceWords)

                    ForEach(document.paragraphs) { paragraph in
                        ReaderParagraph(paragraph: paragraph, textSize: textSize, furiganaMode: furiganaMode,
                                        learner: reading.profile, openCharacter: openCharacter,
                                        selection: $selection, select: { selection = document.passages.select($0) })
                            .id(paragraph.id)
                    }

                    ReaderTextFooter(document: document, isFinished: isFinished, toggleFinished: toggleFinished)
                        .padding(.top, 32)
                }
                .scrollTargetLayout()
                .frame(maxWidth: 760, alignment: .leading)
                .padding(.horizontal, 32)
                .padding(.vertical, 24)
                .frame(maxWidth: .infinity)
                #if os(macOS)
                .clearReadingFocusOnBackgroundClick { selection = nil }
                #endif
            }
            .safeAreaInset(edge: .bottom, spacing: 0) {
                if showsToolbar, let selection {
                    ReadingSelectionBar(passages: document.passages, selection: selection) { self.selection = nil }
                }
            }
            .toolbarHaze()
            .modifier(ReaderPosition(uid: uid, scroller: scroller))
        }
    }
}

/// Only this modifier observes the top paragraph. Do not reconstruct the text,
/// its word gestures and furigana for every position crossed during a scroll.
private struct ReaderPosition: ViewModifier {
    @Environment(ReadingState.self) private var reading
    let uid: String
    let scroller: ScrollViewProxy
    /// The paragraph at the top of the screen, saved as the place to come back to.
    @State private var topParagraph: Int?
    @State private var hasRestoredPosition = false
    #if os(macOS)
    @State private var hover = ReaderHover()
    #endif

    func body(content: Content) -> some View {
        content
            .scrollPosition(id: $topParagraph, anchor: .top)
            #if os(macOS)
            .environment(\.readerHover, hover)
            .onScrollPhaseChange { _, phase in hover.setScrolling(phase != .idle) }
            .onDisappear { hover.reset() }
            #endif
            .onAppear { scrollToSavedPosition(scroller) }
            .onChange(of: topParagraph) { _, paragraph in
                guard let paragraph, hasRestoredPosition else {
                    return
                }
                reading.recordPosition(uid, paragraph: paragraph)
            }
    }

    /// Back where the learner last was, if they had read on.
    private func scrollToSavedPosition(_ scroller: ScrollViewProxy) {
        let savedParagraph = reading.savedParagraph(for: uid)
        if savedParagraph > 0 {
            scroller.scrollTo(savedParagraph, anchor: .top)
        }
        hasRestoredPosition = true
    }
}

/// Which furigana the reader shows.
enum FuriganaMode: String, CaseIterable, Identifiable {
    case all
    /// Only over kanji the learner has not made strong yet.
    case newKanji
    case none

    var id: String { rawValue }

    var label: String {
        switch self {
        case .all: "All"
        case .newKanji: "New Kanji"
        case .none: "None"
        }
    }
}

/// The reader's toolbar: the furigana mode and the text size (on iPhone and iPad in one menu, as in
/// Books), and Mark as Read.
private struct ReaderToolbar: ToolbarContent {
    @Binding var furiganaModeName: String
    @Binding var textSize: Double
    let isFinished: Bool
    let isTextOpen: Bool
    let allowsFurigana: Bool
    let toggleFinished: () -> Void

    var body: some ToolbarContent {
        #if os(macOS)
        if allowsFurigana {
            ToolbarItem(placement: .primaryAction) {
                furiganaPicker
                    .pickerStyle(.segmented)
                    .help("Furigana over every word, only over kanji you have not learned, or none")
            }
        }
        ToolbarItem(placement: .primaryAction) {
            textSizeButtons
                .help("Text size")
        }
        #else
        ToolbarItem(placement: .primaryAction) {
            Menu {
                textSizeButtons
                    .controlGroupStyle(.compactMenu)
                if allowsFurigana { furiganaPicker.pickerStyle(.inline) }
            } label: {
                Label("Text Options", systemImage: "textformat.size")
            }
            .menuActionDismissBehavior(.disabled)
        }
        #endif

        ToolbarItem(placement: .primaryAction) {
            MarkAsReadButton(isFinished: isFinished, toggleFinished: toggleFinished)
                .help(isFinished ? "You finished this text. Click to mark it unread." : "Record this text as read")
                .disabled(!isTextOpen)
        }
    }

    private var furiganaPicker: some View {
        Picker("Furigana", selection: $furiganaModeName) {
            ForEach(FuriganaMode.allCases) { mode in Text(mode.label).tag(mode.rawValue) }
        }
    }

    /// Text sizes from 14 to 36 points, in steps of 2.
    private var textSizeButtons: some View {
        ControlGroup {
            Button { textSize = max(14, textSize - 2) } label: { Label("Smaller Text", systemImage: "textformat.size.smaller") }
                .keyboardShortcut("-", modifiers: .command)
            Button { textSize = min(36, textSize + 2) } label: { Label("Larger Text", systemImage: "textformat.size.larger") }
                .keyboardShortcut("+", modifiers: .command)
        }
    }
}

/// "Mark as Read", or "Read" with a filled tick once the text is finished.
private struct MarkAsReadButton: View {
    let isFinished: Bool
    let toggleFinished: () -> Void

    var body: some View {
        Button(action: toggleFinished) {
            Label(isFinished ? "Read" : "Mark as Read", systemImage: isFinished ? "checkmark.circle.fill" : "checkmark.circle")
        }
    }
}

/// The text's title and subtitle, its level, author, length and categories.
private struct ReaderTextHeader: View {
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let document: ReadingDocument
    let textSize: Double

    private var summary: ReadingTextSummary { document.summary }

    private var details: String {
        // The source character count and author's original spelling are not part
        // of the hiragana projection. Full attribution remains in the source notes.
        let printed = !summary.isHiraganaEdition
        return [printed ? summary.author : nil, summary.titleEnglish, "\(summary.readingMinutes) min",
                printed ? "\(summary.characters.formatted()) characters" : nil]
            .compactMap { $0 }
            .joined(separator: " · ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(summary.title)
                .font(akarui.characterFont(size: textSize * 1.6))
                .foregroundStyle(akarui.colors.ink)
                .textSelection(.enabled)

            if let subtitle = summary.subtitle {
                Text(subtitle).font(akarui.characterFont(size: textSize)).foregroundStyle(.secondary)
            }

            HStack(spacing: 10) {
                LevelBadge(level: summary.level)
                Text(details).foregroundStyle(.secondary)
            }
            if summary.isHiraganaEdition {
                Text("Hiragana Only · Original level: \(summary.level.name)")
                    .font(.callout).foregroundStyle(.secondary)
            }

            if !document.categories.isEmpty {
                Text(document.categories.compactMap(reading.categoryName).joined(separator: " · "))
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
            if !document.passages.alignments.isEmpty {
                Text("Hold a word to translate a sentence.")
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
    }
}

/// After the text: Mark as Read, the translation if there is one, and where the text comes from.
private struct ReaderTextFooter: View {
    let document: ReadingDocument
    let isFinished: Bool
    let toggleFinished: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HairlineDivider()

            MarkAsReadButton(isFinished: isFinished, toggleFinished: toggleFinished)
                .prominentAction()
                .controlSize(.large)

            if let translation = document.translation {
                Text("Translation").font(.headline)
                Text(translation).textSelection(.enabled)
            }

            TextSourceNotes(provenance: document.provenance)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// The text's source, licence and level note, and, behind a disclosure, its edition and how it
/// was processed.
private struct TextSourceNotes: View {
    let provenance: ReadingProvenance
    @State private var isShowingEdition = false

    private var sourceLink: URL? {
        guard let url = URL(string: provenance.textUrl), url.scheme?.hasPrefix("http") == true else {
            return nil
        }
        return url
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Source").font(.headline)
            Text(provenance.attribution).textSelection(.enabled)
            Text(provenance.licence).foregroundStyle(.secondary).textSelection(.enabled)
            if let sourceLink {
                Link(provenance.sourceName, destination: sourceLink)
            }
            Text(provenance.difficultyNote).foregroundStyle(.secondary)
        }
        .font(.callout)

        DisclosureGroup("Edition and Processing", isExpanded: $isShowingEdition) {
            editionAndProcessing
                .padding(.top, 6)
                .frame(maxWidth: .infinity, alignment: .leading)
        }
        .font(.callout)
    }

    private var editionAndProcessing: some View {
        VStack(alignment: .leading, spacing: 6) {
            ForEach(provenance.publication.sorted(by: { $0.key < $1.key }), id: \.key) { key, value in
                if key != "colophon" {
                    Text("\(key): \(value)").font(.caption)
                }
            }

            if let colophon = provenance.publication["colophon"] {
                Text(colophon).font(.caption).textSelection(.enabled)
            }

            ForEach(provenance.processingNotes, id: \.self) { note in
                Text(note).font(.caption).foregroundStyle(.secondary)
            }

            Text("Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.")
                .font(.caption)
                .foregroundStyle(.secondary)
        }
    }
}
