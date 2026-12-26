#if os(macOS)
import AppKit
import SwiftUI

/// Follow the main window, not the content column: hiding the sidebar makes the
/// column wider and must never immediately trigger the opposite transition.
struct MacSidebarWidth: NSViewRepresentable {
    let width: CGFloat
    @Environment(\.isCoveredBySession) private var isStudying
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.akarui) private var appearance

    func makeNSView(context: Context) -> WindowObserver {
        let view = WindowObserver()
        view.minimumWidth = width
        #if DEBUG
        openInFullScreenForChecks(view)
        #endif
        return view
    }

    func updateNSView(_ view: WindowObserver, context: Context) {
        view.animateChanges = appearance.usesAnimations && !reduceMotion
        view.isStudying = isStudying
    }

    /// Keep SwiftUI's existing split view and toolbar command. Only window-width
    /// crossings can initiate a change; opening the pane by hand cancels our restore.
    final class WindowObserver: NSView {
        // With the usual 208 pt sidebar, seven 72 pt cards plus gaps and margins
        // need 792 pt. Leave a small buffer and a 32 pt band for live resizing.
        private static let hideBelow: CGFloat = 800
        private static let restoreAt: CGFloat = 832

        var minimumWidth: CGFloat = 0
        var animateChanges = false
        var isStudying = false {
            didSet {
                if oldValue && !isStudying {
                    DispatchQueue.main.async { [weak self] in self?.updateLayout() }
                }
            }
        }

        private weak var splitView: NSSplitView?
        private weak var sidebar: NSSplitViewItem?
        private var visibilityObservation: NSKeyValueObservation?
        private var isNarrow = false
        private var hiddenForSpace = false
        private var savedAutosaveName: NSSplitView.AutosaveName?

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            let center = NotificationCenter.default
            center.removeObserver(self, name: NSWindow.didResizeNotification, object: nil)
            guard let window else { return }
            center.addObserver(self, selector: #selector(windowResized), name: NSWindow.didResizeNotification, object: window)
            // SwiftUI installs the sidebar when it mounts the tab view.
            DispatchQueue.main.async { [weak self] in self?.updateLayout() }
        }

        @objc private func windowResized() {
            updateLayout()
        }

        private func updateLayout() {
            guard !isStudying, let window, window.frame.width > 0 else { return }
            let firstLayout = sidebar == nil
            if firstLayout { connect(to: window) }
            guard let sidebar, let splitView else { return }

            if !isNarrow && window.frame.width < Self.hideBelow {
                isNarrow = true
                guard !sidebar.isCollapsed else { return }
                // NSSplitView persists even programmatic collapses. Pause its own
                // autosave until the next reveal, including one via the native button.
                hiddenForSpace = true
                if let name = splitView.autosaveName {
                    savedAutosaveName = name
                    splitView.autosaveName = nil
                }
                setCollapsed(true, on: sidebar, animated: animateChanges && !firstLayout)
            } else if isNarrow && window.frame.width >= Self.restoreAt {
                isNarrow = false
                if hiddenForSpace && sidebar.isCollapsed {
                    setCollapsed(false, on: sidebar, animated: animateChanges)
                }
            }
        }

        private func connect(to window: NSWindow) {
            guard let content = window.contentView,
                  let splitView = AppKitViews.first(NSSplitView.self, in: content),
                  let controller = splitView.delegate as? NSSplitViewController,
                  let sidebar = controller.splitViewItems.first(where: { $0.behavior == .sidebar }) else { return }

            self.splitView = splitView
            self.sidebar = sidebar
            sidebar.minimumThickness = max(sidebar.minimumThickness, minimumWidth)
            sidebar.maximumThickness = max(sidebar.maximumThickness, minimumWidth)
            if !sidebar.isCollapsed {
                splitView.setPosition(minimumWidth, ofDividerAt: 0)
            }
            // Otherwise AppKit can reverse our change as a live resize ends,
            // or grow the window by the sidebar's width when it reopens.
            sidebar.canCollapseFromWindowResize = false
            sidebar.collapseBehavior = .preferResizingSiblingsWithFixedSplitView
            visibilityObservation = sidebar.observe(\.isCollapsed, options: [.new]) { [weak self] _, change in
                guard change.newValue == false else { return }
                // Reattaching autosave reloads saved frames. Let AppKit finish
                // changing the split first, then check the current visibility.
                DispatchQueue.main.async { [weak self] in self?.sidebarDidOpen() }
            }
        }

        private func sidebarDidOpen() {
            guard hiddenForSpace, sidebar?.isCollapsed == false else { return }
            hiddenForSpace = false
            if let savedAutosaveName {
                splitView?.autosaveName = savedAutosaveName
                self.savedAutosaveName = nil
            }
        }

        private func setCollapsed(_ collapsed: Bool, on sidebar: NSSplitViewItem, animated: Bool) {
            if animated {
                sidebar.animator().isCollapsed = collapsed
            } else {
                sidebar.isCollapsed = collapsed
            }
        }
    }

    #if DEBUG
    /// `-AkaruiFullScreen YES` opens the window in full screen, so that it can be looked at in checks.
    private func openInFullScreenForChecks(_ view: NSView) {
        guard UserDefaults.standard.bool(forKey: "AkaruiFullScreen") else {
            return
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            guard let window = view.window, !window.styleMask.contains(.fullScreen) else {
                return
            }
            NSApp.activate()
            window.toggleFullScreen(nil)
        }
    }
    #endif
}

/// Finding AppKit's own views inside a window.
@MainActor
enum AppKitViews {
    /// The first view of the given class, searching depth first.
    static func first<Found: NSView>(_ type: Found.Type, in view: NSView) -> Found? {
        if let found = view as? Found {
            return found
        }
        for subview in view.subviews {
            if let found = first(type, in: subview) {
                return found
            }
        }
        return nil
    }

    /// AppKit's private class name of a view, such as "NSToolbarPlatterView".
    static func className(of view: NSView) -> String {
        String(describing: type(of: view))
    }
}
#endif
