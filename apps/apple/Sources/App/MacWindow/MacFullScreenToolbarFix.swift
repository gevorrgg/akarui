#if os(macOS)
import AppKit
import SwiftUI

/// Two fixes to how AppKit draws the window's top, placed behind the pages as an invisible view.
///
/// 1. The sidebar's pages stay at the same height in a window and in full screen
///    (`SidebarListTopKeeper`).
/// 2. In full screen the toolbar floats over the page as it does in a window
///    (`FullScreenToolbarSoftener`).
///
/// Both look for AppKit's private views by class name, and change nothing when those are not there.
struct MacFullScreenToolbarFix: NSViewRepresentable {
    func makeNSView(context: Context) -> NSView {
        let view = WindowArrivalWatcher()
        let coordinator = context.coordinator
        view.whenPutInWindow = { [weak coordinator] in coordinator?.windowAppeared() }
        coordinator.startWatching(view)
        return view
    }

    func updateNSView(_ nsView: NSView, context: Context) {}

    func makeCoordinator() -> Coordinator { Coordinator() }

    /// Tells when it is put in a window, so the sidebar's list is placed before it is first drawn.
    final class WindowArrivalWatcher: NSView {
        var whenPutInWindow: (() -> Void)?

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            if window != nil {
                whenPutInWindow?()
            }
        }
    }

    /// Applies both fixes whenever the window updates or enters full screen, and undoes the
    /// full-screen one when it leaves.
    @MainActor
    final class Coordinator {
        nonisolated(unsafe) private var notificationObservers: [NSObjectProtocol] = []
        private let sidebarListTop = SidebarListTopKeeper()

        func startWatching(_ view: NSView) {
            sidebarListTop.view = view
            let center = NotificationCenter.default
            for name in [NSWindow.didEnterFullScreenNotification, NSWindow.didUpdateNotification] {
                notificationObservers.append(center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
                    MainActor.assumeIsolated {
                        self?.sidebarListTop.keepInPlace()
                        FullScreenToolbarSoftener.softenToolbarsIfFullScreen()
                    }
                })
            }
            notificationObservers.append(center.addObserver(forName: NSWindow.willExitFullScreenNotification, object: nil, queue: .main) { _ in
                MainActor.assumeIsolated { FullScreenToolbarSoftener.restoreSidebarGlass() }
            })
        }

        deinit {
            notificationObservers.forEach(NotificationCenter.default.removeObserver)
        }

        /// The sidebar's list may not be built yet when the window is: try now and on the next turn.
        func windowAppeared() {
            sidebarListTop.keepInPlace()
            DispatchQueue.main.async { [weak self] in
                self?.sidebarListTop.keepInPlace()
            }
        }
    }
}

/// Keeps the sidebar's first page at the same distance below the top of the sidebar, in a window
/// and in full screen. AppKit's own inset follows the toolbar, whose height differs between the two,
/// so the pages jumped when the window went full screen.
@MainActor
private final class SidebarListTopKeeper {
    /// How far the first page sits below the top of the sidebar's list.
    private static let listTopInset: CGFloat = 64

    weak var view: NSView?
    private weak var sidebarList: NSScrollView?
    /// Watches the list for AppKit putting its own inset back (it does on some updates, such as a
    /// new page's toolbar), to undo it at once, before the list is drawn a step too high.
    private var insetObservation: NSKeyValueObservation?
    nonisolated(unsafe) private var scrollObserver: NSObjectProtocol?
    /// Changing the inset reports a change itself; this keeps that from starting over.
    private var isChangingInset = false

    deinit {
        if let scrollObserver {
            NotificationCenter.default.removeObserver(scrollObserver)
        }
    }

    func keepInPlace() {
        guard !isChangingInset else {
            return
        }
        isChangingInset = true
        defer { isChangingInset = false }

        findSidebarListIfNeeded()
        guard let list = sidebarList, list.contentInsets.top != Self.listTopInset || list.automaticallyAdjustsContentInsets else {
            return
        }

        let wasScrolledToTop = list.contentView.bounds.origin.y <= -list.contentInsets.top + 1
        list.automaticallyAdjustsContentInsets = false
        list.contentInsets.top = Self.listTopInset
        if wasScrolledToTop {
            list.contentView.scroll(to: NSPoint(x: 0, y: -Self.listTopInset))
            list.reflectScrolledClipView(list.contentView)
        }
    }

    private func findSidebarListIfNeeded() {
        guard sidebarList == nil, let window = view?.window, let frameView = window.contentView?.superview else {
            return
        }
        sidebarList = Self.findSidebarList(in: frameView, isInsideSidebar: false)
        if let sidebarList {
            watchForChanges(of: sidebarList)
        }
    }

    private func watchForChanges(of list: NSScrollView) {
        insetObservation = list.observe(\.contentInsets, options: [.new]) { [weak self] _, _ in
            MainActor.assumeIsolated { self?.keepInPlace() }
        }

        list.contentView.postsBoundsChangedNotifications = true
        scrollObserver = NotificationCenter.default.addObserver(forName: NSView.boundsDidChangeNotification, object: list.contentView, queue: nil) { [weak self] _ in
            MainActor.assumeIsolated { self?.keepInPlace() }
        }
    }

    /// The list of pages inside the sidebar's glass.
    private static func findSidebarList(in view: NSView, isInsideSidebar: Bool) -> NSScrollView? {
        let className = AppKitViews.className(of: view)
        let isSidebar = isInsideSidebar || className == "NSContainerConcentricGlassEffectView"
        if isSidebar, let list = view as? NSScrollView, className == "ListCoreScrollView" {
            return list
        }
        for subview in view.subviews {
            if let list = findSidebarList(in: subview, isInsideSidebar: isSidebar) {
                return list
            }
        }
        return nil
    }
}

/// In full screen macOS 26 moves the toolbar into a window of its own, which covers the page with an
/// opaque background and a hard scroll edge (a band with a line under it). This makes that window
/// clear over the page, so the toolbar floats over what scrolls under it as in a window, and
/// `softWindowTop` draws the haze there instead.
@MainActor
private enum FullScreenToolbarSoftener {
    /// The sidebar's distance from the window's edges, as AppKit keeps it at the sides and bottom.
    private static let sidebarInset: CGFloat = 8
    private static var movedSidebarTopConstraints: [WeakReference<NSLayoutConstraint>] = []

    static func softenToolbarsIfFullScreen() {
        let isFullScreen = NSApp.windows.contains { $0.styleMask.contains(.fullScreen) }
        guard isFullScreen else {
            return
        }
        for window in NSApp.windows {
            if let frameView = window.contentView?.superview {
                hideHardEdges(in: frameView)
            }
        }
    }

    /// Out of full screen, the sidebar's glass goes back to where AppKit puts it.
    static func restoreSidebarGlass() {
        for constraint in movedSidebarTopConstraints.compactMap(\.object) where constraint.constant == -sidebarInset {
            constraint.constant = 0
        }
        movedSidebarTopConstraints = []
    }

    private static func hideHardEdges(in view: NSView) {
        let className = AppKitViews.className(of: view)

        if className == "NSContainerConcentricGlassEffectView" {
            keepSidebarGlassInsetAtTop(view)
        }
        if isHardEdge(view, className: className) {
            if view.alphaValue != 0 {
                view.alphaValue = 0
            }
            return
        }
        view.subviews.forEach(hideHardEdges)
    }

    /// The toolbar's backgrounds (over the page, and the second piece of glass over the sidebar,
    /// whose edge showed as a line: the sidebar's own glass reaches the top under it), the hard
    /// edges' bands and lines, and the main window's backdrop for them.
    private static func isHardEdge(_ view: NSView, className: String) -> Bool {
        let parentClassName = view.superview.map(AppKitViews.className(of:)) ?? ""
        let isHardBackdrop = className == "BackdropView" && parentClassName == "HostingScrollView"
        return className == "NSTitlebarBackgroundView"
            || className == "NSScrollPocket"
            || className == "NSTitlebarSeparatorView"
            || isHardBackdrop
    }

    /// In full screen the sidebar's glass reaches the top of the screen, where the toolbar's piece
    /// of glass (hidden above) would have covered it; this gives it the window's inset there too.
    private static func keepSidebarGlassInsetAtTop(_ sidebarGlass: NSView) {
        guard let container = sidebarGlass.superview else {
            return
        }
        for constraint in container.constraints where isTopConstraint(constraint, of: sidebarGlass, in: container) {
            constraint.constant = -sidebarInset
            movedSidebarTopConstraints.append(WeakReference(constraint))
        }
    }

    private static func isTopConstraint(_ constraint: NSLayoutConstraint, of view: NSView, in container: NSView) -> Bool {
        constraint.firstItem === container && constraint.secondItem === view
            && constraint.firstAttribute == .top && constraint.secondAttribute == .top
            && constraint.constant == 0
    }
}

/// Holds an object without keeping it alive.
private final class WeakReference<Object: AnyObject> {
    weak var object: Object?
    init(_ object: Object) { self.object = object }
}
#endif
