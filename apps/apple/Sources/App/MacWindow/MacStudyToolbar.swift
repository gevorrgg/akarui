#if os(macOS)
import AppKit

/// A session covers the whole split view, including a pushed page's Back and
/// Settings actions. Hiding the window toolbar itself would also hide the
/// traffic lights and change the top inset, so only hide its individual items.
@MainActor
final class MacStudyToolbar: NSObject {
    private let hiddenActions = NSHashTable<NSToolbarItem>.weakObjects()
    private weak var window: NSWindow?

    func update(window: NSWindow?, studying: Bool) {
        let active = studying ? window : nil
        guard active !== self.window else { return }
        restore()
        guard let active else { return }
        self.window = active
        // SwiftUI finishes installing toolbar items after updating this view.
        // Reconcile once after the change, never during AppKit's layout pass.
        NotificationCenter.default.addObserver(self, selector: #selector(toolbarChanged),
                                               name: NSToolbar.willAddItemNotification, object: active.toolbar)
        toolbarChanged()
    }

    @objc private func toolbarChanged() {
        DispatchQueue.main.async { [weak self] in self?.hidePageActions() }
    }

    func restore() {
        NotificationCenter.default.removeObserver(self)
        window = nil
        for action in hiddenActions.allObjects { action.isHidden = false }
        hiddenActions.removeAllObjects()
    }

    private func hidePageActions() {
        guard let toolbar = window?.toolbar else { return }
        for action in toolbar.items where !action.isHidden && action.view != nil {
            // Keep the structural separator in place even when its column is hidden.
            guard action.itemIdentifier != .toggleSidebar, action.itemIdentifier != .sidebarTrackingSeparator,
                  action.itemIdentifier != .flexibleSpace, action.itemIdentifier != .space else { continue }
            hiddenActions.add(action)
            action.isHidden = true
        }
    }
}
#endif
