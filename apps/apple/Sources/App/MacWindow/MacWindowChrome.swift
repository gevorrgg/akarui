#if os(macOS)
import AppKit

/// AppKit re-parents the toolbar during full-screen zoom. Only follow the main
/// window and its own toolbar; never modify the Settings window or a theme cover.
@MainActor
final class MacWindowChrome: NSObject {
    private weak var window: NSWindow?
    private let shadows = MacToolbarShadows()
    private var returningToWindow = false

    func attach(to window: NSWindow, split: NSSplitViewController) {
        self.window = window
        window.titlebarSeparatorStyle = .none
        window.titlebarAppearsTransparent = true
        for column in split.splitViewItems { column.titlebarSeparatorStyle = .none }
        for event in [NSWindow.didUpdateNotification, NSWindow.didEnterFullScreenNotification,
                      NSWindow.didExitFullScreenNotification, NSWindow.willExitFullScreenNotification] {
            NotificationCenter.default.addObserver(self, selector: #selector(windowChanged), name: event, object: window)
        }
        update()
    }

    func detach() {
        NotificationCenter.default.removeObserver(self)
        shadows.remove()
        window = nil
        returningToWindow = false
    }

    @objc private func windowChanged(_ notification: Notification) {
        switch notification.name {
        case NSWindow.willExitFullScreenNotification: returningToWindow = true
        case NSWindow.didEnterFullScreenNotification, NSWindow.didExitFullScreenNotification: returningToWindow = false
        default: break
        }
        update()
    }

    private func update() {
        if returningToWindow, let window, !window.styleMask.contains(.fullScreen),
           let clippingBar = MacToolbarGeometry.clippingTitleBar(in: window) {
            shadows.update(in: window, toolbar: clippingBar)
            return
        }
        guard let window, let panel = window.toolbarPanelForLayout, let toolbar = panel.contentView else {
            shadows.remove()
            return
        }
        if panel.isOpaque { panel.isOpaque = false }
        if panel.backgroundColor != .clear { panel.backgroundColor = .clear }
        if !panel.titlebarAppearsTransparent { panel.titlebarAppearsTransparent = true }
        if panel.titlebarSeparatorStyle != .none { panel.titlebarSeparatorStyle = .none }
        shadows.update(in: window, toolbar: toolbar)
    }
}

extension NSWindow {
    /// The separate, top-aligned toolbar belongs to the main window both when
    /// displaying glass and when capturing the whole window for a theme change.
    var fullScreenToolbarPanel: NSWindow? {
        guard styleMask.contains(.fullScreen) else { return nil }
        return childWindows?.first { panel in
            panel.isVisible && panel.parent === self && isTopPanel(panel)
        }
    }

    /// AppKit moves the actual buttons before it attaches the floating panel as
    /// a visible child. Prepare that panel for the system's zoom snapshot too.
    fileprivate var toolbarPanelForLayout: NSWindow? {
        guard styleMask.contains(.fullScreen) else { return nil }
        if let panel = fullScreenToolbarPanel { return panel }
        return toolbar?.items.lazy.compactMap { $0.view?.window }.first { panel in
            panel !== self && panel.parent == nil && isTopPanel(panel)
        }
    }

    private func isTopPanel(_ panel: NSWindow) -> Bool {
        abs(panel.frame.width - frame.width) < 1
            && abs(panel.frame.maxY - frame.maxY) < 1
            && (44...80).contains(panel.frame.height)
    }
}
#endif
