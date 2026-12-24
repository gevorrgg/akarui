import SwiftUI

extension View {
    /// The top of a page whose content scrolls (Cards, Decks, Reading): its title, its search and
    /// the page's own controls (levels, filters) in one bar, with one haze of the page's colour
    /// behind it, so whatever scrolls under the bar fades away instead of being cut off at an edge.
    ///
    /// Where the pieces go:
    /// - Mac: the search in the top right corner of the window's toolbar (the window names the page);
    ///   the controls in the bar.
    /// - iPad (and iPhone with `titleLineOnPhone`): the bar starts with a title line, `title` in
    ///   large type with the search at its end, and the system's navigation bar is hidden.
    /// - iPhone otherwise: the system's large title and search field; the controls in the bar.
    ///
    /// The search is a round glass magnifying glass that grows into a field when tapped or clicked
    /// (or with ⌘F), and shrinks back when the learner taps or clicks anywhere else.
    ///
    /// - Parameters:
    ///   - title: The page's name, for the title line.
    ///   - search: The text typed into the search.
    ///   - prompt: What the empty search field suggests looking for.
    ///   - titleLineOnPhone: The title line on iPhone as well, where the page's controls need the
    ///     room a search field under the title would take.
    ///   - trailing: Something that belongs beside the search, such as a New button.
    ///   - controls: The page's own controls, under the title line.
    func pageHeader<Trailing: View, Controls: View>(
        title: String,
        search: Binding<String>,
        prompt: String,
        titleLineOnPhone: Bool = false,
        @ViewBuilder trailing: () -> Trailing,
        @ViewBuilder controls: () -> Controls
    ) -> some View {
        modifier(PageHeader(
            title: title, search: search, prompt: prompt, titleLineOnPhone: titleLineOnPhone,
            trailing: trailing(), controls: controls()
        ))
    }

    /// The same, with nothing beside the search.
    func pageHeader<Controls: View>(
        title: String,
        search: Binding<String>,
        prompt: String,
        titleLineOnPhone: Bool = false,
        @ViewBuilder controls: () -> Controls
    ) -> some View {
        pageHeader(title: title, search: search, prompt: prompt, titleLineOnPhone: titleLineOnPhone,
                   trailing: { EmptyView() }, controls: controls)
    }

    /// The same, with only the title and the search.
    func pageHeader(title: String, search: Binding<String>, prompt: String, titleLineOnPhone: Bool = false) -> some View {
        pageHeader(title: title, search: search, prompt: prompt, titleLineOnPhone: titleLineOnPhone,
                   trailing: { EmptyView() }, controls: { EmptyView() })
    }
}

private struct PageHeader<Trailing: View, Controls: View>: ViewModifier {
    let title: String
    @Binding var search: String
    let prompt: String
    let titleLineOnPhone: Bool
    let trailing: Trailing
    let controls: Controls
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    /// Counts the taps on the page; each closes the search.
    @State private var tapsElsewhere = 0
    #endif

    func body(content: Content) -> some View {
        #if os(macOS)
        content
            .headerBar(isShown: hasControls, appearance: akarui) { controlsWithHaze(reachesScreenTop: true) }
            .toolbar { SearchInToolbar(search: $search, prompt: prompt, trailing: trailing) }
        #else
        if hasTitleLine {
            content
                .simultaneousGesture(TapGesture().onEnded { tapsElsewhere += 1 })
                // Scrolling puts the keyboard away, and with it the open search, as a tap elsewhere does.
                .scrollDismissesKeyboard(.immediately)
                .toolbarVisibility(.hidden, for: .navigationBar)
                .headerBar(isShown: true, appearance: akarui) {
                    VStack(spacing: 0) {
                        titleLine
                        controls
                    }
                    .background(haze(reachesScreenTop: true))
                }
        } else {
            content
                .headerBar(isShown: hasControls, appearance: akarui) { controlsWithHaze(reachesScreenTop: false) }
                .searchable(text: $search, prompt: Text(prompt))
                .toolbar { ToolbarItem(placement: .primaryAction) { trailing } }
        }
        #endif
    }

    /// A page with nothing under its title needs no bar of its own.
    private var hasControls: Bool {
        Controls.self != EmptyView.self
    }

    private func controlsWithHaze(reachesScreenTop: Bool) -> some View {
        controls.background(haze(reachesScreenTop: reachesScreenTop))
    }

    /// The page's colour behind the bar, thinning out just below it. It reaches up to the top of
    /// the screen where nothing else covers what scrolls there; under the system's navigation bar on
    /// iPhone it stops at the bar, which has a haze of its own, and a large title drawn in the page.
    @ViewBuilder
    private func haze(reachesScreenTop: Bool) -> some View {
        if reachesScreenTop {
            PageHaze(color: akarui.colors.page).ignoresSafeArea(edges: .top)
        } else {
            PageHaze(color: akarui.colors.page)
        }
    }

    #if os(iOS)
    private var hasTitleLine: Bool {
        sizeClass == .regular || titleLineOnPhone
    }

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
            ExpandingSearchField(text: $search, prompt: prompt, closeRequests: tapsElsewhere)
                .frame(maxWidth: ExpandingSearchField.openWidth, alignment: .trailing)

            trailing
        }
        .padding(.horizontal, 20)
        .padding(.top, 4)
        .padding(.bottom, 8)
    }
    #endif
}

#if os(macOS)
/// The search, and what belongs beside it, in the top right corner of the window's toolbar.
private struct SearchInToolbar<Trailing: View>: ToolbarContent {
    @Binding var search: String
    let prompt: String
    let trailing: Trailing

    var body: some ToolbarContent {
        if #available(macOS 26, *) {
            // The field has glass of its own, so the toolbar's shared glass is not drawn behind it.
            ToolbarItem(placement: .primaryAction) { searchAndTrailing }
                .sharedBackgroundVisibility(.hidden)
        } else {
            ToolbarItem(placement: .primaryAction) { searchAndTrailing }
        }
    }

    private var searchAndTrailing: some View {
        HStack(spacing: 12) {
            ExpandingSearchField(text: $search, prompt: prompt)
                .frame(width: ExpandingSearchField.openWidth, alignment: .trailing)
            trailing
        }
    }
}
#endif

private extension View {
    /// Places the header's bar above the scrolling content when there is one to show; the content
    /// scrolls on under it into the bar's haze.
    ///
    /// - iOS 26: a system bar (`safeAreaBar`), under which the system's soft edge also fades the
    ///   content out.
    /// - Mac: a plain inset, drawn with the page. The system's bar is drawn apart from the page, and
    ///   in a window that is not the active one (the main window while Settings is in front) it took
    ///   on a new theme half a second after the page, so it jumped in view after the theme fade.
    ///   The Mac hides the system's soft edge anyway (`softWindowTop`); the bar's haze does its work.
    ///
    /// Either way the bar follows a new theme at once, without animating its colours.
    /// - Parameter appearance: The app's look, whose changes the bar follows at once.
    @ViewBuilder
    func headerBar(isShown: Bool, appearance: AkaruiAppearance, @ViewBuilder _ bar: () -> some View) -> some View {
        #if os(macOS)
        if isShown {
            safeAreaInset(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        } else {
            self
        }
        #else
        if !isShown {
            self
        } else if #available(iOS 26, *) {
            safeAreaBar(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        } else {
            safeAreaInset(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        }
        #endif
    }
}
