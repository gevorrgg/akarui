#if os(macOS)
import AppKit
import SwiftUI

/// Makes the window's sidebar at least the given width.
///
/// SwiftUI's sidebar tab view has no setting for its width, so this finds the split view AppKit
/// builds for it and widens its sidebar column; the learner can still drag it wider.
struct MacSidebarWidth: NSViewRepresentable {
    let width: CGFloat

    func makeNSView(context: Context) -> NSView {
        let view = NSView()
        DispatchQueue.main.async { widenSidebar(of: view.window) }
        #if DEBUG
        openInFullScreenForChecks(view)
        #endif
        return view
    }

    func updateNSView(_ nsView: NSView, context: Context) {}

    private func widenSidebar(of window: NSWindow?) {
        guard let content = window?.contentView,
              let splitView = AppKitViews.first(NSSplitView.self, in: content),
              let splitViewController = splitView.delegate as? NSSplitViewController,
              let sidebar = splitViewController.splitViewItems.first(where: { $0.behavior == .sidebar }) else {
            return
        }

        sidebar.minimumThickness = max(sidebar.minimumThickness, width)
        sidebar.maximumThickness = max(sidebar.maximumThickness, width)
        splitView.setPosition(width, ofDividerAt: 0)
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
