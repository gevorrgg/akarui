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
/// Only native toolbar glass needs to be remembered, not the page beneath it.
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

    /// AppKit can still be showing the old page when the first capture arrives.
    /// Don't paste a rectangle of the opposite theme around a button. The strip
    /// below each platter contains only the page and the tail of its shadow.
    static func matchesBackdrop(_ patches: [Patch], in screenshot: CGImage) -> Bool {
        for patch in patches {
            let place = patch.placeInScreenshot
            let strip = CGRect(x: place.minX, y: place.maxY - 4, width: place.width, height: 4)
            let localStrip = strip.offsetBy(dx: -place.minX, dy: -place.minY)
            guard let live = screenshot.cropping(to: strip), let saved = patch.image.cropping(to: localStrip),
                  let liveLevel = brightness(of: live), let savedLevel = brightness(of: saved),
                  abs(liveLevel - savedLevel) < 24 else { return false }
        }
        return true
    }

    private static func brightness(of strip: CGImage) -> Int? {
        guard let sample = CGContext(data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 1,
                                     space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue) else { return nil }
        sample.draw(strip, in: CGRect(x: 0, y: 0, width: 1, height: 1))
        return sample.data.map { Int($0.load(as: UInt8.self)) }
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
            let edgeWidth: CGFloat = patch.placeInScreenshot.minX == 0 ? 6 : softEdgeWidth
            guard let softEdges = softEdgeMask(width: patch.image.width, height: patch.image.height, edgeInPixels: edgeWidth * screenScale) else {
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

    enum Region {
        /// Include the detached sidebar cap and the surrounding shadows.
        case appearance
        /// Ink contrast applies to glass buttons, never the entire sidebar.
        case buttons
    }

    /// Regions of the window capture, in pixels from its top left.
    static func placesOfGlass(in window: NSWindow, for region: Region = .appearance) -> [CGRect] {
        screenScale = window.backingScaleFactor
        let capture = WindowScreenshot.captureFrame(of: window)
        let margin = window.frame.minX - capture.minX
        let wholeScreenshot = CGRect(x: 0, y: 0, width: capture.width * screenScale, height: capture.height * screenScale)
        let padding = region == .appearance ? marginAroundGlass : 0
        let panel = window.fullScreenToolbarPanel
        return MacToolbarGeometry.glassFrames(in: window, includingSidebar: region == .appearance).compactMap { frame in
            var rect = frame.insetBy(dx: -padding, dy: -padding)
            if let panel, rect.minX <= 0 {
                // Never retain the profile row below the panel. Only the glass
                // and a few points of plain backdrop for blending belong here.
                rect.size.height = min(rect.maxY, panel.frame.height + 4) - rect.minY
            }
            let pixels = CGRect(x: (rect.minX + margin) * screenScale, y: (rect.minY + margin) * screenScale,
                                width: rect.width * screenScale, height: rect.height * screenScale)
                .integral.intersection(wholeScreenshot)
            return pixels.isEmpty ? nil : pixels
        }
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
