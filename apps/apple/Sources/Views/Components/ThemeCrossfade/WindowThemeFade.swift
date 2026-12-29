#if os(macOS)
import AppKit
import QuartzCore

/// The theme fade of one window, from start to end:
///
/// 1. covers the window with a screenshot of the old theme;
/// 2. waits for the new theme to appear under the cover;
/// 3. fades the cover to a screenshot of the new theme;
/// 4. waits until the live window looks exactly like that screenshot, then removes the cover.
///
/// It checks the window on every frame (60 times a second) until it ends.
@MainActor
final class WindowThemeFade {
    /// How long after the change the new theme's screenshot is taken when the toolbar glass is
    /// already known: the window redraws at once, the system's controls a frame or two later.
    private static let delayBeforeNewScreenshot: TimeInterval = 0.15
    /// Something may keep moving (a running animation): the cover goes by then, whatever moves.
    private static let longestWait: TimeInterval = 2

    private weak var window: NSWindow?
    private let cover: ThemeCoverWindow
    private let whenFinished: () -> Void

    /// The toolbar glass of the new theme, to paint into the screenshot; nil when not known yet.
    private var newThemeToolbarGlass: [ToolbarGlassCache.Patch]?
    private var retriedBackdrop = false
    /// The border and shadow of the new theme, to paint into the screenshot; nil when not known yet.
    private var newThemeShadow: CGImage?
    /// Whether the live window's border and shadow are hidden while the cover is up, the cover's
    /// screenshots showing them instead. Only possible when the new theme's shadow is known.
    private let isLiveShadowHidden: Bool
    private var isDark: Bool
    private var frameTimer: Timer?
    private var themeChangedAt = Date()
    /// The screenshot the cover shows or is fading to; nil until the new theme is shown.
    private var screenshotShown: CGImage?
    private var stillnessWatcher = WindowStillnessWatcher()

    /// Covers the window and starts watching it.
    /// - Parameters:
    ///   - screenshotBefore: The window in its old theme, with border and shadow.
    ///   - newThemeToolbarGlass: The remembered toolbar glass of the new theme, if any.
    ///   - newThemeShadow: The remembered border and shadow of the new theme, if any.
    ///   - whenFinished: Called once the cover is gone.
    init(window: NSWindow, screenshotBefore: CGImage, newThemeToolbarGlass: [ToolbarGlassCache.Patch]?,
         newThemeShadow: CGImage?, isDark: Bool, whenFinished: @escaping () -> Void) {
        self.window = window
        self.newThemeToolbarGlass = newThemeToolbarGlass
        self.newThemeShadow = newThemeShadow
        self.isDark = isDark
        self.whenFinished = whenFinished
        isLiveShadowHidden = newThemeShadow != nil && window.hasShadow

        let firstPicture = isLiveShadowHidden
            ? screenshotBefore
            : WindowShadowCache.removingShadow(from: screenshotBefore, of: window)
        cover = ThemeCoverWindow(over: window, showing: firstPicture)
        window.addChildWindow(cover, ordered: .above)
        if isLiveShadowHidden {
            window.hasShadow = false
        }
        frameTimer = Timer.scheduledTimer(withTimeInterval: 1.0 / 60, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.checkWindowOnThisFrame() }
        }
    }

    /// The theme changed again before this fade ended: the cover goes on from what it shows now,
    /// and the waiting starts again.
    func themeChangedAgain(newThemeToolbarGlass: [ToolbarGlassCache.Patch]?, newThemeShadow: CGImage?, isDark: Bool) {
        self.newThemeToolbarGlass = newThemeToolbarGlass
        self.newThemeShadow = newThemeShadow ?? self.newThemeShadow
        self.isDark = isDark
        screenshotShown = nil
        stillnessWatcher.startOver()
    }

    /// The main window and Settings share the same redraw boundary even if
    /// preparing their covers took different amounts of time.
    func themeApplied(at date: Date) {
        themeChangedAt = date
        retriedBackdrop = false
        keepLiveShadowHidden()
    }

    /// Hides the live window's shadow again: AppKit turns it back on when the theme changes, and
    /// under the cover it would show twice.
    private func keepLiveShadowHidden() {
        if isLiveShadowHidden, let window, window.hasShadow {
            window.hasShadow = false
        }
    }

    // MARK: - Every frame

    private func checkWindowOnThisFrame() {
        guard let window, window.isVisible, let windowLayer = window.contentView?.superview?.layer else {
            endFade()
            return
        }

        keepLiveShadowHidden()
        removeSystemFades(in: windowLayer)
        if let toolbarLayer = window.fullScreenToolbarPanel?.contentView?.superview?.layer {
            removeSystemFades(in: toolbarLayer)
        }
        let timeSinceChange = Date().timeIntervalSince(themeChangedAt)
        guard timeSinceChange >= Self.delayBeforeNewScreenshot, !cover.isFading else {
            return
        }

        if screenshotShown == nil, let newThemeToolbarGlass,
           showNewThemeAtOnce(of: window, toolbarGlass: newThemeToolbarGlass) {
            return
        }

        guard let isSettled = stillnessWatcher.hasSettled(window) else {
            endFade()
            return
        }
        if timeSinceChange >= Self.longestWait, screenshotShown != nil {
            // Never restart a finished dissolve indefinitely over changing content.
            endFade()
        } else if isSettled || timeSinceChange >= Self.longestWait {
            showSettledWindowOrEnd(window)
        }
    }

    /// The toolbar glass of the new theme is known: there is no need to wait for the live glass to
    /// settle, so the new theme is shown right away, the remembered glass painted in.
    /// - Returns: Whether a screenshot could be taken and shown.
    private func showNewThemeAtOnce(of window: NSWindow, toolbarGlass: [ToolbarGlassCache.Patch]) -> Bool {
        guard let screenshot = WindowScreenshot.withShadow(of: window) else {
            return false
        }
        guard ToolbarGlassCache.matchesBackdrop(toolbarGlass, in: screenshot) else {
            // An inactive window sometimes presents its new appearance one
            // frame later. Retry on the next frame before retiring the patch.
            if !retriedBackdrop {
                retriedBackdrop = true
                return true
            }
            newThemeToolbarGlass = nil
            return false
        }
        let picture = ToolbarGlassCache.painting(toolbarGlass, into: withNewThemeShadow(screenshot, of: window))
        show(picture)
        return true
    }

    /// The window has stopped changing: its look is remembered for next time, and the cover either
    /// fades to it or, when it already shows exactly this, goes away.
    private func showSettledWindowOrEnd(_ window: NSWindow) {
        guard let screenshot = WindowScreenshot.withShadow(of: window) else {
            endFade()
            return
        }

        if !isLiveShadowHidden, window.hasShadow {
            WindowShadowCache.remember(from: screenshot, of: window, isDark: isDark)
        }
        let settledPicture = withNewThemeShadow(screenshot, of: window)
        ToolbarGlassCache.remember(from: settledPicture, of: window, isDark: isDark)

        if let screenshotShown, WindowScreenshot.areNearlyIdentical(settledPicture, screenshotShown) {
            endFade()
        } else {
            show(settledPicture)
        }
    }

    /// A screenshot of the live window as the cover should show it: with the new theme's border and
    /// shadow painted in when the live ones are hidden, or else without any border and shadow, so
    /// the live window's own show through.
    private func withNewThemeShadow(_ screenshot: CGImage, of window: NSWindow) -> CGImage {
        if isLiveShadowHidden, let newThemeShadow {
            return WindowShadowCache.painting(newThemeShadow, into: screenshot, of: window)
        }
        return WindowShadowCache.removingShadow(from: screenshot, of: window)
    }

    private func show(_ picture: CGImage) {
        screenshotShown = picture
        cover.fade(to: picture)
    }

    private func endFade() {
        frameTimer?.invalidate()
        frameTimer = nil
        if isLiveShadowHidden {
            window?.hasShadow = true
        }
        window?.removeChildWindow(cover)
        cover.orderOut(nil)
        whenFinished()
    }
}

/// AppKit fades the system's controls into a new theme on its own, over 0.6 s and again at each
/// flicker of the glass. Under the cover those fades are never seen and only make the window take
/// longer to settle, so they are removed.
@MainActor
private func removeSystemFades(in layer: CALayer) {
    if let animation = layer.animation(forKey: kCATransition), !MacPageTransition.owns(animation) {
        layer.removeAnimation(forKey: kCATransition)
    }
    layer.sublayers?.forEach(removeSystemFades(in:))
}

/// Tells when a window has settled: it has looked the same for a while, checked once per frame.
@MainActor
struct WindowStillnessWatcher {
    /// How long the window must look the same to count as settled.
    static let requiredStillTime: TimeInterval = 0.2

    private var lastScreenshot: CGImage?
    private var unchangedSince = Date()

    /// Forgets what the window looked like, so the waiting starts again.
    mutating func startOver() {
        lastScreenshot = nil
    }

    /// Looks at the window once more.
    /// - Returns: Whether it has looked the same for `requiredStillTime`; nil when no screenshot
    ///   can be taken.
    mutating func hasSettled(_ window: NSWindow) -> Bool? {
        guard let screenshotNow = WindowScreenshot.quickWithoutShadow(of: window) else {
            return nil
        }

        if let lastScreenshot, WindowScreenshot.areNearlyIdentical(screenshotNow, lastScreenshot) {
            return Date().timeIntervalSince(unchangedSince) >= Self.requiredStillTime
        }
        lastScreenshot = screenshotNow
        unchangedSince = Date()
        return false
    }
}
#endif
