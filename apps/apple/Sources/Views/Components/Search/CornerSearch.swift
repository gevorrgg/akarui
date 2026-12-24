import SwiftUI

extension View {
    /// Search as on the Mac: a round glass magnifying glass that grows into a field when tapped or
    /// clicked (or with ⌘F), and shrinks back when the learner taps or clicks anywhere else.
    ///
    /// Where it goes:
    /// - Mac: the top right corner of the window, in the toolbar;
    /// - iPad (and iPhone with `onPhoneToo`): at the end of the page's title line, which it then
    ///   draws itself, `title` in large type;
    /// - iPhone otherwise: the system's own search field, always under the title.
    func cornerSearch(title: String = "", text: Binding<String>, prompt: String, onPhoneToo: Bool = false) -> some View {
        modifier(CornerSearch(title: title, text: text, prompt: prompt, onPhoneToo: onPhoneToo, trailing: EmptyView()))
    }

    /// The same, with something after the search that belongs beside it, such as a New button.
    func cornerSearch<Trailing: View>(title: String = "", text: Binding<String>, prompt: String, onPhoneToo: Bool = false,
                                      @ViewBuilder trailing: () -> Trailing) -> some View {
        modifier(CornerSearch(title: title, text: text, prompt: prompt, onPhoneToo: onPhoneToo, trailing: trailing()))
    }
}

private struct CornerSearch<Trailing: View>: ViewModifier {
    let title: String
    @Binding var text: String
    let prompt: String
    /// The title line with the magnifying glass on iPhone as well, where the page's controls need
    /// the room a search field under the title would take.
    let onPhoneToo: Bool
    let trailing: Trailing
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    @Environment(\.akarui) private var akarui
    /// Counts the taps on the page; each closes the search.
    @State private var tapsElsewhere = 0
    #endif

    func body(content: Content) -> some View {
        #if os(macOS)
        if #available(macOS 26, *) {
            // The field has glass of its own, so the toolbar's shared glass is not drawn behind it.
            content.toolbar {
                ToolbarItem(placement: .primaryAction) { searchAndTrailing }
                    .sharedBackgroundVisibility(.hidden)
            }
        } else {
            content.toolbar {
                ToolbarItem(placement: .primaryAction) { searchAndTrailing }
            }
        }
        #else
        if sizeClass == .regular || onPhoneToo {
            content
                .simultaneousGesture(TapGesture().onEnded { tapsElsewhere += 1 })
                // Scrolling puts the keyboard away, and with it the open search, as a tap elsewhere does.
                .scrollDismissesKeyboard(.immediately)
                .toolbarVisibility(.hidden, for: .navigationBar)
                .safeAreaInset(edge: .top, spacing: 0) { titleLine }
        } else {
            content
                .searchable(text: $text, prompt: Text(prompt))
                .toolbar { ToolbarItem(placement: .primaryAction) { trailing } }
        }
        #endif
    }

    #if os(macOS)
    private var searchAndTrailing: some View {
        HStack(spacing: 12) {
            ExpandingSearchField(text: $text, prompt: prompt)
                .frame(width: ExpandingSearchField.openWidth, alignment: .trailing)
            trailing
        }
    }
    #else
    /// The page's large title, with the search and what follows it at the end of the same line.
    private var titleLine: some View {
        HStack(spacing: 12) {
            Text(title)
                .font(.largeTitle.bold())
                .foregroundStyle(akarui.colors.ink)
                .lineLimit(1)
                .fixedSize()
                .accessibilityAddTraits(.isHeader)

            Spacer(minLength: 16)

            // As wide as the line leaves room for, up to its usual width: narrower on a phone.
            ExpandingSearchField(text: $text, prompt: prompt, closeRequests: tapsElsewhere)
                .frame(maxWidth: ExpandingSearchField.openWidth, alignment: .trailing)

            trailing
        }
        .padding(.horizontal, 20)
        .padding(.top, 4)
        .padding(.bottom, 8)
        .background(akarui.colors.page)
    }
    #endif
}
