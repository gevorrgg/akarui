import SwiftUI

extension View {
    /// The top of a page whose content scrolls (Cards, Decks, Reading): its title, its search and
    /// the page's own controls (levels, filters) in one bar, with one haze of the page's colour
    /// behind it, so whatever scrolls under the bar fades away instead of being cut off at an edge.
    ///
    /// The Mac uses the window toolbar. On iOS the same actions sit in a title line above
    /// the filters. Both budget space from the centre of the content outwards.
    ///
    /// The search is a round glass magnifying glass that grows into a field when tapped or clicked
    /// (or with ⌘F), and shrinks back when the learner taps or clicks anywhere else.
    ///
    /// - Parameters:
    ///   - title: The page's name, for the title line.
    ///   - search: The text typed into the search.
    ///   - prompt: What the empty search field suggests looking for.
    ///   - leading: A compact status or action at the leading edge of the content.
    ///   - trailing: Something that belongs beside the search, such as a New button.
    ///   - controls: The page's own controls, under the title line.
    func pageHeader<Leading: View, Trailing: View, Controls: View>(
        title: String,
        search: Binding<String>,
        prompt: String,
        @ViewBuilder leading: () -> Leading = { EmptyView() },
        @ViewBuilder trailing: () -> Trailing,
        @ViewBuilder controls: () -> Controls
    ) -> some View {
        modifier(PageHeader(
            title: title, search: search, prompt: prompt,
            leading: leading(), trailing: trailing(), controls: controls()
        ))
    }

    /// With a leading action, keep the title centred between equal, flexible side regions.
    func balancedPageHeader<Leading: View, Controls: View>(
        title: String, search: Binding<String>, prompt: String,
        @ViewBuilder leading: () -> Leading, @ViewBuilder controls: () -> Controls
    ) -> some View {
        modifier(PageHeader(
            title: title, search: search, prompt: prompt,
            leading: leading(), trailing: EmptyView(), controls: controls()
        ))
    }

    /// Reading has search, but no extra toolbar action or filters.
    func pageHeader(title: String, search: Binding<String>, prompt: String) -> some View {
        pageHeader(title: title, search: search, prompt: prompt, trailing: { EmptyView() }, controls: { EmptyView() })
    }
}

private struct PageHeader<Leading: View, Trailing: View, Controls: View>: ViewModifier {
    let title: String
    @Binding var search: String
    let prompt: String
    let leading: Leading
    let trailing: Trailing
    let controls: Controls
    @Environment(\.akarui) private var akarui
    @Environment(\.isCoveredBySession) private var isCoveredBySession
    #if os(macOS)
    @IsShownPage private var isShown: Bool
    @State private var columnWidth: CGFloat = 0
    @Environment(Navigator.self) private var navigator
    @Environment(\.sectionOwner) private var owner
    private var searchOpen: Binding<Bool> {
        Binding(get: { navigator.openSearchFields.contains(owner) }, set: { open in
            if open { navigator.openSearchFields.insert(owner) }
            else { navigator.openSearchFields.remove(owner) }
        })
    }

    /// AppKit moves the principal item if either toolbar wing is too wide. Budget for
    /// the measured text, the toolbar margins and a gap, even when the other wing is empty.
    private var wingWidth: CGFloat {
        let font = NSFont.preferredFont(forTextStyle: .headline)
        let titleWidth = (title as NSString).size(withAttributes: [.font: font]).width
        let marginAndGap: CGFloat = 36
        return max(ExpandingSearchField.closedWidth, floor((columnWidth - titleWidth) / 2) - marginAndGap)
    }

    private var fieldWidth: CGFloat {
        let otherAction = Trailing.self == EmptyView.self ? 0 : ExpandingSearchField.closedWidth + 12
        return max(ExpandingSearchField.closedWidth, min(ExpandingSearchField.openWidth, wingWidth - otherAction))
    }
    /// The Mac window has a minimum width but the user can widen the sidebar.
    private var searchBelowTitle: Bool { searchOpen.wrappedValue && fieldWidth < 112 }
    #else
    @State private var tapsElsewhere = 0
    #endif

    func body(content: Content) -> some View {
        #if os(macOS)
        content
            .headerBar(appearance: akarui) { controlsWithHaze }
            .onGeometryChange(for: CGFloat.self) { $0.size.width } action: {
                columnWidth = $0
            }
            .toolbar {
                if isShown && !isCoveredBySession {
                    if Leading.self != EmptyView.self {
                        if #available(macOS 26, *) {
                            ToolbarItem(placement: .navigation) { leading.frame(maxWidth: wingWidth, alignment: .leading) }
                                .sharedBackgroundVisibility(.hidden)
                        } else {
                            ToolbarItem(placement: .navigation) { leading.frame(maxWidth: wingWidth, alignment: .leading) }
                        }
                    }
                    SearchInToolbar(search: $search, prompt: prompt, trailing: trailing, width: fieldWidth,
                                    isOpen: searchOpen, searchBelowTitle: searchBelowTitle)
                }
            }
        #else
        content
            .modifier(TabBodyMotion())
            .simultaneousGesture(TapGesture().onEnded { tapsElsewhere += 1 })
            .scrollDismissesKeyboard(.immediately)
            .toolbarVisibility(.hidden, for: .navigationBar)
            .headerBar(appearance: akarui) {
                VStack(spacing: 0) {
                    LibraryTitleLine(title: title, search: $search, prompt: prompt, closeRequests: tapsElsewhere,
                                     leading: leading, trailing: trailing)
                    controls
                }
                .background(PageHaze(color: akarui.colors.page).ignoresSafeArea(edges: .top))
            }
        #endif
    }

    #if os(macOS)
    private var controlsWithHaze: some View {
        VStack(spacing: 0) {
            if isShown && !isCoveredBySession && searchBelowTitle {
                ExpandingSearchField(text: $search, prompt: prompt, isOpen: searchOpen,
                                     expandedWidth: max(ExpandingSearchField.closedWidth, columnWidth - 32))
                    .padding(.bottom, 8)
            }
            controls
        }
        .background(PageHaze(color: akarui.colors.page).ignoresSafeArea(edges: .top))
    }
    #endif
}

#if os(macOS)
/// The search, and what belongs beside it, in the top right corner of the window's toolbar.
private struct SearchInToolbar<Trailing: View>: ToolbarContent {
    @Binding var search: String
    let prompt: String
    let trailing: Trailing
    let width: CGFloat
    @Binding var isOpen: Bool
    let searchBelowTitle: Bool

    var body: some ToolbarContent {
        // Give each action its own toolbar item. Otherwise AppKit uses the first
        // control's accessibility label for both Search and New Lesson.
        if !searchBelowTitle {
            if #available(macOS 26, *) {
                ToolbarItem(placement: .primaryAction) { field }
                    .sharedBackgroundVisibility(.hidden)
            } else {
                ToolbarItem(placement: .primaryAction) { field }
            }
        }
        if Trailing.self != EmptyView.self {
            if #available(macOS 26, *) {
                ToolbarItem(placement: .primaryAction) { trailing }
                    .sharedBackgroundVisibility(.hidden)
            } else {
                ToolbarItem(placement: .primaryAction) { trailing }
            }
        }
    }

    private var field: some View {
        ExpandingSearchField(text: $search, prompt: prompt, isOpen: $isOpen, expandedWidth: width)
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
    func headerBar(appearance: AkaruiAppearance, @ViewBuilder _ bar: () -> some View) -> some View {
        #if os(macOS)
        safeAreaInset(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        #else
        if #available(iOS 26, *) {
            safeAreaBar(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        } else {
            safeAreaInset(edge: .top, spacing: 0) { bar().animation(nil, value: appearance) }
        }
        #endif
    }
}
