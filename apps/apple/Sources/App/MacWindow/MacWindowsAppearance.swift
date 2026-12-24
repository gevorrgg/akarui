#if os(macOS)
import AppKit
import SwiftUI

/// Gives every window of the app the new light or dark look at the moment the theme changes.
///
/// The app's own colours come from SwiftUI and change at once. What the system draws itself — the
/// Liquid Glass of the controls, the soft edge under the toolbar — follows the window's AppKit
/// appearance instead, which SwiftUI's `preferredColorScheme` updates only later; in a window
/// that is not the active one (the main window while Settings is in front) that took several
/// seconds, so glass and haze kept the old theme around a page already in the new one.
///
/// Only the windows are set, not the application: the application's appearance is how the app reads
/// the device's own light or dark setting (`DeviceColorScheme`).
@MainActor
enum MacWindowsAppearance {
    /// Sets every window of the app to light or dark.
    static func apply(_ colorScheme: ColorScheme) {
        let appearance = NSAppearance(named: colorScheme == .dark ? .darkAqua : .aqua)
        for window in NSApp.windows where window.appearance != appearance {
            window.appearance = appearance
        }
    }
}
#endif
