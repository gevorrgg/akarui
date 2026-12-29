import SwiftUI

/// Stays outside the paragraph layout so choosing a span does not reflow the story.
struct ReadingSelectionBar: View {
    let passages: ReadingPassages
    let selection: PassageSelection
    let clear: () -> Void

    var body: some View {
        HStack(alignment: .top, spacing: 12) {
            ViewThatFits(in: .vertical) {
                translation.fixedSize(horizontal: false, vertical: true)
                ScrollView { translation }
            }
            .frame(maxHeight: 170)
            Button(action: clear) { Label("Clear Selection", systemImage: "xmark.circle.fill") }
                .labelStyle(.iconOnly)
                .buttonStyle(.borderless)
                .keyboardShortcut(.cancelAction)
        }
        .frame(maxWidth: 760)
        .padding()
        .frame(maxWidth: .infinity)
        .background(.regularMaterial)
    }

    private var translation: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(passages.excerpt(selection.range)).font(.headline)
            Text(passages.translation(selection.range) ?? "No offline translation for this selection.")
            Text("Select another word to adjust the range.").font(.caption).foregroundStyle(.secondary)
        }
        .textSelection(.enabled)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}
