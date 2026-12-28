import SwiftUI

/// A sidebar changes content in place. A compact tab also hints at the direction of travel.
/// A preference change during an entrance immediately produces the resting frame.
struct PageMotion {
    let compact: Bool
    let forward: Bool
    let usesAnimations: Bool
    let reduceMotion: Bool

    var isEnabled: Bool { usesAnimations && !reduceMotion }
    var duration: TimeInterval { compact ? 0.20 : 0.17 }
    var shift: CGFloat { compact && isEnabled ? (forward ? 14 : -14) : 0 }

    func remaining(at fraction: Double) -> Double {
        isEnabled ? 1 - fraction : 0
    }
}

/// A committed tab visit has one interruptible entrance. Keyframes encode both the initial
/// and final values in one transaction, including when the tab is first mounted. No frame
/// waits for a load notification, nor can a cancelled load leave a page invisible.
struct PageEntrance: ViewModifier {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var appearance
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    let page: AppPage
    @State private var entrance = 0
    @State private var fromLeading = false

    private var compact: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    private var motion: PageMotion {
        PageMotion(compact: compact, forward: !fromLeading, usesAnimations: appearance.usesAnimations,
                   reduceMotion: reduceMotion)
    }

    func body(content: Content) -> some View {
        let motion = motion
        content
            .keyframeAnimator(initialValue: 1.0, trigger: entrance) { pageContent, fraction in
                let remaining = motion.remaining(at: fraction)
                pageContent
                    .environment(\.tabBodyOffset, motion.shift * remaining)
                    .opacity(1 - 0.35 * remaining)
            } keyframes: { _ in
                MoveKeyframe(0)
                LinearKeyframe(1, duration: motion.duration, timingCurve: .easeOut)
            }
            .onChange(of: navigator.visit) { beginIfSelected() }
            .onAppear { beginIfSelected() }
    }

    private func beginIfSelected() {
        guard navigator.takeEntrance(for: page), motion.isEnabled else { return }
        fromLeading = !navigator.movedForward
        entrance = navigator.visit
    }
}

extension EnvironmentValues {
    /// Read only by the scrolling pane, not its toolbar or the tab selection.
    @Entry var tabBodyOffset: CGFloat = 0
}

struct TabBodyMotion: ViewModifier {
    @Environment(\.tabBodyOffset) private var offset

    func body(content: Content) -> some View {
        content.offset(x: offset)
    }
}
