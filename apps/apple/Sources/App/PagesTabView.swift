import SwiftUI

/// The app's pages as tabs: a sidebar on the Mac and iPad, a tab bar at the bottom on iPhone.
/// On iPhone, Reading and Exercises are not tabs; they open over Learn from its bar.
struct PagesTabView: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #else
    @Environment(\.isCoveredBySession) private var isCoveredBySession
    #endif

    private var shownPages: [AppPage] {
        #if os(iOS)
        sizeClass == .compact ? AppPage.compactPages : AppPage.shownPages
        #else
        AppPage.shownPages
        #endif
    }

    var body: some View {
        @Bindable var navigator = navigator

        TabView(selection: $navigator.page) {
            ForEach(shownPages) { page in
                Tab(value: page) {
                    PageContent(page: page)
                        .titledOnTheMac(page)
                        .environment(\.isShownPage, navigator.page == page)
                        .slidesInWhenShown(page)
                        .background(akarui.colors.page)
                        .softWindowTop()
                } label: {
                    PageLabel(page: page, isShown: navigator.page == page)
                }
            }
        }
        .minimizesTabBarOnScroll()
        .tabViewStyle(.sidebarAdaptable)
        .characterPeekWindow()
        #if os(macOS)
        .background(MacSidebarWidth(width: 200))
        .background(MacFullScreenToolbarFix())
        .background(MacSidebarButtonHider(isHidden: isCoveredBySession))
        #else
        .onChange(of: shownPages) { _, pages in navigator.fitPages(pages) }
        .onAppear { navigator.fitPages(shownPages) }
        .sheet(item: $navigator.pageOverLearn) { page in
            PageContent(page: page)
                .environment(\.isOverLearn, true)
                .background(akarui.colors.page)
                .softWindowTop()
        }
        #endif
    }
}

/// What each page shows.
private struct PageContent: View {
    let page: AppPage

    var body: some View {
        switch page {
        case .learn:
            #if os(macOS)
            LearnPage()
            #else
            LearnPageWithMorePages()
            #endif
        case .cards:
            CardsPage()
        case .decks:
            DeckLibraryPage()
        case .reading:
            ReadingPage()
        case .exercises:
            ExercisesPage()
        case .progress:
            #if os(macOS)
            ProgressPage()
            #else
            NavigationStack {
                ProgressPage().navigationTitle("Progress").toolbarTitleDisplayMode(.inline)
            }
            #endif
        case .settings:
            SettingsPage()
        }
    }
}

private extension View {
    /// On the Mac the page's name is centred at the top of the window. Exercises and Reading name
    /// their own pages, as they open further pages inside themselves.
    @ViewBuilder
    func titledOnTheMac(_ page: AppPage) -> some View {
        #if os(macOS)
        if page == .exercises || page == .reading {
            self
        } else {
            pageTitle(page.title)
        }
        #else
        self
        #endif
    }

    /// On iPhone the tab bar shrinks to the shown tab while the page is scrolled down, and comes
    /// back when it is scrolled up: the cards and decks get the whole screen.
    @ViewBuilder
    func minimizesTabBarOnScroll() -> some View {
        #if os(iOS)
        if #available(iOS 26, *) {
            tabBarMinimizeBehavior(.onScrollDown)
        } else {
            self
        }
        #else
        self
        #endif
    }
}

#if os(iOS)
/// Learn in a navigation stack of its own. On a narrow screen its bar holds buttons for the pages
/// that are not tabs there, Reading and Exercises, which open over it.
private struct LearnPageWithMorePages: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.horizontalSizeClass) private var sizeClass

    var body: some View {
        NavigationStack {
            LearnPage()
                .navigationTitle("Learn")
                .toolbarTitleDisplayMode(.inline)
                .toolbar {
                    if sizeClass == .compact {
                        ToolbarItemGroup(placement: .topBarTrailing) {
                            ForEach(AppPage.pagesOpenedFromLearn) { page in
                                Button(page.title, systemImage: page.systemImage ?? "book") {
                                    navigator.pageOverLearn = page
                                }
                            }
                        }
                    }
                }
        }
    }
}
#endif
