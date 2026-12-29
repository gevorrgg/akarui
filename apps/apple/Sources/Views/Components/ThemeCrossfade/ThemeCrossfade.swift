#if os(macOS)
import AppKit
import QuartzCore

/// Makes a change of theme (colours, light or dark) fade smoothly over every window, the system's
/// Liquid Glass included.
///
/// Why still pictures: glass (the sidebar, the search field, the toolbar buttons) is drawn by the
/// system from whatever lies under it, and takes on a new theme in its own time. A fade over the live
/// window showed it switching at once, or later, or moving on its own. So the fade runs between two
/// screenshots of the window, glass included:
///
/// 1. A cover window is placed over the window, showing a screenshot of the old theme.
/// 2. The new theme is applied under the cover, where nobody sees it.
/// 3. A moment later the cover fades to a screenshot of the new theme.
/// 4. The cover goes away once the live window looks exactly like that screenshot.
///
/// Two parts of the window are slower than the rest, so they are remembered from earlier changes and
/// painted into the new screenshot, which then needs no waiting:
/// - the glass of the toolbar buttons flickers between light and dark for about 0.7 s
///   (`ToolbarGlassCache`);
/// - the window's border and shadow switch at once, under the cover, and would show around the
///   old screenshot (`WindowShadowCache`).
///
/// Both caches are also kept on disk, so only the very first change to a theme ever waits.
/// Where no screenshot can be taken, the window's layer cross-fades instead.
@MainActor
enum ThemeCrossfade {
    /// How long the fade from the old theme to the new one takes.
    static let fadeDuration: TimeInterval = 0.3

    /// The fades still running, one per window.
    private static var runningFades: [ObjectIdentifier: WindowThemeFade] = [:]

    /// Applies a new theme to every window with a fade.
    /// - Parameters:
    ///   - wasDark: Whether the theme being left is dark.
    ///   - isDark: Whether the new theme is dark.
    ///   - applyNewTheme: Changes the app's theme; called once, after every window is covered.
    static func changeTheme(wasDark: Bool, isDark: Bool, applyNewTheme: () -> Void) {
        for window in NSApp.windows where shouldFade(window) {
            startOrRedirectFade(of: window, wasDark: wasDark, isDark: isDark)
        }

        applyNewTheme()

        // Capturing a large display and Settings can take longer than the
        // redraw interval. Start counting only after applying the new theme.
        let appliedAt = Date()
        for fade in runningFades.values {
            fade.themeApplied(at: appliedAt)
        }
    }

    /// Covers the window and starts its fade, or, when a fade is already running (the theme changed
    /// again quickly), lets that fade go on towards the newest theme.
    private static func startOrRedirectFade(of window: NSWindow, wasDark: Bool, isDark: Bool) {
        let windowID = ObjectIdentifier(window)
        if let runningFade = runningFades[windowID] {
            runningFade.themeChangedAgain(
                newThemeToolbarGlass: ToolbarGlassCache.remembered(for: window, isDark: isDark),
                newThemeShadow: WindowShadowCache.remembered(for: window, isDark: isDark),
                isDark: isDark
            )
            return
        }

        guard let screenshotBefore = WindowScreenshot.withShadow(of: window) else {
            fadeLayerDirectly(of: window)
            return
        }

        // The screenshot of the old theme teaches the caches what that theme looks like. (When only
        // the colours change, old and new theme are both light or both dark: this is the new one too.)
        ToolbarGlassCache.remember(from: screenshotBefore, of: window, isDark: wasDark)
        if window.hasShadow {
            WindowShadowCache.remember(from: screenshotBefore, of: window, isDark: wasDark)
        }

        runningFades[windowID] = WindowThemeFade(
            window: window,
            screenshotBefore: screenshotBefore,
            newThemeToolbarGlass: ToolbarGlassCache.remembered(for: window, isDark: isDark),
            newThemeShadow: WindowShadowCache.remembered(for: window, isDark: isDark),
            isDark: isDark,
            whenFinished: { runningFades[windowID] = nil }
        )
    }

    /// Only the app's ordinary visible windows fade; not panels, menus or the covers themselves.
    private static func shouldFade(_ window: NSWindow) -> Bool {
        window.isVisible && window.level == .normal && window.parent == nil
            && (window.canBecomeKey || window.canBecomeMain) && !(window is ThemeCoverWindow)
    }

    /// The fallback when no screenshot can be taken: Core Animation cross-fades the window's own
    /// layer. The glass may still jump, but the rest fades.
    private static func fadeLayerDirectly(of window: NSWindow) {
        guard let windowLayer = window.contentView?.superview?.layer else {
            return
        }
        let fade = CATransition()
        fade.type = .fade
        fade.duration = fadeDuration
        fade.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        windowLayer.add(fade, forKey: "theme-crossfade")
    }
}
#endif
