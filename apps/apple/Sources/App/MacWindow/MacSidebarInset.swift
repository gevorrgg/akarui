#if os(macOS)
import SwiftUI

/// The window controls and profile share a baseline in windowed and full-screen
/// modes. Adjust only the list's inset, not the enclosing system glass or constraints.
struct MacSidebarInset: NSViewRepresentable {
    func makeNSView(context: Context) -> ListAnchor { ListAnchor() }

    func updateNSView(_ view: ListAnchor, context: Context) {}

    final class ListAnchor: NSView {
        private static let rowOrigin: CGFloat = 57
        private weak var list: NSScrollView?
        private var insetsChanged: NSKeyValueObservation?
        private var isUpdating = false

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            NotificationCenter.default.removeObserver(self)
            insetsChanged = nil
            list = nil
            guard let window, let list = enclosingScrollView else { return }
            self.list = list
            insetsChanged = list.observe(\.contentInsets) { [weak self] _, _ in
                MainActor.assumeIsolated { self?.align() }
            }
            NotificationCenter.default.addObserver(self, selector: #selector(align),
                                                   name: NSWindow.didUpdateNotification, object: window)
            align()
        }

        @objc private func align() {
            guard !isUpdating, let window, let list, !list.bounds.isEmpty else { return }
            let top = window.frame.height - list.convert(list.bounds, to: nil).maxY
            guard top >= 0, top < Self.rowOrigin else { return }
            let inset = Self.rowOrigin - top
            guard list.automaticallyAdjustsContentInsets || list.contentInsets.top != inset else { return }

            isUpdating = true
            defer { isUpdating = false }
            let clip = list.contentView
            let atTop = clip.bounds.minY <= -list.contentInsets.top + 1
            list.automaticallyAdjustsContentInsets = false
            list.contentInsets.top = inset
            if atTop {
                clip.scroll(to: NSPoint(x: clip.bounds.minX, y: -inset))
                list.reflectScrolledClipView(clip)
            }
        }
    }
}
#endif
