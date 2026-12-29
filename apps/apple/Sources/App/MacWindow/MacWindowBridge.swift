#if os(macOS)
import AppKit
import SwiftUI

/// AppKit integration for the one persistent detail column. Selection changes
/// are independent of view mounting, layout, and appearance changes.
struct MacWindowBridge: NSViewRepresentable {
    let visit: Int
    @Environment(\.akarui) private var appearance
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.isCoveredBySession) private var studying

    func makeNSView(context: Context) -> ColumnAnchor { ColumnAnchor() }

    func updateNSView(_ anchor: ColumnAnchor, context: Context) {
        anchor.update(visit: visit, animated: appearance.usesAnimations && !reduceMotion, studying: studying)
    }

    final class ColumnAnchor: NSView {
        private weak var detail: NSSplitViewItem?
        private var lastVisit: Int?
        private var sidebar: MacSidebarWidth?
        private let toolbar = MacStudyToolbar()
        private let chrome = MacWindowChrome()
        private var animated = false
        private var studying = false

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            chrome.detach()
            toolbar.restore()
            sidebar = nil
            detail = nil
            NotificationCenter.default.removeObserver(self)
            guard let window else { return }
            // SwiftUI can install the hosting controller after its view has
            // joined the window. Stop observing as soon as that column exists.
            NotificationCenter.default.addObserver(self, selector: #selector(connect),
                                                   name: NSWindow.didUpdateNotification, object: window)
            // Wait for SwiftUI to apply its initial split behaviour and sizing.
            DispatchQueue.main.async { [weak self] in self?.connect() }
        }

        /// Stay outside the navigation stack: a destination replaces its root's
        /// background as well. Resolve the two AppKit columns only when mounted.
        @objc private func connect() {
            guard detail == nil, let window, let root = window.contentView,
                  let split = sidebarController(in: root),
                  let column = split.splitViewItems.last, column.behavior != .sidebar else { return }
            NotificationCenter.default.removeObserver(self)
            detail = column
            sidebar = MacSidebarWidth(window: window, split: split)
            chrome.attach(to: window, split: split)
            synchronize()
            #if DEBUG
            openInFullScreenForChecks(self)
            #endif
        }

        private func sidebarController(in root: NSView) -> NSSplitViewController? {
            if let split = root as? NSSplitView, let controller = split.delegate as? NSSplitViewController,
               controller.splitViewItems.first?.behavior == .sidebar {
                return controller
            }
            for child in root.subviews {
                if let controller = sidebarController(in: child) { return controller }
            }
            return nil
        }

        private func synchronize() {
            sidebar?.animateChanges = animated
            sidebar?.isStudying = studying
            toolbar.update(window: window, studying: studying)
        }

        func update(visit: Int, animated: Bool, studying: Bool) {
            self.animated = animated
            self.studying = studying
            if detail == nil, window != nil { connect() }
            synchronize()
            defer { lastVisit = visit }
            guard let lastVisit, visit != lastVisit || !animated || studying,
                  let layer = detail?.viewController.view.layer else { return }
            MacPageTransition.updateTransition(on: layer, enabled: animated && !studying)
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
}

/// A dissolve of the rendered column instead of two live stacks. Replacing
/// the native transition on a rapid selection never queues page changes.
@MainActor
enum MacPageTransition {
    private static let marker = "akaruiPageTransition"

    static func owns(_ animation: CAAnimation?) -> Bool {
        animation?.value(forKey: marker) as? Bool == true
    }

    static func updateTransition(on layer: CALayer, enabled: Bool) {
        let interrupted = owns(layer.animation(forKey: kCATransition))
        guard enabled else {
            if interrupted { layer.removeAnimation(forKey: kCATransition) }
            return
        }
        let transition = CATransition()
        transition.type = .fade
        transition.duration = interrupted ? 0.12 : 0.20
        transition.timingFunction = CAMediaTimingFunction(name: interrupted ? .easeOut : .easeInEaseOut)
        transition.setValue(true, forKey: marker)
        layer.add(transition, forKey: kCATransition)
    }
}
#endif
