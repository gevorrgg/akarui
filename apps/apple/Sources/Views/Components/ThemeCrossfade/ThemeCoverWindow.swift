#if os(macOS)
import AppKit
import QuartzCore

/// A see-through window placed exactly over another window, showing screenshots of it while its
/// theme changes. It reaches past the window over its border and shadow, never takes focus, and
/// lets every click go through to the window below.
final class ThemeCoverWindow: NSWindow {
    private let pictureLayer = CALayer()
    /// Whether a fade between two screenshots is running.
    private(set) var isFading = false

    /// - Parameters:
    ///   - window: The window to cover.
    ///   - picture: What to show first: the window in its old theme.
    init(over window: NSWindow, showing picture: CGImage) {
        let coverFrame = window.frame.insetBy(dx: -WindowScreenshot.marginAroundWindow, dy: -WindowScreenshot.marginAroundWindow)
        super.init(contentRect: coverFrame, styleMask: .borderless, backing: .buffered, defer: false)
        makeInvisibleToTheUser()
        setUpPictureLayer(size: coverFrame.size, scale: window.backingScaleFactor, picture: picture)
        setFrame(coverFrame, display: false)
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    /// Dissolves what the cover shows into the given picture.
    ///
    /// It is one layer whose contents dissolve, not a new layer fading in over the old one: with two
    /// layers the old screenshot's half-transparent shadow stayed under the new one's, and the
    /// shadow showed twice as dark.
    func fade(to picture: CGImage) {
        isFading = true
        CATransaction.begin()
        CATransaction.setCompletionBlock { [weak self] in
            MainActor.assumeIsolated { self?.isFading = false }
        }
        CATransaction.setDisableActions(true)
        let dissolve = CATransition()
        dissolve.type = .fade
        dissolve.duration = ThemeCrossfade.fadeDuration
        dissolve.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        pictureLayer.add(dissolve, forKey: "theme-crossfade")
        pictureLayer.contents = picture
        CATransaction.commit()
    }

    /// No frame, no background, no shadow, no clicks, no animation of its own: only the picture shows.
    private func makeInvisibleToTheUser() {
        isReleasedWhenClosed = false
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = true
        animationBehavior = .none
        collectionBehavior = [.transient, .ignoresCycle, .fullScreenAuxiliary]
    }

    private func setUpPictureLayer(size: CGSize, scale: CGFloat, picture: CGImage) {
        let view = NSView(frame: NSRect(origin: .zero, size: size))
        view.wantsLayer = true
        view.autoresizingMask = [.width, .height]
        contentView = view

        let rootLayer = view.layer!
        pictureLayer.contentsGravity = .resize
        pictureLayer.contentsScale = scale
        pictureLayer.frame = rootLayer.bounds
        pictureLayer.autoresizingMask = [.layerWidthSizable, .layerHeightSizable]
        pictureLayer.contents = picture
        rootLayer.addSublayer(pictureLayer)
    }
}
#endif
