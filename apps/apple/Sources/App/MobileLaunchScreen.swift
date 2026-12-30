#if os(iOS)
import SwiftUI
import UIKit

/// Keep the system launch composition unchanged while SQLite and the engine open.
/// Reusing the storyboard centres exactly the same artwork in the full window,
/// regardless of the current orientation or unequal safe areas.
struct MobileLaunchScreen: UIViewControllerRepresentable {
    let colorMode: String?

    func makeUIViewController(context: Context) -> UIViewController {
        let storyboard = UIStoryboard(name: "LaunchScreen", bundle: .main)
        let controller = storyboard.instantiateInitialViewController()!
        // iOS owns the pre-process snapshot. Scope the saved override to our launch
        // artwork so the window can still observe changes to the device appearance.
        switch colorMode {
        case "light": controller.overrideUserInterfaceStyle = .light
        case "dark": controller.overrideUserInterfaceStyle = .dark
        default: controller.overrideUserInterfaceStyle = .unspecified
        }
        return controller
    }

    func updateUIViewController(_ controller: UIViewController, context: Context) {}
}

extension AppState {
    /// Prepare only the requested first destination. Engine open normally supplies
    /// Learn already. An import can invalidate that snapshot before the first frame.
    func prepareFirstPage(_ page: AppPage) async throws {
        switch page {
        case .learn:
            if engine.libraryPages.preparedHome == nil { _ = try await home() }
        case .decks:
            _ = try await engine.lessons(script: "path")
        case .cards:
            _ = try await engine.cards(CardQuery().browseRequest(script: libraryScript))
        case .profile:
            _ = try await engine.statistics(StatisticsChoices().engineRequest)
        case .reading:
            // Reading opens its own library only on demand.
            break
        }
    }
}
#endif
