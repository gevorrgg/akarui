import SwiftUI

/// Whether the device is set to light or dark, whatever theme the app shows.
///
/// The app's own windows take on the theme it chose, so the device's setting is read where that
/// choice does not reach: the application as a whole on the Mac, the window scene on iPhone and iPad.
@MainActor
@Observable
final class DeviceColorScheme {
    private(set) var colorScheme: ColorScheme = .light
    @ObservationIgnored private var observation: Any?

    /// Reads the device's setting now and follows every change to it.
    func startFollowing() {
        guard observation == nil else {
            return
        }

        #if os(macOS)
        let application = NSApplication.shared
        colorScheme = Self.colorScheme(of: application.effectiveAppearance)
        observation = application.observe(\.effectiveAppearance) { [weak self] application, _ in
            MainActor.assumeIsolated {
                self?.colorScheme = Self.colorScheme(of: application.effectiveAppearance)
            }
        }
        #else
        guard let scene = UIApplication.shared.connectedScenes.compactMap({ $0 as? UIWindowScene }).first else {
            return
        }
        colorScheme = Self.colorScheme(of: scene.traitCollection)
        observation = scene.registerForTraitChanges([UITraitUserInterfaceStyle.self]) { [weak self] (scene: UIWindowScene, _: UITraitCollection) in
            self?.colorScheme = Self.colorScheme(of: scene.traitCollection)
        }
        #endif
    }

    #if os(macOS)
    private static func colorScheme(of appearance: NSAppearance) -> ColorScheme {
        appearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua ? .dark : .light
    }
    #else
    private static func colorScheme(of traits: UITraitCollection) -> ColorScheme {
        traits.userInterfaceStyle == .dark ? .dark : .light
    }
    #endif
}
