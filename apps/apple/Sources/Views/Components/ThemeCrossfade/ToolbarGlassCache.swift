#if os(macOS)
import AppKit

/// Remembers how the glass of the toolbar buttons looks in the light and in the dark theme, so the
/// theme fade need not wait for it.
///
/// That glass flickers between light and dark for about 0.7 s after a theme change before it
/// settles. Once the window has settled, the glass is cut out of its screenshot and kept, in memory
/// and on disk; on the next change to that theme it is painted into the new screenshot. It cannot be
/// learnt in advance: the glass takes its look from what lies under it, so the whole app would have
/// to change its theme unseen for a second and a half.
///
/// The glass is found by AppKit's private class name, `NSToolbarPlatterView`; a window without it
/// needs nothing remembered.
@MainActor
enum ToolbarGlassCache {
    /// A piece cut out of a screenshot, and where it belongs, in the screenshot's pixels counted
    /// from the top left.
    struct Patch {
        let placeInScreenshot: CGRect
        let image: CGImage
    }

    /// How far a piece reaches past the glass, to take in the glass's own shadow, in points.
    private static let marginAroundGlass: CGFloat = 14
    /// How wide the piece's edge is that blends softly into the screenshot, in points.
    private static let softEdgeWidth: CGFloat = 10

    private static var rememberedPatches: [String: [Patch]] = [:]
    private static let disk = CachedPictureFolder(named: "ThemeGlass")
    /// The screenshots' pixels per point, as last seen.
    private static var screenScale: CGFloat = 2

    /// The toolbar glass of the theme, if it was remembered for the glass where it is now.
    /// - Returns: The pieces; an empty list when the window has no toolbar glass; nil when the
    ///   glass of this theme is not known yet.
    static func remembered(for window: NSWindow, isDark: Bool) -> [Patch]? {
        let glassPlaces = placesOfGlass(in: window)
        if glassPlaces.isEmpty {
            return []
        }

        let name = cacheName(window, isDark, glassPlaces)
        if let patches = rememberedPatches[name] {
            return patches
        }
        if let patches = loadFromDisk(name, glassPlaces) {
            rememberedPatches[name] = patches
            return patches
        }
        return nil
    }

    /// Cuts the toolbar glass out of a screenshot of the settled window and remembers it.
    static func remember(from screenshot: CGImage, of window: NSWindow, isDark: Bool) {
        let glassPlaces = placesOfGlass(in: window)
        guard !glassPlaces.isEmpty else {
            return
        }

        let patches = glassPlaces.compactMap { place in
            screenshot.cropping(to: place).map { Patch(placeInScreenshot: place, image: $0) }
        }
        let everyPieceCutWhole = patches.count == glassPlaces.count
            && patches.allSatisfy { CGFloat($0.image.width) == $0.placeInScreenshot.width }
        guard everyPieceCutWhole else {
            return
        }

        let name = cacheName(window, isDark, glassPlaces)
        rememberedPatches[name] = patches
        for (index, patch) in patches.enumerated() {
            disk.save(patch.image, as: "\(name)-\(index)")
        }
    }

    /// The screenshot with the remembered glass painted into it. Each piece is larger than the
    /// glass (its shadow reaches past it) and blends softly into the screenshot towards its edges.
    static func painting(_ patches: [Patch], into screenshot: CGImage) -> CGImage {
        guard !patches.isEmpty,
              let canvas = Bitmap.makeCanvas(width: screenshot.width, height: screenshot.height, colorSpace: screenshot.colorSpace) else {
            return screenshot
        }

        // Core Graphics counts from the bottom left; the patches' places from the top left.
        let height = CGFloat(screenshot.height)
        canvas.draw(screenshot, in: CGRect(x: 0, y: 0, width: screenshot.width, height: screenshot.height))
        for patch in patches {
            guard let softEdges = softEdgeMask(width: patch.image.width, height: patch.image.height, edgeInPixels: softEdgeWidth * screenScale) else {
                continue
            }
            let place = patch.placeInScreenshot
            let placeFromBottom = CGRect(x: place.minX, y: height - place.maxY, width: place.width, height: place.height)
            canvas.saveGState()
            canvas.clip(to: placeFromBottom, mask: softEdges)
            canvas.draw(patch.image, in: placeFromBottom)
            canvas.restoreGState()
        }
        return canvas.makeImage() ?? screenshot
    }

    /// A mask that is fully opaque inside and fades smoothly to nothing over its outer
    /// `edgeInPixels` pixels.
    private static func softEdgeMask(width: Int, height: Int, edgeInPixels: CGFloat) -> CGImage? {
        var bytes = [UInt8](repeating: 0, count: width * height)
        for row in 0..<height {
            let distanceFromTopOrBottom = CGFloat(min(row, height - 1 - row))
            for column in 0..<width {
                let distanceFromSide = CGFloat(min(column, width - 1 - column))
                let distanceFromEdge = min(distanceFromTopOrBottom, distanceFromSide)
                let opacity = min(1, distanceFromEdge / edgeInPixels)
                bytes[row * width + column] = UInt8(smoothStep(opacity) * 255)
            }
        }
        return Bitmap.grayscaleMask(bytes: bytes, width: width, height: height)
    }

    /// Eases a value from 0 to 1 so it starts and ends gently.
    private static func smoothStep(_ value: CGFloat) -> CGFloat {
        value * value * (3 - 2 * value)
    }

    /// The cache name: the theme, whether the window is in front (glass looks different in a
    /// window behind), and where the glass is.
    private static func cacheName(_ window: NSWindow, _ isDark: Bool, _ glassPlaces: [CGRect]) -> String {
        let places = glassPlaces.map { "\(Int($0.minX))_\(Int($0.minY))_\(Int($0.width))_\(Int($0.height))" }.joined(separator: "-")
        return "\(isDark ? "dark" : "light")-\(window.isKeyWindow ? "front" : "behind")-\(places)"
    }

    /// Where the toolbar glass, with its shadow, is in a screenshot of the window, in pixels from
    /// the top left.
    private static func placesOfGlass(in window: NSWindow) -> [CGRect] {
        guard let frameView = window.contentView?.superview else {
            return []
        }

        screenScale = window.backingScaleFactor
        let margin = WindowScreenshot.marginAroundWindow
        let windowHeight = frameView.bounds.height
        let wholeScreenshot = CGRect(x: 0, y: 0,
                                     width: (frameView.bounds.width + 2 * margin) * screenScale,
                                     height: (windowHeight + 2 * margin) * screenScale)
        return glassViews(in: frameView).map { glass in
            let rect = glass.convert(glass.bounds, to: frameView).insetBy(dx: -marginAroundGlass, dy: -marginAroundGlass)
            let top = (frameView.isFlipped ? rect.minY : windowHeight - rect.maxY) + margin
            return CGRect(x: (rect.minX + margin) * screenScale, y: top * screenScale,
                          width: rect.width * screenScale, height: rect.height * screenScale)
                .integral.intersection(wholeScreenshot)
        }
    }

    private static func glassViews(in view: NSView) -> [NSView] {
        if String(describing: type(of: view)) == "NSToolbarPlatterView" {
            return view.isHiddenOrHasHiddenAncestor ? [] : [view]
        }
        return view.subviews.flatMap(glassViews(in:))
    }

    private static func loadFromDisk(_ name: String, _ glassPlaces: [CGRect]) -> [Patch]? {
        var patches: [Patch] = []
        for (index, place) in glassPlaces.enumerated() {
            guard let image = disk.load("\(name)-\(index)"),
                  CGFloat(image.width) == place.width, CGFloat(image.height) == place.height else {
                return nil
            }
            patches.append(Patch(placeInScreenshot: place, image: image))
        }
        return patches
    }
}
#endif
