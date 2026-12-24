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
        .pageLoading(loaded.isLoading)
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

    var isLoading: Bool {
        if case .loading = self {
            return true
        }

        return false
    }

    var value: Value? {
        if case .ready(let value) = self {
            return value
        }

        return nil
    }
}
