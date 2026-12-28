import SwiftUI

/// The row already carries everything needed for a preview. No dictionary request or
/// navigation closure has to stay alive if the row is filtered away during the hold.
struct WordPeek: Hashable {
    let id: String
    let text: String
    let reading: String
    let meaning: String
}

/// Only the text side of the row participates. The two mark buttons are separate
/// siblings, so even a sustained press on a mark cannot open a word.
struct WordPeekButton<Label: View>: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var hovering = false
    let word: WordPeek
    let open: () -> Void
    @ViewBuilder let label: Label

    var body: some View {
        Button {
            if peek?.shouldOpen(.word(word)) ?? true { open() }
        } label: {
            label
                .padding(.vertical, 3)
                .padding(.horizontal, 8)
                .background(akarui.colors.ink.opacity(hovering ? 0.06 : 0), in: RoundedRectangle(cornerRadius: 8))
                .contentShape(Rectangle())
                .onHover { hovering = $0 }
                .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.12)), value: hovering)
        }
        .buttonStyle(PeekButtonStyle(word: word))
        .accessibilityHint("Open the word, or hold for a preview")
        .accessibilityAction(named: "Preview Word") {
            // VoiceOver announces the same information without requiring a timed hold.
            let reading = word.reading == word.text ? "" : word.reading
            let description = [word.text, reading, word.meaning].filter { !$0.isEmpty }.joined(separator: ", ")
            AccessibilityNotification.Announcement(description).post()
        }
    }
}

/// A held preview is read-only: releasing returns to the row, tapping it opens the full card.
struct WordPeekCard: View {
    @Environment(\.akarui) private var akarui
    let word: WordPeek

    var body: some View {
        VStack(spacing: 12) {
            JapaneseText(word.text, size: 42)
                .lineLimit(2)
                .minimumScaleFactor(0.55)
            if !word.reading.isEmpty && word.reading != word.text {
                Text(verbatim: word.reading).font(.title3).foregroundStyle(akarui.colors.muted)
                    .lineLimit(2)
                    .minimumScaleFactor(0.75)
            }
            if !word.meaning.isEmpty {
                Text(verbatim: word.meaning)
                    .font(.headline)
                    .foregroundStyle(akarui.colors.ink)
                    .minimumScaleFactor(0.8)
            }
        }
        .multilineTextAlignment(.center)
        .padding(20)
        .frame(maxWidth: 340)
        .modifier(PeekSurface())
        .accessibilityIdentifier("word.preview")
    }
}
