import SwiftUI

/// Open the dictionary entry by its engine identity, not its display text or a reading.
/// The surrounding navigation stack owns the back gesture and the library scroll position.
struct DictionaryWordPage: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    let id: String
    var allowsPractice = true
    let openCharacter: (String) -> Void
    @State private var word: WordPresentation?
    @State private var failure: String?

    private var compact: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    var body: some View {
        Page(maximumWidth: 500) {
            if let word {
                WordCard(word: word, speak: state.speakIfAvailable, openCharacter: openCharacter, compact: compact)
                if compact {
                    actions(for: word).labelStyle(.titleOnly)
                } else {
                    actions(for: word)
                }
                if !word.skills.isEmpty { progress(word.skills) }
            } else if let failure {
                CenteredMessage(text: failure)
            } else {
                LoadingIndicator()
            }
        }
        .softWindowTop()
        .revealDestination(ready: word != nil || failure != nil)
        .navigationTitle("Word")
        #if os(iOS)
        .navigationBarTitleDisplayMode(.inline)
        #endif
        .task(id: "\(id)|\(state.progressVersion)") { await loadWord() }
    }

    private func actions(for word: WordPresentation) -> some View {
        CenteredFlowLayout(spacing: 12, lineSpacing: 10) {
            if allowsPractice {
                Button {
                    navigator.startSession(focus: SessionFocus(wordId: id))
                } label: {
                    Label("Practise Word", systemImage: "play.fill")
                }
                .prominentAction()
            }
            AddWordToLesson(wordId: id, text: word.text)
        }
        .controlSize(.large)
        .frame(maxWidth: .infinity)
    }

    private func progress(_ skills: [WordPresentation.Skill]) -> some View {
        VStack(alignment: .leading, spacing: compact ? 6 : 10) {
            HairlineDivider()
            Heading("Learning progress")
            Grid(alignment: .leading, horizontalSpacing: 18, verticalSpacing: compact ? 6 : 10) {
                ForEach(skills, id: \.name) { skill in
                    GridRow {
                        Text(skill.name)
                        Text(skill.state).foregroundStyle(.secondary)
                    }
                    .accessibilityElement(children: .combine)
                }
            }
            .fixedSize(horizontal: false, vertical: true)
        }
    }

    private func loadWord() async {
        do {
            let entry = try await state.engine.send("word.detail", ["id": .string(id)], as: WordPresentation.self)
            guard !Task.isCancelled else { return }
            word = entry
            failure = nil
        } catch {
            if !Task.isCancelled { failure = error.localizedDescription }
        }
    }
}

/// Exam results already cover the app's main navigation stack. Show the same
/// scrollable detail there, without starting another session inside the exam.
struct DictionaryWordSheet: View {
    @Environment(\.dismiss) private var dismiss
    let id: String
    let allowsPractice: Bool
    @State private var path: [String] = []

    var body: some View {
        NavigationStack(path: $path) {
            DictionaryWordPage(id: id, allowsPractice: allowsPractice) { symbol in path.append(symbol) }
                .navigationDestination(for: String.self) { symbol in
                    CharacterSheet(symbol: symbol, isPage: true)
                }
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) {
                        CloseButton { dismiss() }
                            .keyboardShortcut(.cancelAction)
                            .accessibilityIdentifier("word.close")
                    }
                }
        }
        #if os(macOS)
        .background(MacNavigationFade(location: path, surface: .sheet))
        .frame(minWidth: 320, idealWidth: 460, maxWidth: 560, minHeight: 300, idealHeight: 480, maxHeight: 520)
        #endif
    }
}
