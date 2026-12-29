import SwiftUI

/// A single bounded page, never a native copy of the dictionary. The engine reports
/// how many matches exist beyond this page, including when Saved is active.
struct WordCatalogue: View {
    @Environment(\.dynamicTypeSize) private var textSize
    let cards: BrowseState
    @Binding var offset: Int
    let viewport: PageViewport
    let open: (String) -> Void

    var body: some View {
        GeometryReader { space in
            let width = min(820, space.size.width - 32)
            ScrollView {
                #if os(iOS)
                let spacing: CGFloat = 8
                #else
                let spacing: CGFloat = 0
                #endif
                LazyVStack(spacing: spacing) {
                    if cards.entries.isEmpty {
                        CenteredMessage(text: cards.emptyText)
                    } else {
                        ForEach(cards.entries) { entry in
                            CatalogueWordRow(entry: entry, columnWidth: columnWidth(for: width)) {
                                open(entry.id)
                            }
                            #if os(macOS)
                            Divider()
                            #endif
                        }
                        if cards.resultCount > CardQuery.pageSize {
                            pageControls
                        }
                    }
                }
                .frame(maxWidth: 820)
                .padding(.horizontal, 16)
                .padding(.bottom, 20)
                .frame(maxWidth: .infinity)
            }
            .pageViewport(viewport)
            .scrollDismissesKeyboard(.immediately)
            .accessibilityIdentifier("cards.words")
        }
    }

    private func columnWidth(for width: CGFloat) -> CGFloat? {
        width >= 610 && textSize <= .xLarge ? width * 0.22 : nil
    }

    private var pageControls: some View {
        HStack(spacing: 20) {
            Button {
                offset = max(0, offset - CardQuery.pageSize)
                viewport.reset()
            } label: {
                Label("Previous page", systemImage: "chevron.left").frame(minWidth: 44, minHeight: 44)
            }
            .disabled(offset == 0)
            .help("Previous page")

            Text("\(offset + 1)–\(offset + cards.entries.count) of \(cards.resultCount)")
                .monospacedDigit()
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)

            Button {
                offset += CardQuery.pageSize
                viewport.reset()
            } label: {
                Label("Next page", systemImage: "chevron.right").frame(minWidth: 44, minHeight: 44)
            }
            .disabled(offset + cards.entries.count >= cards.resultCount)
            .help("Next page")
        }
        .labelStyle(.iconOnly)
        .buttonStyle(.borderless)
        .padding(.top, 8)
    }
}

/// With narrow space the writing and translation stack; no line limit hides a long gloss.
private struct CatalogueWordRow: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.dynamicTypeSize) private var textSize
    let entry: CardCollection.Entry
    let columnWidth: CGFloat?
    let open: () -> Void

    var body: some View {
        let layout = textSize.isAccessibilitySize
            ? AnyLayout(VStackLayout(alignment: .leading, spacing: 0))
            : AnyLayout(HStackLayout(spacing: 8))
        layout {
            WordPeekButton(word: WordPeek(id: entry.id, text: entry.text, reading: entry.reading, meaning: entry.meaning), open: open) {
                description
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: false, vertical: true)
                    .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
                    .contentShape(Rectangle())
            }
            .accessibilityIdentifier("word.entry." + entry.text)
            .accessibilityValue(entry.strength?.formatted(.percent) ?? "")
            CardMarkButtons(mark: entry.mark, spacing: 8)
        }
        #if os(iOS)
        .padding(.leading, 14)
        .padding(.trailing, 6)
        .padding(.vertical, 10)
        .background(akarui.colors.surface, in: RoundedRectangle(cornerRadius: Radius.option, style: .continuous))
        #else
        .padding(.vertical, 6)
        #endif
    }

    @ViewBuilder
    private var description: some View {
        if let columnWidth {
            HStack(spacing: 12) {
                writing.frame(width: columnWidth, alignment: .leading)
                Text(verbatim: reading).foregroundStyle(.secondary)
                    .frame(width: columnWidth, alignment: .leading)
                Text(verbatim: entry.meaning).frame(maxWidth: .infinity, alignment: .leading)
                progress
            }
        } else {
            VStack(alignment: .leading, spacing: 4) {
                writing
                if !reading.isEmpty { Text(verbatim: reading).foregroundStyle(.secondary) }
                Text(verbatim: entry.meaning)
                progress
            }
        }
    }

    private var writing: some View {
        Text(verbatim: entry.text).font(.title3).foregroundStyle(akarui.colors.ink)
    }

    private var reading: String { entry.reading == entry.text ? "" : entry.reading }

    @ViewBuilder
    private var progress: some View {
        if let strength = entry.strength {
            ProgressView(value: strength)
                .progressViewStyle(.linear)
                .frame(width: 52)
                .accessibilityHidden(true)
        }
    }
}
