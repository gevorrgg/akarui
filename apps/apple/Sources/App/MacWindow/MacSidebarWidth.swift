#if os(macOS)
import AppKit

/// Follow the main window, not the content column. Only window-width crossings
/// can initiate a change; revealing the sidebar by hand cancels auto-restore.
@MainActor
final class MacSidebarWidth: NSObject {
    private weak var window: NSWindow?
    private var firstLayout = true
    // With the usual 208 pt sidebar, seven 72 pt cards plus gaps and margins
    // need 792 pt. Leave a small buffer and a 32 pt band for live resizing.
    static let initialWidth: CGFloat = 200
    private static let hideBelow: CGFloat = 800
    private static let restoreAt: CGFloat = 832

    var animateChanges = false
    var isStudying = false {
        didSet {
            if oldValue && !isStudying {
                DispatchQueue.main.async { [weak self] in self?.settleAfterStudy() }
            }
        }
    }

    private weak var splitView: NSSplitView?
    private weak var sidebar: NSSplitViewItem?
    private var visibilityObservation: NSKeyValueObservation?
    private var isNarrow = false
    private var hiddenForSpace = false
    private var savedAutosaveName: NSSplitView.AutosaveName?

    init?(window: NSWindow, split: NSSplitViewController) {
        guard let sidebar = split.splitViewItems.first(where: { $0.behavior == .sidebar }) else { return nil }
        self.window = window
        self.splitView = split.splitView
        self.sidebar = sidebar
        super.init()
        visibilityObservation = sidebar.observe(\.isCollapsed, options: [.new]) { [weak self] _, change in
            guard change.newValue == false else { return }
            // Reattaching autosave reloads saved frames. Let AppKit finish
            // changing the split first, then check the current visibility.
            DispatchQueue.main.async { [weak self] in self?.sidebarDidOpen() }
        }
        NotificationCenter.default.addObserver(self, selector: #selector(updateLayout),
                                               name: NSWindow.didResizeNotification, object: window)
        // Initial split constraints have to settle before a narrow launch can collapse.
        DispatchQueue.main.async { [weak self] in self?.updateLayout() }
    }

    private func settleAfterStudy() {
        guard !isStudying, let window, let splitView, let sidebar else { return }
        applyWidth(window.frame.width, sidebar: sidebar, splitView: splitView, animated: false)
    }

    @objc private func updateLayout() {
        guard !isStudying, let window, window.frame.width > 0, let sidebar, let splitView else { return }
        if firstLayout {
            firstLayout = false
            // SwiftUI configures the column before the first layout. Fix the
            // resizing policy afterwards, not while the split is being built.
            if !sidebar.isCollapsed { splitView.setPosition(Self.initialWidth, ofDividerAt: 0) }
            sidebar.canCollapseFromWindowResize = false
            sidebar.collapseBehavior = .preferResizingSiblingsWithFixedSplitView
            applyWidth(window.frame.width, sidebar: sidebar, splitView: splitView, animated: false)
            return
        }
        // During an interactive resize AppKit already animates the split. A second
        // animator reports a temporary wider window and undoes the user's drag.
        let animate = animateChanges && !window.inLiveResize
        applyWidth(window.frame.width, sidebar: sidebar, splitView: splitView, animated: animate)
    }

    private func applyWidth(_ width: CGFloat, sidebar: NSSplitViewItem, splitView: NSSplitView, animated: Bool) {
        if !isNarrow && width < Self.hideBelow {
            isNarrow = true
            guard !sidebar.isCollapsed else { return }
            // NSSplitView persists even programmatic collapses. Pause its own
            // autosave until the next reveal, including one via the native button.
            hiddenForSpace = true
            if let name = splitView.autosaveName {
                savedAutosaveName = name
                splitView.autosaveName = nil
            }
            setCollapsed(true, on: sidebar, animated: animated)
        } else if isNarrow && width >= Self.restoreAt {
            isNarrow = false
            if hiddenForSpace && sidebar.isCollapsed {
                setCollapsed(false, on: sidebar, animated: animated)
            }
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
#endif
