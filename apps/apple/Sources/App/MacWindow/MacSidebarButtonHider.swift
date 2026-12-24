#if os(macOS)
import AppKit
import SwiftUI

/// Hides the window toolbar's sidebar button while `isHidden` is true, and shows it again after.
/// Placed behind the pages as an invisible view.
///
/// A study session covers the pages, so the button would have no sidebar to show or hide. SwiftUI's
/// `toolbar(removing: .sidebarToggle)` does not reach the button of a sidebar-adaptable `TabView`,
/// so this finds the button among AppKit's toolbar items and hides it there.
struct MacSidebarButtonHider: NSViewRepresentable {
    let isHidden: Bool

    func makeNSView(context: Context) -> NSView {
        NSView()
    }

    func updateNSView(_ nsView: NSView, context: Context) {
        let isHidden = isHidden
        // On the first update the view may not be in its window yet.
        DispatchQueue.main.async {
            guard let toolbar = nsView.window?.toolbar else {
                return
            }
            for item in toolbar.items where Self.isSidebarButton(item) {
                item.isHidden = isHidden
            }
        }
    }

    /// SwiftUI's own name for the button, or AppKit's for a standard one.
    private static let sidebarButtonNames: Set<String> = [
        "com.apple.SwiftUI.navigationSplitView.toggleSidebar",
        NSToolbarItem.Identifier.toggleSidebar.rawValue,
    ]

    private static func isSidebarButton(_ item: NSToolbarItem) -> Bool {
        sidebarButtonNames.contains(item.itemIdentifier.rawValue)
    }
}
#endif
