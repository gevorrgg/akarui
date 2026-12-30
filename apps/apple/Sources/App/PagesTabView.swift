import SwiftUI
#if os(iOS)
import Observation
import UIKit
#endif

/// Both tab presentations share the same selection and navigation stacks. Only the
/// sidebar substitutes a personal header for the last tab's regular label.
struct PagesTabView: View {
    @State private var detailWidth: CGFloat?
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    #if os(macOS)
    @Environment(\.isCoveredBySession) private var studying
    #else
    @State private var sidebar = TabletSidebar()
    #endif

    @State private var browsers: PageBrowsers

    init(state: AppState) {
        _browsers = State(initialValue: PageBrowsers(state: state))
    }

    var body: some View {
        navigation
            .exerciseCatalogue(browsers: browsers, active: navigator.page == .profile)
            .readingLibrary(browser: browsers.reading, active: navigator.page == .reading)
            .characterPeekWindow(columnWidth: detailWidth)
            .onChange(of: state.libraryScript) { previous, current in
                browsers.cards.changeScript(in: state, from: previous, to: current)
                navigator.cardsPath = []
            }
    }

    @ViewBuilder private var navigation: some View {
        #if os(macOS)
        // A hidden macOS Tab cannot be selected, even programmatically. A real split view
        // lets the Profile header select its own destination without a duplicate list row.
        NavigationSplitView {
            // Keep the personal row in the same scroll view: AppKit reserves the
            // toolbar inset once, above the avatar, never a second time above Learn.
            List(selection: sidebarSelection) {
                ProfileSidebarButton(state: state, navigator: navigator, appearance: akarui)
                    .background(MacSidebarInset())
                    .tag(AppPage.profile)
                ForEach(AppPage.studyPages) { page in
                    PageLabel(page: page).tag(page)
                }
            }
            .listStyle(.sidebar)
            .toolbar(removing: studying ? .sidebarToggle : nil)
            // Changing a List selection implicitly pops the detail stack. Bind a
            // fresh selection context when restoring a workspace with a history.
            .id(navigator.sidebarContext)
            .navigationSplitViewColumnWidth(min: MacSidebarWidth.initialWidth, ideal: MacSidebarWidth.initialWidth, max: 440)
        } detail: {
            PageNavigation(page: navigator.page, browsers: browsers)
                .onGeometryChange(for: CGFloat.self) { $0.size.width } action: { width in
                    if width > 0 { detailWidth = width }
                }
        }
        .background(MacWindowBridge())
        .background(MacNavigationFade(location: navigator.location))
        #else
        @Bindable var navigator = navigator
        let profileHeader = ProfileSidebarButton(state: state, navigator: navigator, appearance: akarui,
                                                 onSelection: sidebar.closeIfOverlapping)
        TabView(selection: $navigator.page) {
            ForEach(AppPage.studyPages) { page in
                Tab(value: page) {
                    content(for: page)
                } label: {
                    PageLabel(page: page)
                }
            }
            Tab(value: AppPage.profile) {
                content(for: .profile)
            } label: {
                PageLabel(page: .profile)
            }
            .customizationID("profile")
            .defaultVisibility(sidebar.showingHeader ? .hidden : .visible, for: .sidebar)
        }
        .minimizesTabBarOnScroll()
        .tabViewStyle(.sidebarAdaptable)
        .tabViewSidebarHeader {
            // A tab permanently hidden in the sidebar is *also* removed from iPad's
            // top bar. Substitute the profile row only while its header is on screen.
            profileHeader
                .onAppear { sidebar.showingHeader = true }
                .onDisappear { sidebar.showingHeader = false }
        }
        #endif
    }

    #if os(macOS)
    /// All five rows use the same native selection. Ignore transient deselection
    /// when AppKit moves the sidebar between the window and full screen.
    private var sidebarSelection: Binding<AppPage?> {
        Binding(get: { navigator.page }, set: { page in
            if let page { navigator.page = page }
        })
    }
    #else
    private func content(for page: AppPage) -> some View {
        PageNavigation(page: page, browsers: browsers)
            .modifier(PageEntrance(page: page))
            .background(TabControllerReader(sidebar: sidebar, muted: akarui.colors.muted))
    }
    #endif
}

private extension View {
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
/// The custom sidebar header is a button, not a UITab. Unlike a system row it must
/// dismiss a transient overlay itself, without collapsing a pinned wide sidebar.
@MainActor @Observable
private final class TabletSidebar {
    @ObservationIgnored private weak var controller: UITabBarController?
    @ObservationIgnored private var appliedTint: Color?

    func attach(_ controller: UITabBarController, muted: Color) {
        if controller !== self.controller || appliedTint != muted {
            self.controller = controller
            appliedTint = muted
            // iPadOS switches between a top strip, a sidebar and compact tabs.
            // Its layout-specific system fonts and tints already adapt to each mode.
            if controller.traitCollection.userInterfaceIdiom == .phone {
                styleMobileTabs(controller.tabBar, muted: UIColor(muted))
            }
        }
        if #available(iOS 26, *), controller.traitCollection.userInterfaceIdiom == .phone {
            PhoneTabIcon.configureSelection(in: controller)
        }
        updateProfileTab()
    }

    var showingHeader = false {
        didSet { updateProfileTab() }
    }

    /// Only the resting tint belongs to the palette. UIKit owns the moving selection.
    private func styleMobileTabs(_ bar: UITabBar, muted: UIColor) {
        func styled(_ appearance: UITabBarAppearance) -> UITabBarAppearance {
            let layouts = [appearance.stackedLayoutAppearance, appearance.inlineLayoutAppearance,
                           appearance.compactInlineLayoutAppearance]
            for layout in layouts {
                let size: CGFloat = layout === appearance.stackedLayoutAppearance ? 11 : 12
                layout.normal.iconColor = muted
                layout.normal.titleTextAttributes[.foregroundColor] = muted
                layout.normal.titleTextAttributes[.font] = UIFont.systemFont(ofSize: size, weight: .light)
                layout.selected.titleTextAttributes[.font] = UIFont.systemFont(ofSize: size, weight: .medium)
                if layout === appearance.stackedLayoutAppearance, bar.traitCollection.userInterfaceIdiom == .phone {
                    let inset = UIOffset(horizontal: 0, vertical: -1)
                    layout.normal.titlePositionAdjustment = inset
                    layout.selected.titlePositionAdjustment = inset
                }
            }
            return appearance
        }

        bar.standardAppearance = styled(bar.standardAppearance)
        if let edge = bar.scrollEdgeAppearance { bar.scrollEdgeAppearance = styled(edge) }
        bar.unselectedItemTintColor = muted
    }

    /// SwiftUI's customization is a default preference rather than a live presentation
    /// switch. Change visibility on the existing UITab, retaining its controller and stack.
    private func updateProfileTab() {
        guard let controller,
              let profile = controller.tabs.first(where: { $0.identifier == "profile" || $0.title == AppPage.profile.title }),
              profile.isHidden != showingHeader else { return }
        profile.isHidden = showingHeader
    }

    func closeIfOverlapping() {
        guard let controller, !controller.sidebar.isHidden else { return }
        let visibleWidth: CGFloat
        if #available(iOS 26, *) {
            visibleWidth = controller.contentLayoutGuide.layoutFrame.width
        } else if let selected = controller.selectedViewController?.view {
            visibleWidth = selected.safeAreaLayoutGuide.layoutFrame.width
        } else {
            return
        }
        if visibleWidth >= controller.view.safeAreaLayoutGuide.layoutFrame.width - 1 {
            controller.sidebar.isHidden = true
        }
    }
}

/// UIKit exposes the enclosing tab controller directly to a child controller; no
/// view-hierarchy search, gesture recognizer or interception of the system delegate.
private struct TabControllerReader: UIViewControllerRepresentable {
    let sidebar: TabletSidebar
    let muted: Color

    func makeUIViewController(context: Context) -> Reader {
        let reader = Reader()
        reader.sidebar = sidebar
        return reader
    }

    func updateUIViewController(_ controller: Reader, context: Context) {
        controller.muted = muted
        controller.applyAppearance()
    }

    final class Reader: UIViewController {
        weak var sidebar: TabletSidebar?
        var muted: Color = .secondary

        func applyAppearance() {
            if let tabBarController { sidebar?.attach(tabBarController, muted: muted) }
        }

        override func viewDidAppear(_ animated: Bool) {
            super.viewDidAppear(animated)
            applyAppearance()
        }

        override func viewSafeAreaInsetsDidChange() {
            super.viewSafeAreaInsetsDidChange()
            applyAppearance()
        }
    }
}
#endif
