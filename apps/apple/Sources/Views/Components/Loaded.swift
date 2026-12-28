import SwiftUI

/// What a page has loaded from the engine: nothing yet, the data, or what went wrong.
enum Loaded<Value> {
    case loading
    case ready(Value)
    case failed(String)
}

/// Shows the data when it is there and a quiet message otherwise. While a reload runs, the previous
/// data stays on screen, so it never flashes an empty page.
struct LoadedView<Value, Content: View>: View {
    let loaded: Loaded<Value>
    @ViewBuilder let content: (Value) -> Content

    var body: some View {
        Group {
            switch loaded {
            case .loading:
                CenteredMessage(text: "Getting ready…")
            case .failed(let message):
                CenteredMessage(text: "Something went wrong: \(message)")
            case .ready(let value):
                content(value)
            }
        }
    }
}

extension Loaded {
    /// Runs a load, keeping whatever was there until it succeeds or fails.
    /// It runs on the caller's actor, so a page on the main actor can load without sending anything.
    static func run(isolation: isolated (any Actor)? = #isolation, _ load: () async throws -> Value) async -> Loaded<Value> {
        do {
            return .ready(try await load())
        } catch {
            return .failed(error.localizedDescription)
        }
    }

    var value: Value? {
        if case .ready(let value) = self {
            return value
        }

        return nil
    }
}

/// SwiftUI restarts a tab's task on every appearance, including an unchanged selection.
/// Accept only successful, current loads and periodically re-evaluate time-based counts.
struct PageFreshness {
    private var confirmedKey: String?
    private var expires = ContinuousClock.now

    func contains(_ key: String, now: ContinuousClock.Instant = .now) -> Bool {
        confirmedKey == key && now < expires
    }

    mutating func confirm(_ key: String, now: ContinuousClock.Instant = .now) {
        confirmedKey = key
        expires = now.advanced(by: .seconds(60))
    }
}
