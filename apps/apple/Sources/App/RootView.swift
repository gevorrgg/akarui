import SwiftUI

/// The window: the opening message until the engine is ready, then the pages under the system tab
/// bar (Liquid Glass where the system has it; the content itself stays flat), with a study session
/// sliding over everything when one is running.
struct RootView: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    /// Not the environment's colour scheme: that follows the look the app chose, and after Light or
    /// Dark, Like my device kept the app in it until something else changed.
    @State private var device = DeviceColorScheme()
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        Group {
            if let appearance = state.appearance {
                shell
                    .environment(\.akarui, appearance)
                    .preferredColorScheme(appearance.colorScheme)
                    .tint(appearance.colors.controlTint)
                    .animation(appearance.animation(.easeInOut(duration: 0.32)), value: appearance)
            } else {
                OpeningView(startup: state.startup)
            }
        }
        .task {
            device.start()
            await state.start(deviceColorScheme: device.colorScheme)
            await state.syncInBackground()
        }
        .onChange(of: device.colorScheme) { _, colorScheme in
            state.useDeviceColorScheme(colorScheme)
        }
        .onChange(of: scenePhase) { _, phase in
            syncWhenLeaving(phase)
        }
    }

    private var shell: some View {
        @Bindable var navigator = navigator
        @Bindable var state = state

        return ZStack {
            // While a session runs it is the whole screen, also for VoiceOver and the keyboard.
            PagesView()
                .accessibilityHidden(navigator.study != nil)
                .disabled(navigator.study != nil)

            if let study = navigator.study {
                SessionScreen(request: study)
                    .transition(.move(edge: .trailing).combined(with: .opacity))
                    .zIndex(1)
                    .accessibilityAddTraits(.isModal)
            }
        }
        .animation(state.appearance?.animation(.easeOut(duration: 0.28)), value: navigator.study)
        .sheet(item: $navigator.openCharacter.asIdentifiable) { item in
            CharacterSheet(symbol: item.value)
        }
        .alert(problemTitle, isPresented: isShowingProblem, presenting: state.problem) { _ in
            Button("OK", role: .cancel) {}
        } message: { problem in
            Text(problem.reason)
        }
    }

    private var problemTitle: String {
        state.problem.map { "\($0.action) did not work" } ?? ""
    }

    private var isShowingProblem: Binding<Bool> {
        Binding(get: { state.problem != nil }, set: { isShown in if !isShown { state.problem = nil } })
    }

    /// Progress is written to the sync folder when the app goes to the background.
    private func syncWhenLeaving(_ phase: ScenePhase) {
        guard phase == .background, state.startup == .ready else {
            return
        }

        Task { await state.syncInBackground() }
    }
}

private struct PagesView: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif

    private var pages: [AppPage] {
        #if os(iOS)
        sizeClass == .compact ? AppPage.compactPages : AppPage.shownPages
        #else
        AppPage.shownPages
        #endif
    }

    var body: some View {
        @Bindable var navigator = navigator

        TabView(selection: $navigator.page) {
            ForEach(pages) { page in
                Tab(value: page) {
                    titled(pageContent(page), page)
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
        .background(SidebarWidth(width: 200))
        .background(FullScreenSoftTop())
        #else
        .onChange(of: pages) { _, pages in navigator.fitPages(pages) }
        .onAppear { navigator.fitPages(pages) }
        .sheet(item: $navigator.pageOverLearn) { page in
            pageContent(page)
                .environment(\.isOverLearn, true)
                .background(akarui.colors.page)
                .softWindowTop()
        }
        #endif
    }

    /// On the Mac the page's name is centred at the top of the window; Exercises names its own
    /// pages (its settings and kinds of exercises open inside it).
    @ViewBuilder
    private func titled(_ content: some View, _ page: AppPage) -> some View {
        #if os(macOS)
        if page == .exercises || page == .reading {
            content
        } else {
            content.pageTitle(page.title)
        }
        #else
        content
        #endif
    }

    @ViewBuilder
    private func pageContent(_ page: AppPage) -> some View {
        switch page {
        case .learn:
            #if os(macOS)
            LearnPage()
            #else
            CompactLearnStack()
            #endif
        case .cards: CardsPage()
        case .decks: DeckLibraryPage()
        case .reading: ReadingPage()
        case .exercises: ExercisesPage()
        case .progress:
            #if os(macOS)
            ProgressPage()
            #else
            NavigationStack {
                ProgressPage().navigationTitle("Progress")
            }
            #endif
        case .settings: SettingsPage()
        }
    }
}

#if os(macOS)
/// In full screen macOS 26 moves the toolbar into a window of its own, which covers the page with an
/// opaque background and the hard scroll edge (a band with a line under it). This makes that window
/// clear over the page, so that the toolbar floats over what scrolls under it as in a window, and
/// `softWindowTop` draws the haze there. It looks only for AppKit's views by name and changes
/// nothing when they are not there.
private struct FullScreenSoftTop: NSViewRepresentable {
    func makeNSView(context: Context) -> NSView {
        let view = WindowWatcher()
        let coordinator = context.coordinator
        view.movedToWindow = { [weak coordinator] in coordinator?.windowAppeared() }
        coordinator.observe(view)
        return view
    }

    /// Tells when it is put in a window, so that the sidebar's list is placed before it is first drawn.
    final class WindowWatcher: NSView {
        var movedToWindow: (() -> Void)?

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            if window != nil {
                movedToWindow?()
            }
        }
    }

    func updateNSView(_ nsView: NSView, context: Context) {}

    func makeCoordinator() -> Coordinator { Coordinator() }

    @MainActor final class Coordinator {
        nonisolated(unsafe) private var observers: [NSObjectProtocol] = []

        private weak var view: NSView?
        private weak var sidebarList: NSScrollView?
        /// Watches the list for AppKit putting its own inset back (it does on some updates, such as
        /// a new page's toolbar), to undo it at once, before the list is drawn a step too high.
        private var insetWatch: NSKeyValueObservation?
        nonisolated(unsafe) private var boundsWatch: NSObjectProtocol?

        func observe(_ view: NSView) {
            self.view = view
            let center = NotificationCenter.default
            for name in [NSWindow.didEnterFullScreenNotification, NSWindow.didUpdateNotification] {
                observers.append(center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
                    MainActor.assumeIsolated {
                        self?.placeSidebarPages()
                        Self.softenToolbarWindows()
                    }
                })
            }
            observers.append(center.addObserver(forName: NSWindow.willExitFullScreenNotification, object: nil, queue: .main) { _ in
                MainActor.assumeIsolated { Self.restoreSidebarTops() }
            })
        }

        deinit {
            observers.forEach(NotificationCenter.default.removeObserver)
            if let boundsWatch {
                NotificationCenter.default.removeObserver(boundsWatch)
            }
        }

        /// The sidebar's list may not be built yet when the window is: try now and on the next turns.
        func windowAppeared() {
            placeSidebarPages()
            DispatchQueue.main.async { [weak self] in
                self?.placeSidebarPages()
            }
        }

        /// How far the sidebar's first page sits below the top of the sidebar's list, the same in a
        /// window and in full screen (AppKit's own inset follows the toolbar, which differs between
        /// the two, so the pages would jump when the window goes full screen).
        private static let sidebarListTop: CGFloat = 64

        private var isPlacing = false

        private func placeSidebarPages() {
            guard !isPlacing else { return }
            isPlacing = true
            defer { isPlacing = false }

            if sidebarList == nil, let window = view?.window, let frame = window.contentView?.superview {
                sidebarList = Self.findSidebarList(in: frame, inSidebar: false)
                if let list = sidebarList {
                    watch(list)
                }
            }

            guard let list = sidebarList, list.contentInsets.top != Self.sidebarListTop || list.automaticallyAdjustsContentInsets else {
                return
            }

            let wasAtTop = list.contentView.bounds.origin.y <= -list.contentInsets.top + 1
            list.automaticallyAdjustsContentInsets = false
            list.contentInsets.top = Self.sidebarListTop
            if wasAtTop {
                list.contentView.scroll(to: NSPoint(x: 0, y: -Self.sidebarListTop))
                list.reflectScrolledClipView(list.contentView)
            }
        }

        private func watch(_ list: NSScrollView) {
            insetWatch = list.observe(\.contentInsets, options: [.new]) { [weak self] _, _ in
                MainActor.assumeIsolated { self?.placeSidebarPages() }
            }

            list.contentView.postsBoundsChangedNotifications = true
            boundsWatch = NotificationCenter.default.addObserver(forName: NSView.boundsDidChangeNotification, object: list.contentView, queue: nil) { [weak self] _ in
                MainActor.assumeIsolated {
                    self?.placeSidebarPages()
                }
            }
        }

        private static func findSidebarList(in view: NSView, inSidebar: Bool) -> NSScrollView? {
            let name = String(describing: type(of: view))
            let isSidebar = inSidebar || name == "NSContainerConcentricGlassEffectView"
            if isSidebar, let list = view as? NSScrollView, name == "ListCoreScrollView" {
                return list
            }

            for subview in view.subviews {
                if let list = findSidebarList(in: subview, inSidebar: isSidebar) {
                    return list
                }
            }

            return nil
        }

        /// The sidebar's inset from the window's edges, as AppKit keeps it at the sides and bottom.
        private static let sidebarInset: CGFloat = 8
        private static var movedSidebarTops: [Weak<NSLayoutConstraint>] = []

        private final class Weak<Object: AnyObject> {
            weak var object: Object?
            init(_ object: Object) { self.object = object }
        }

        /// Out of full screen the sidebar's glass goes back to where AppKit puts it.
        private static func restoreSidebarTops() {
            for constraint in movedSidebarTops.compactMap(\.object) where constraint.constant == -sidebarInset {
                constraint.constant = 0
            }
            movedSidebarTops = []
        }

        private static func softenToolbarWindows() {
            let isFullScreen = NSApp.windows.contains { $0.styleMask.contains(.fullScreen) }
            guard isFullScreen else { return }

            for window in NSApp.windows {
                if let frame = window.contentView?.superview {
                    hideHardEdge(in: frame)
                }
            }
        }

        private static func hideHardEdge(in view: NSView) {
            let name = String(describing: type(of: view))
            let parent = view.superview.map { String(describing: type(of: $0)) } ?? ""
            // The toolbar's backgrounds (over the page, and the second piece of sidebar glass over the
            // sidebar, whose edge showed as a line: the sidebar's own glass reaches the top under it),
            // the hard edges' bands and lines, and the main window's backdrop for them.
            let isHardBackdrop = name == "BackdropView" && parent == "HostingScrollView"

            // The sidebar's glass reaches the top of the screen in full screen, where the toolbar's
            // piece of glass (taken away above) would cover it; it keeps the window's inset there too.
            if name == "NSContainerConcentricGlassEffectView", let container = view.superview {
                for constraint in container.constraints where constraint.firstItem === container && constraint.secondItem === view && constraint.firstAttribute == .top && constraint.secondAttribute == .top && constraint.constant == 0 {
                    constraint.constant = -sidebarInset
                    movedSidebarTops.append(Weak(constraint))
                }
            }

            if name == "NSTitlebarBackgroundView" || name == "NSScrollPocket" || name == "NSTitlebarSeparatorView" || isHardBackdrop {
                if view.alphaValue != 0 {
                    view.alphaValue = 0
                }
                return
            }

            view.subviews.forEach(hideHardEdge)
        }
    }
}

/// The width of the window's sidebar. SwiftUI's sidebar tab view has no setting for it, so this
/// finds the split view AppKit builds for it and makes its sidebar column at least this wide; the
/// learner can still drag it wider.
private struct SidebarWidth: NSViewRepresentable {
    let width: CGFloat

    func makeNSView(context: Context) -> NSView {
        let view = NSView()
        DispatchQueue.main.async { widenSidebar(from: view) }
        #if DEBUG
        // `-AkaruiFullScreen YES` opens the window in full screen, so that it can be looked at in checks.
        if UserDefaults.standard.bool(forKey: "AkaruiFullScreen") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
                guard let window = view.window, !window.styleMask.contains(.fullScreen) else { return }
                NSApp.activate()
                window.toggleFullScreen(nil)
            }
        }
        #endif
        return view
    }

    func updateNSView(_ nsView: NSView, context: Context) {}

    private func widenSidebar(from view: NSView) {
        guard let content = view.window?.contentView,
              let splitView = Self.find(NSSplitView.self, in: content),
              let splitViewController = splitView.delegate as? NSSplitViewController,
              let sidebar = splitViewController.splitViewItems.first(where: { $0.behavior == .sidebar }) else {
            return
        }

        sidebar.minimumThickness = max(sidebar.minimumThickness, width)
        sidebar.maximumThickness = max(sidebar.maximumThickness, width)
        splitView.setPosition(width, ofDividerAt: 0)

    }

    private static func find<Found: NSView>(_ type: Found.Type, in view: NSView) -> Found? {
        if let found = view as? Found {
            return found
        }

        for subview in view.subviews {
            if let found = find(type, in: subview) {
                return found
            }
        }

        return nil
    }
}
#endif

private extension View {
    /// On iPhone the tab bar shrinks to the shown tab while the page is scrolled down, and comes back
    /// when it is scrolled up: the cards and decks get the whole screen.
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
/// Learn in a navigation stack of its own. On a narrow screen its bar holds the pages that are not
/// tabs there, Reading and Exercises, opened over it.
private struct CompactLearnStack: View {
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

/// The cards page has 字, "character", for its icon: clearer than any abstract symbol. It is a
/// template image (KanjiVG strokes), so tab bars and sidebars tint it like the system symbols.
struct PageLabel: View {
    let page: AppPage
    /// Whether the page is the one shown: the tab bar of iPhone draws the others grey.
    var isShown = false
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    @Environment(\.akarui) private var akarui
    #endif

    #if os(macOS)
    private static let sidebarCardsImage: NSImage = {
        let image = (NSImage(named: "CardsTab")?.copy() as? NSImage) ?? NSImage()
        image.size = NSSize(width: 14, height: 14)
        image.isTemplate = true
        return image
    }()
    #endif

    var body: some View {
        #if os(iOS)
        if sizeClass == .compact, let coloredImage {
            // The bottom tab bar draws a tab in black while it moves to it, and the tabs not shown in
            // black too, whatever tint it is given. Drawn in their colours already, the tabs not shown
            // are grey and the shown one in the accent colour, at every moment.
            Label {
                Text(page.title)
            } icon: {
                Image(uiImage: coloredImage)
            }
        } else {
            label
        }
        #else
        label
        #endif
    }

    #if os(iOS)
    private var coloredImage: UIImage? {
        let image = page.systemImage.flatMap { UIImage(systemName: $0) } ?? UIImage(named: "CardsTab")
        let color = isShown ? UIColor(akarui.colors.controlTint) : .secondaryLabel
        return image?.withTintColor(color, renderingMode: .alwaysOriginal)
    }
    #endif

    @ViewBuilder private var label: some View {
        if let systemImage = page.systemImage {
            Label(page.title, systemImage: systemImage)
                // The tab bar fills its symbols; outlined, they are lighter, as the drawn 字 of Cards is.
                .environment(\.symbolVariants, .none)
        } else {
            #if os(macOS)
            // The sidebar sizes an icon by its image's own size, not by a frame, and its symbols are
            // smaller than the 25-point tab bar artwork: so the image itself is made sidebar-sized.
            Label {
                Text(page.title)
            } icon: {
                Image(nsImage: Self.sidebarCardsImage)
            }
            #else
            Label(page.title, image: "CardsTab")
            #endif
        }
    }
}

/// Before the theme is known: a plain, calm page with the state of the opening.
private struct OpeningView: View {
    let startup: StartupState

    var body: some View {
        Text(message)
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
            .padding(32)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var message: String {
        if case .failed(let reason) = startup {
            return "Akarui could not start: \(reason)"
        }

        return "Getting ready…"
    }
}

/// A plain value made identifiable, for sheets driven by an optional string.
struct IdentifiableValue<Value: Hashable>: Identifiable {
    let value: Value
    var id: Value { value }
}

extension Binding where Value == String? {
    var asIdentifiable: Binding<IdentifiableValue<String>?> {
        Binding<IdentifiableValue<String>?>(
            get: { wrappedValue.map { IdentifiableValue(value: $0) } },
            set: { wrappedValue = $0?.value }
        )
    }
}

/// Light or dark as the device is set, whatever look the app shows: the app's own windows take on
/// the look it chose, so the system's is read where that choice does not reach.
@MainActor
@Observable
private final class DeviceColorScheme {
    private(set) var colorScheme: ColorScheme = .light
    @ObservationIgnored private var observation: Any?

    func start() {
        guard observation == nil else {
            return
        }

        #if os(macOS)
        // The app as a whole keeps the system's look; only its windows take the chosen one.
        colorScheme = Self.colorScheme(of: NSApplication.shared.effectiveAppearance)
        observation = NSApplication.shared.observe(\.effectiveAppearance) { [weak self] application, _ in
            MainActor.assumeIsolated {
                self?.colorScheme = Self.colorScheme(of: application.effectiveAppearance)
            }
        }
        #else
        // The scene keeps the system's look; the chosen one is set on its window.
        guard let scene = UIApplication.shared.connectedScenes.compactMap({ $0 as? UIWindowScene }).first else {
            return
        }
        colorScheme = Self.colorScheme(of: scene.traitCollection)
        observation = scene.registerForTraitChanges([UITraitUserInterfaceStyle.self]) { [weak self] (scene: UIWindowScene, _: UITraitCollection) in
            self?.colorScheme = Self.colorScheme(of: scene.traitCollection)
        }
        #endif
    }

    #if os(macOS)
    private static func colorScheme(of appearance: NSAppearance) -> ColorScheme {
        appearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua ? .dark : .light
    }
    #else
    private static func colorScheme(of traits: UITraitCollection) -> ColorScheme {
        traits.userInterfaceStyle == .dark ? .dark : .light
    }
    #endif
}
