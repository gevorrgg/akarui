#if os(macOS)
import AppKit

/// A single measurement of the native glass for both the theme fade and full-screen shadows.
@MainActor
enum MacToolbarGeometry {
    /// While AppKit takes the return snapshot, the controls can be back in
    /// the main window but clipped to a shallow title bar. Never mask a page.
    static func clippingTitleBar(in window: NSWindow) -> NSView? {
        guard let button = window.standardWindowButton(.closeButton), button.window === window,
              let frame = window.contentView?.superview else { return nil }
        var ancestor = button.superview
        while let candidate = ancestor, candidate !== frame, candidate !== window.contentView {
            let rect = candidate.convert(candidate.bounds, to: nil)
            if candidate.clipsToBounds, abs(rect.width - window.frame.width) < 1,
               abs(rect.maxY - window.frame.height) < 1, (44...80).contains(rect.height) {
                return candidate
            }
            ancestor = candidate.superview
        }
        return nil
    }

    /// Returns points from the main window's top left. AppKit moves toolbar controls to
    /// a separate window during a full-screen transition, sometimes before it is visible.
    static func glassFrames(in window: NSWindow, includingSidebar: Bool = false) -> [CGRect] {
        guard #available(macOS 26, *), let toolbar = window.toolbar else { return [] }
        let controls = (toolbar.visibleItems ?? toolbar.items).compactMap(\.view).filter {
            $0.window != nil && !$0.isHiddenOrHasHiddenAncestor && !$0.bounds.isEmpty
        }
        guard let owner = controls.first?.window, let frameView = owner.contentView?.superview else { return [] }
        let controlFrames = controls.filter { $0.window === owner }.map { $0.convert($0.bounds, to: nil) }
        let tolerance = 1 / window.backingScaleFactor
        var frames: [CGRect] = []
        let detached = includingSidebar && owner === window.fullScreenToolbarPanel

        // A shared glass background can surround several controls. Only match glass
        // aligned with a toolbar item, not the sidebar, page or custom control content.
        func measure(_ view: NSView) {
            guard view !== window.contentView, !view.isHidden, !controls.contains(view) else { return }
            if let glass = view as? NSGlassEffectView {
                let bounds = glass.convert(glass.bounds, to: nil)
                let button = controlFrames.contains { control in
                    abs(control.minY - bounds.minY) <= tolerance && abs(control.maxY - bounds.maxY) <= tolerance
                        && bounds.minX <= control.midX && control.midX <= bounds.maxX
                }
                // The detached toolbar has a second pane above the sidebar.
                // It changes colour independently, but casts no button shadow.
                let sidebar = detached && bounds.width > bounds.height * 2
                    && bounds.minX < bounds.height && bounds.height <= owner.frame.height
                    && controlFrames.contains { bounds.contains(CGPoint(x: $0.midX, y: $0.midY)) }
                guard button || sidebar else { return }
                let screen = owner.convertToScreen(bounds)
                frames.append(CGRect(x: screen.minX - window.frame.minX, y: window.frame.maxY - screen.maxY,
                                     width: screen.width, height: screen.height))
                return
            }
            for child in view.subviews { measure(child) }
        }
        measure(frameView)
        return frames
    }
}
#endif
