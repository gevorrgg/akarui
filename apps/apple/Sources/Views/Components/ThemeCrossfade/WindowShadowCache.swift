#if os(macOS)
import AppKit

/// Remembers the window's border (the thin lines the window server draws around its edge, darker or
/// lighter in each theme) and its shadow, in the light and in the dark theme.
///
/// Why: under the cover, the live window takes on the new theme's border at once, and it showed
/// around the screenshot of the old theme: a dark border around a window that was still light. The
/// cover can darken what is under it, but never lighten it. So while the cover is up the live
/// window's border and shadow are hidden, and the cover's screenshots carry them instead: the first
/// screenshot as it was taken, the later ones with the new theme's border and shadow painted in,
/// remembered from an earlier screenshot in that theme (in memory and on disk).
///
/// Only the very first change to a theme has nothing remembered; then the screenshots leave the
/// border and shadow out and the live window's show through (`removingShadow`).
@MainActor
enum WindowShadowCache {
    private static var rememberedShadows: [String: CGImage] = [:]
    private static let disk = CachedPictureFolder(named: "ThemeRim")

    /// The border and shadow of the theme for the window at its current size, if remembered.
    static func remembered(for window: NSWindow, isDark: Bool) -> CGImage? {
        guard !window.styleMask.contains(.fullScreen) else { return nil }
        let scale = window.backingScaleFactor
        let margin = WindowScreenshot.marginAroundWindow
        let width = Int(((window.frame.width + 2 * margin) * scale).rounded())
        let height = Int(((window.frame.height + 2 * margin) * scale).rounded())
        let name = cacheName(window, isDark, width, height)
        if let shadow = rememberedShadows[name] {
            return shadow
        }
        if let shadow = disk.load(name) {
            rememberedShadows[name] = shadow
            return shadow
        }
        return nil
    }

    /// Cuts the border and shadow out of a screenshot taken with them, and remembers them.
    static func remember(from screenshot: CGImage, of window: NSWindow, isDark: Bool) {
        guard !window.styleMask.contains(.fullScreen) else { return }
        guard let shadowArea = WindowShadowMask.mask(of: window, width: screenshot.width, height: screenshot.height),
              let shadowOnly = drawing(screenshot, over: nil, onlyWithin: shadowArea) else {
            return
        }
        let name = cacheName(window, isDark, screenshot.width, screenshot.height)
        rememberedShadows[name] = shadowOnly
        disk.save(shadowOnly, as: name)
    }

    /// A screenshot of the window, with the remembered border and shadow painted around it.
    static func painting(_ shadow: CGImage, into screenshot: CGImage, of window: NSWindow) -> CGImage {
        guard shadow.width == screenshot.width, shadow.height == screenshot.height,
              let shadowArea = WindowShadowMask.mask(of: window, width: screenshot.width, height: screenshot.height) else {
            return screenshot
        }
        return drawing(shadow, over: screenshot, onlyWithin: shadowArea) ?? screenshot
    }

    /// A screenshot taken with border and shadow, made fit to show over the live window, which has
    /// them too (shown twice, they looked dark).
    ///
    /// Outside the window the screenshot is made clear, so the live window's own border and shadow
    /// show. At the rounded corners the window's edge is smoothed and partly transparent; there the
    /// border showed twice as a dark stepped line, so the screenshot is made exactly as transparent
    /// as the window alone is there. Where the window is fully opaque, the screenshot stays as it was,
    /// including the inner line of the border.
    static func removingShadow(from screenshot: CGImage, of window: NSWindow) -> CGImage {
        guard !window.styleMask.contains(.fullScreen) else { return screenshot }
        let width = screenshot.width
        let height = screenshot.height
        guard let windowAlone = WindowScreenshot.withoutShadow(of: window), windowAlone.width <= width, windowAlone.height <= height,
              let colorSpace = screenshot.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB),
              let result = Bitmap.readablePixels(of: screenshot, colorSpace: colorSpace), let resultData = result.data,
              let windowAloneCanvas = Bitmap.readablePixels(of: windowAlone, colorSpace: colorSpace, canvasSize: (width, height)),
              let windowAloneData = windowAloneCanvas.data else {
            return screenshot
        }

        let pixelCount = width * height
        let resultPixels = resultData.bindMemory(to: UInt32.self, capacity: pixelCount)
        let windowAlonePixels = windowAloneData.bindMemory(to: UInt32.self, capacity: pixelCount)
        for index in 0..<pixelCount where Pixel.alpha(windowAlonePixels[index]) != 0xFF {
            resultPixels[index] = Pixel.matchingTransparency(of: resultPixels[index], to: windowAlonePixels[index])
        }
        return result.makeImage() ?? screenshot
    }

    /// The image only where the mask lets it through, and elsewhere what is under it (or nothing).
    private static func drawing(_ image: CGImage, over background: CGImage?, onlyWithin mask: CGImage) -> CGImage? {
        guard let canvas = Bitmap.makeCanvas(width: image.width, height: image.height,
                                             colorSpace: (background ?? image).colorSpace) else {
            return nil
        }
        let wholeImage = CGRect(x: 0, y: 0, width: image.width, height: image.height)
        canvas.setBlendMode(.copy)
        if let background {
            canvas.draw(background, in: wholeImage)
        }
        canvas.clip(to: wholeImage, mask: mask)
        canvas.draw(image, in: wholeImage)
        return canvas.makeImage()
    }

    /// The cache name: the theme, whether the window is in front, and the screenshot's size.
    private static func cacheName(_ window: NSWindow, _ isDark: Bool, _ width: Int, _ height: Int) -> String {
        "\(isDark ? "dark" : "light")-\(window.isKeyWindow ? "front" : "behind")-\(width)x\(height)"
    }
}

/// Reads and changes one pixel: 32 bits, premultiplied, alpha in the top byte.
private enum Pixel {
    static func alpha(_ pixel: UInt32) -> UInt32 {
        pixel >> 24
    }

    /// The screenshot's pixel, with its colour (the border's line in it) kept but made exactly as
    /// transparent as the window alone is at that point. Fully clear where the window alone is clear,
    /// or where the screenshot is more transparent than the window alone.
    static func matchingTransparency(of screenshotPixel: UInt32, to windowAlonePixel: UInt32) -> UInt32 {
        let windowAlpha = alpha(windowAlonePixel)
        let screenshotAlpha = alpha(screenshotPixel)
        guard windowAlpha > 0, screenshotAlpha >= windowAlpha else {
            return windowAlonePixel
        }

        // The colour channels are premultiplied, so each is scaled by the change of alpha.
        var result = windowAlpha << 24
        for channelShift: UInt32 in [0, 8, 16] {
            let channel = screenshotPixel >> channelShift & 0xFF
            result |= (channel * windowAlpha / screenshotAlpha) << channelShift
        }
        return result
    }
}

/// Where the border and shadow are in a screenshot of the window: everywhere except where the
/// window is fully opaque, one point in from its edge. Kept while the window keeps its size.
@MainActor
private enum WindowShadowMask {
    /// How far into the window the border reaches, in points: its inner line.
    private static let borderDepth: CGFloat = 1
    /// How large a box at each corner is looked at for the rounded edge, in points.
    private static let cornerBoxSize: CGFloat = 40

    private struct Key: Hashable {
        let windowNumber: Int
        let width: Int
        let height: Int
    }

    private static var masks: [Key: CGImage] = [:]

    /// The mask: 255 (let through) for the border and shadow, 0 for the inside of the window.
    ///
    /// The window is opaque except at its rounded corners, so only the corners are looked at pixel
    /// by pixel: looking at every pixel took a second or two on the first theme change.
    static func mask(of window: NSWindow, width: Int, height: Int) -> CGImage? {
        let key = Key(windowNumber: window.windowNumber, width: width, height: height)
        if let mask = masks[key] {
            return mask
        }

        guard let windowAlone = WindowScreenshot.withoutShadow(of: window), windowAlone.width <= width, windowAlone.height <= height,
              let colorSpace = CGColorSpace(name: CGColorSpace.sRGB),
              let windowAloneCanvas = Bitmap.readablePixels(of: windowAlone, colorSpace: colorSpace),
              let windowAloneData = windowAloneCanvas.data else {
            return nil
        }

        let geometry = Geometry(
            maskWidth: width, maskHeight: height,
            windowWidth: windowAlone.width, windowHeight: windowAlone.height,
            borderDepthInPixels: Int((borderDepth * window.backingScaleFactor).rounded(.up)),
            cornerSize: min(Int(cornerBoxSize * window.backingScaleFactor), windowAlone.width / 2, windowAlone.height / 2)
        )
        let windowAlonePixels = windowAloneData.bindMemory(to: UInt32.self, capacity: windowAlone.width * windowAlone.height)
        let bytes = maskBytes(geometry, windowAlonePixels: windowAlonePixels)

        guard let mask = Bitmap.grayscaleMask(bytes: bytes, width: width, height: height) else {
            return nil
        }
        if masks.count > 8 {
            masks = [:]
        }
        masks[key] = mask
        return mask
    }

    /// The sizes the mask is computed from, in pixels. The window alone is centred in the mask.
    private struct Geometry {
        let maskWidth: Int
        let maskHeight: Int
        let windowWidth: Int
        let windowHeight: Int
        let borderDepthInPixels: Int
        let cornerSize: Int

        /// Where the window's left edge is in the mask.
        var windowLeft: Int { (maskWidth - windowWidth) / 2 }
        /// Where the window's top edge is in the mask, counted from the top.
        var windowTop: Int { maskHeight - windowHeight - (maskHeight - windowHeight) / 2 }
        var isWindowLargeEnough: Bool { windowWidth > 2 * borderDepthInPixels && windowHeight > 2 * borderDepthInPixels }
    }

    private static func maskBytes(_ geometry: Geometry, windowAlonePixels: UnsafeMutablePointer<UInt32>) -> [UInt8] {
        var bytes = [UInt8](repeating: 255, count: geometry.maskWidth * geometry.maskHeight)
        bytes.withUnsafeMutableBufferPointer { buffer in
            guard let maskStart = buffer.baseAddress, geometry.isWindowLargeEnough else {
                return
            }
            clearInsideOfWindow(maskStart, geometry)
            markRoundedCorners(maskStart, geometry, windowAlonePixels: windowAlonePixels)
        }
        return bytes
    }

    /// Clears the whole window, one border depth in from its edge.
    private static func clearInsideOfWindow(_ maskStart: UnsafeMutablePointer<UInt8>, _ geometry: Geometry) {
        let depth = geometry.borderDepthInPixels
        for row in (geometry.windowTop + depth)..<(geometry.windowTop + geometry.windowHeight - depth) {
            let rowStart = maskStart + row * geometry.maskWidth + geometry.windowLeft + depth
            rowStart.update(repeating: 0, count: geometry.windowWidth - 2 * depth)
        }
    }

    /// Lets the border through again, one border depth around every pixel of the four corners that
    /// is not fully opaque.
    private static func markRoundedCorners(_ maskStart: UnsafeMutablePointer<UInt8>, _ geometry: Geometry,
                                           windowAlonePixels: UnsafeMutablePointer<UInt32>) {
        let corner = geometry.cornerSize
        let depth = geometry.borderDepthInPixels
        let cornerColumns = [0..<corner, (geometry.windowWidth - corner)..<geometry.windowWidth]
        let cornerRows = [0..<corner, (geometry.windowHeight - corner)..<geometry.windowHeight]
        for rows in cornerRows {
            for columns in cornerColumns {
                for row in rows {
                    for column in columns where Pixel.alpha(windowAlonePixels[row * geometry.windowWidth + column]) != 0xFF {
                        let maskRow = geometry.windowTop + row
                        let maskColumn = geometry.windowLeft + column
                        for markedRow in max(0, maskRow - depth)...min(geometry.maskHeight - 1, maskRow + depth) {
                            let firstColumn = max(0, maskColumn - depth)
                            let lastColumn = min(geometry.maskWidth - 1, maskColumn + depth)
                            (maskStart + markedRow * geometry.maskWidth + firstColumn).update(repeating: 255, count: lastColumn - firstColumn + 1)
                        }
                    }
                }
            }
        }
    }
}
#endif
