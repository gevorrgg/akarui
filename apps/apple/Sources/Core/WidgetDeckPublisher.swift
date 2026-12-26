import Foundation
import OSLog
import WidgetKit

/// Invoked on the engine queue, only after SQLite commits. The procedure that
/// builds the snapshot must not run through the progress-writing command path.
final class WidgetDeckPublisher {
    private let store: WidgetDeckStore
    private let notify: () -> Void
    private var lastPublished: WidgetDeckSnapshot?
    private let logger = Logger(subsystem: "app.akarui.Akarui", category: "WidgetPublishing")

    init(store: WidgetDeckStore, notify: @escaping () -> Void) {
        self.store = store
        self.notify = notify
    }

    /// Scratch profiles and screenshot runs must never overwrite a learner's
    /// desktop widgets. The simulator test uses its own device and group.
    static func forApplication() -> WidgetDeckPublisher? {
        #if DEBUG
        let process = ProcessInfo.processInfo
        if process.arguments.contains("-AkaruiFreshProgress")
            || process.arguments.contains("-AkaruiTestProgress")
            || process.environment["XCTestConfigurationFilePath"] != nil { return nil }
        #endif
        guard let store = WidgetDeckStore.shared else { return nil }
        return WidgetDeckPublisher(store: store) {
            WidgetCenter.shared.reloadTimelines(ofKind: WidgetDeckStore.kind)
        }
    }

    /// Do not spend the widget reload budget for answers or edits which have
    /// not changed any source. A widget failure cannot roll back real progress.
    func update(recheckStorage: Bool = false, read: () throws -> WidgetDeckSnapshot) {
        do {
            let snapshot = try read()
            guard recheckStorage || snapshot != lastPublished else { return }
            if try store.publish(snapshot) { notify() }
            lastPublished = snapshot
        } catch {
            logger.error("Unable to refresh card decks: \(error.localizedDescription, privacy: .private)")
        }
    }
}
