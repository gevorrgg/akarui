#if os(macOS)
import AppKit
import QuartzCore

/// During a dissolve, dark ink on light glass and light ink on dark glass
/// cancel each other halfway through. Keep the actual system symbol legible
/// without replacing the button, its glass or its shadow.
@MainActor
enum ToolbarSymbolContrast {
    static func layers(in window: NSWindow, from start: CGImage, to end: CGImage) -> [CALayer] {
        guard start.width == end.width, start.height == end.height else { return [] }
        let scale = window.backingScaleFactor
        let buttons = ToolbarGlassCache.placesOfGlass(in: window, for: .buttons)
        return buttons.compactMap { button in
            // Stay inside the platter. The outer rim also changes polarity.
            let inset = button.height / 6
            let area = button.insetBy(dx: inset, dy: inset).integral
            guard let before = samples(of: start, in: area), let after = samples(of: end, in: area),
                  let first = before.first, let last = after.first else { return nil }
            let glassChange = Int(last) - Int(first)
            guard abs(glassChange) > 100,
                  let mask = symbolMask(in: area, before: before, after: after, glassChange: glassChange) else { return nil }

            let layer = CALayer()
            layer.frame = CGRect(x: area.minX / scale, y: (CGFloat(start.height) - area.maxY) / scale,
                                 width: area.width / scale, height: area.height / scale)
            let symbol = CALayer()
            symbol.frame = layer.bounds
            symbol.contents = mask
            layer.mask = symbol
            layer.opacity = 0
            animateInk(on: layer, becomingLight: glassChange > 0)
            return layer
        }
    }

    /// Both captures contain the same glyph. Its change differs from that of
    /// the glass by the sum of its two endpoint contrasts. Discard small
    /// variations in the material so we never draw an opaque button background.
    private static func symbolMask(in area: CGRect, before: [UInt8], after: [UInt8], glassChange: Int) -> CGImage? {
        let width = Int(area.width)
        let height = Int(area.height)
        guard before.count == width * height, after.count == before.count,
              let mask = Bitmap.makeCanvas(width: width, height: height, colorSpace: nil, bytesPerRow: width * 4),
              let pixels = mask.data?.assumingMemoryBound(to: UInt32.self) else { return nil }
        for index in before.indices {
            let change = Int(after[index]) - Int(before[index])
            let contrast = max(0, abs(change - glassChange) - 12)
            pixels[index] = UInt32(min(255, contrast)) << 24
        }
        return mask.makeImage()
    }

    /// Only the ink changes polarity at the midpoint. Its strength returns
    /// smoothly to zero as the native contrast comes back.
    private static func animateInk(on layer: CALayer, becomingLight: Bool) {
        let ink = CAKeyframeAnimation(keyPath: "backgroundColor")
        let white = NSColor.white.cgColor
        let black = NSColor.black.cgColor
        ink.values = becomingLight ? [white, black] : [black, white]
        ink.calculationMode = .discrete
        ink.keyTimes = [0, 0.5, 1]
        ink.duration = ThemeCrossfade.fadeDuration
        let strength = CAKeyframeAnimation(keyPath: "opacity")
        strength.values = [0, 0.15, 0.86, 0.15, 0]
        strength.duration = ThemeCrossfade.fadeDuration
        layer.add(ink, forKey: "ink")
        layer.add(strength, forKey: "contrast")
    }

    private static func samples(of screenshot: CGImage, in area: CGRect) -> [UInt8]? {
        guard !area.isEmpty, let crop = screenshot.cropping(to: area),
              let context = CGContext(data: nil, width: crop.width, height: crop.height,
                                      bitsPerComponent: 8, bytesPerRow: crop.width,
                                      space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue),
              let bytes = context.data?.assumingMemoryBound(to: UInt8.self) else { return nil }
        context.draw(crop, in: CGRect(origin: .zero, size: area.size))
        return withExtendedLifetime(context) {
            Array(UnsafeBufferPointer(start: bytes, count: crop.width * crop.height))
        }
    }
}
#endif
