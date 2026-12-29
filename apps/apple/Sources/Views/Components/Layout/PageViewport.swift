import SwiftUI

/// SwiftUI clears a programmatic ScrollPosition when the user takes over.
/// Remember the user's resting point separately, outside the scroll view's lifetime.
@MainActor @Observable
final class PageViewport {
    var position = ScrollPosition(edge: .top)
    @ObservationIgnored fileprivate var offset: CGFloat = 0

    func reset() {
        offset = 0
        position.scrollTo(edge: .top)
    }
}

extension View {
    /// Restore only on entry, never when a filter result or the window size changes.
    func pageViewport(_ viewport: PageViewport, restore: Bool = true) -> some View {
        modifier(RememberViewport(viewport: viewport, restore: restore))
    }
}

private struct RememberViewport: ViewModifier {
    @Environment(Navigator.self) private var navigator
    @Environment(\.sectionOwner) private var owner
    @Bindable var viewport: PageViewport
    let restore: Bool

    func body(content: Content) -> some View {
        content
            .scrollPosition($viewport.position)
            .onScrollPhaseChange { _, phase, context in
                guard phase == .idle, navigator.page == owner, !navigator.hasHistory(in: owner) else { return }
                viewport.offset = max(0, context.geometry.contentOffset.y + context.geometry.contentInsets.top)
            }
            .onAppear {
                if restore, viewport.offset > 0 { viewport.position.scrollTo(y: viewport.offset) }
            }
    }
}
