#if os(iOS)
import SwiftUI
import UIKit

/// Keep the system launch composition unchanged while SQLite and the engine open.
/// Reusing the storyboard centres exactly the same artwork in the full window,
/// regardless of the current orientation or unequal safe areas.
struct MobileLaunchScreen: UIViewControllerRepresentable {
    func makeUIViewController(context: Context) -> UIViewController {
        let storyboard = UIStoryboard(name: "LaunchScreen", bundle: .main)
        return storyboard.instantiateInitialViewController()!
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
        case .progress:
            _ = try await engine.statistics(StatisticsChoices().engineRequest)
        case .settings, .exercises, .reading:
            // Settings is loaded by start(). Reading and Exercises own their
            // own navigation stacks and must not be preloaded on a Learn launch.
            break
        }
    }
}
#endif
