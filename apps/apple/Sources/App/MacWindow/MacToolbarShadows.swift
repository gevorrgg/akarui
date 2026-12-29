#if os(macOS)
import AppKit
import QuartzCore

/// AppKit moves the glass buttons to a separate, shallow window in full screen.
/// Its last few points cannot contain the entire shadow. Blend the native shadow
/// into its continuation on the page, without resizing the toolbar or its hit area.
@MainActor
final class MacToolbarShadows {
    private weak var toolbarLayer: CALayer?
    private let toolbarMask = CAGradientLayer()
    private let continuation = CALayer()
    private let continuationMask = CAGradientLayer()
    private let shadow = CALayer()
    private var buttonFrames: [CGRect] = []
    private var controlFrames: [CGRect] = []

    init() {
        continuation.addSublayer(shadow)
        continuation.mask = continuationMask
        // Match the falloff of the floating controls in a normal window.
        shadow.shadowColor = NSColor.black.cgColor
        shadow.shadowRadius = 18
        shadow.shadowOpacity = 0.20
        shadow.shadowOffset = CGSize(width: 0, height: 6.5)
    }

    func update(in window: NSWindow, toolbar: NSView) {
        guard let layer = toolbar.layer, !layer.bounds.isEmpty,
              layer.mask == nil || layer.mask === toolbarMask,
              let page = window.contentView?.layer else {
            remove()
            return
        }

        // A scroll or a repaint of the page does not change toolbar geometry.
        // Only measure the surrounding glass when AppKit actually moves a control.
        let controls = window.toolbar?.visibleItems?.compactMap { action -> CGRect? in
            guard let view = action.view, view.window === toolbar.window else { return nil }
            return view.convert(view.bounds, to: nil)
        } ?? []
        if toolbarLayer === layer, layer.mask === toolbarMask, toolbarMask.frame == layer.bounds,
           !controls.isEmpty, controls == controlFrames, !buttonFrames.isEmpty,
           window.isKeyWindow == (continuation.superlayer === page) { return }
        let frames = MacToolbarGeometry.glassFrames(in: window)
        let showShadow = window.isKeyWindow && !frames.isEmpty
        let height = layer.bounds.height
        let area = CGRect(x: 0, y: 0, width: layer.bounds.width, height: height + 48)
        guard toolbarLayer !== layer || layer.mask !== toolbarMask || toolbarMask.frame != layer.bounds
                || frames != buttonFrames || showShadow != (continuation.superlayer === page) else { return }

        CATransaction.begin()
        CATransaction.setDisableActions(true)
        defer { CATransaction.commit() }
        if toolbarLayer !== layer { remove() }
        toolbarLayer = layer
        buttonFrames = frames
        controlFrames = controls

        // Both masks use the same boundary, measured from the real glass, so
        // neither the buttons nor their shadows are drawn twice at the join.
        let glassBottom = frames.map(\.maxY).max() ?? height - 8
        let start = min(height, max(0, glassBottom))
        // Leave the native separator below the blend. Its final pixel would
        // otherwise still show through a nearly transparent last gradient stop.
        let end = max(start, height - 2)
        let opaque = NSColor.black.cgColor
        let clear = NSColor.clear.cgColor
        toolbarMask.frame = layer.bounds
        // The full-screen panel counts down from the top, but the title bar
        // used for the return snapshot counts up from the bottom.
        toolbarMask.startPoint = CGPoint(x: 0.5, y: toolbar.isFlipped ? 0 : 1)
        toolbarMask.endPoint = CGPoint(x: 0.5, y: toolbar.isFlipped ? 1 : 0)
        toolbarMask.colors = [opaque, opaque, clear]
        toolbarMask.locations = [0, NSNumber(value: start / height), NSNumber(value: end / height)]
        layer.mask = toolbarMask
        guard showShadow else {
            continuation.removeFromSuperlayer()
            return
        }

        let path = CGMutablePath()
        for frame in frames {
            let radius = min(frame.width, frame.height) / 2
            path.addRoundedRect(in: frame, cornerWidth: radius, cornerHeight: radius)
        }
        continuation.frame = area
        continuationMask.frame = continuation.bounds
        continuationMask.colors = [clear, clear, opaque, opaque]
        continuationMask.locations = [0, NSNumber(value: start / area.height), NSNumber(value: end / area.height), 1]
        shadow.frame = continuation.bounds
        shadow.shadowPath = path
        if continuation.superlayer !== page { page.addSublayer(continuation) }
    }

    func remove() {
        guard toolbarLayer != nil || continuation.superlayer != nil else { return }
        if toolbarLayer?.mask === toolbarMask { toolbarLayer?.mask = nil }
        toolbarLayer = nil
        continuation.removeFromSuperlayer()
        buttonFrames = []
        controlFrames = []
    }
}
#endif
