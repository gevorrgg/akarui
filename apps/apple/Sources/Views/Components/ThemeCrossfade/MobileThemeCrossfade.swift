#if os(iOS)
import SwiftUI
import UIKit

/// Fade the rendered window as a unit: native bars and glass use UIKit traits,
/// while page colours come from SwiftUI. Both must change in the same frame.
struct MobileThemeCrossfade: UIViewRepresentable {
    let appearance: AkaruiAppearance
    let followsDevice: Bool
    let reduceMotion: Bool

    var preferredColorScheme: ColorScheme? { followsDevice ? nil : appearance.colorScheme }

    final class WindowAnchor: UIView {
        var previousTheme: MobileThemeCrossfade?
        weak var cover: UIView?
    }

    func makeUIView(context: Context) -> WindowAnchor {
        let anchor = WindowAnchor()
        anchor.isUserInteractionEnabled = false
        anchor.accessibilityElementsHidden = true
        return anchor
    }

    func updateUIView(_ anchor: WindowAnchor, context: Context) {
        defer { anchor.previousTheme = self }
        guard let window = anchor.window, let previous = anchor.previousTheme else { return }
        guard !reduceMotion, appearance.usesAnimations, previous.appearance.usesAnimations else {
            anchor.cover?.removeFromSuperview()
            return
        }
        // Clearing an override can take a second trait update to resolve. Cover
        // the choice itself, but leave subsequent system transitions to UIKit.
        let changedOverride = previous.preferredColorScheme != preferredColorScheme
        let changedPalette = previous.appearance.colorScheme == appearance.colorScheme
            && previous.appearance.colors != appearance.colors
        guard changedOverride || changedPalette, window.windowScene?.activationState == .foregroundActive,
              let content = window.rootViewController?.view,
              let snapshot = content.snapshotView(afterScreenUpdates: false) else { return }
        snapshot.frame = window.bounds
        snapshot.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        snapshot.isUserInteractionEnabled = false
        snapshot.accessibilityElementsHidden = true
        // On a rapid reversal, leave the visible blend intact. The new frame
        // fades under the previous one, not over a half-finished animation.
        if let previousCover = anchor.cover {
            window.insertSubview(snapshot, belowSubview: previousCover)
        } else {
            window.addSubview(snapshot)
        }
        anchor.cover = snapshot
        UIView.animate(withDuration: 0.25, delay: 0, options: [.curveEaseInOut, .allowUserInteraction]) {
            snapshot.alpha = 0
        } completion: { _ in
            snapshot.removeFromSuperview()
        }
    }
}
#endif
