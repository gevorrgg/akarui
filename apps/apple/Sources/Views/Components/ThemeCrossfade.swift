#if os(macOS)
import AppKit
import QuartzCore

/// A change of colours or of light and dark fades smoothly over the whole window. The page's own
/// colours could animate, but the window's background, the sidebar's glass, the toolbar and the
/// system's controls switch at once, so a change came half animated and half sudden. A fade on the
/// window's own layer cross-fades everything at once, from the window as it was drawn to the window
/// in its new appearance: glass included, which a picture taken by the app cannot show.
///
/// Backdrop layers are the exception: they draw what lies under them as it is now, so they show the
/// new appearance at once, over the fade. The strip of the sidebar's column around its floating glass
/// is one (AppKit's "alleyway"), and it switched with a jump and a hard edge at the column's side. It
/// is hidden while the fade runs; under it is the page, in the same colour, which fades with the rest.
@MainActor
enum ThemeCrossfade {
    static let duration: TimeInterval = 0.3

    /// Call just before the appearance changes.
    static func coverWindows() {
        generation += 1
        let fadeGeneration = generation
        for window in NSApp.windows where window.isVisible {
            guard let frameView = window.contentView?.superview, let layer = frameView.layer else {
                continue
            }

            for view in liveBackdrops(in: frameView) where !view.isHidden {
                view.isHidden = true
                hiddenBackdrops.append(view)
            }

            addFade(to: layer)
        }

        DispatchQueue.main.asyncAfter(deadline: .now() + duration + 0.05) {
            guard fadeGeneration == generation else {
                return
            }
            for view in hiddenBackdrops {
                view.isHidden = false
            }
            hiddenBackdrops = []
        }
    }

    private static func addFade(to layer: CALayer) {
        let fade = CATransition()
        fade.type = .fade
        fade.duration = duration
        fade.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        layer.add(fade, forKey: "theme-crossfade")
    }

    private static var generation = 0
    private static var hiddenBackdrops: [NSView] = []

    /// The sidebar column's alleyway views, found by AppKit's class name; none when it is not there.
    private static func liveBackdrops(in view: NSView) -> [NSView] {
        if String(describing: type(of: view)).contains("Alleyway") {
            return [view]
        }
        return view.subviews.flatMap(liveBackdrops(in:))
    }
}
#endif
