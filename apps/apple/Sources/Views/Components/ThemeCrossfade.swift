#if os(macOS)
import AppKit
import ImageIO
import QuartzCore
import UniformTypeIdentifiers

/// A change of colours or of light and dark fades smoothly over the whole window, the system's glass
/// included, in one fade.
///
/// Glass (the sidebar, the search field, the toolbar's buttons) is drawn by the system from what lies
/// under it, and takes on a new look in its own time: a fade over the live window showed it switching
/// at once, or later, or moving on its own. So the fade is between two still pictures of the window
/// as the window server shows it, glass included. A cover (a window of its own, over the window)
/// shows the window as it was; the new look comes in under it; a moment later the cover fades to a
/// picture of the window in its new look, and goes once the window under it is just as the picture.
///
/// The glass of the toolbar's buttons is slower: it flips between light and dark for about 0.7 s
/// before it settles. So how it looks in light and in dark is kept, and put into the new picture:
/// everything then fades at once. It is kept from the pictures of every change, and on disk, so that
/// only the very first change to a look waits for the glass to settle. (It cannot be found
/// beforehand: the glass takes its look from what lies under it, so the whole app would have to
/// change its look unseen for a second and a half.)
///
/// Where a picture cannot be taken, the window's layer cross-fades as before.
@MainActor
enum ThemeCrossfade {
    static let duration: TimeInterval = 0.3

    /// Changes the look of every window between two pictures of it.
    static func change(wasDark: Bool, isDark: Bool, _ apply: () -> Void) {
        for window in NSApp.windows where isCovered(window) {
            let id = ObjectIdentifier(window)
            if let fade = fades[id] {
                fade.lookChanges(glass: Glass.kept(for: window, isDark: isDark), rim: Rim.kept(for: window, isDark: isDark), isDark: isDark)
                continue
            }

            if let picture = WindowPicture.take(window) {
                Glass.keep(from: picture, of: window, isDark: wasDark)
                if window.hasShadow {
                    Rim.keep(from: picture, of: window, isDark: wasDark)
                }
                fades[id] = WindowFade(window: window, before: picture, glass: Glass.kept(for: window, isDark: isDark),
                                       rim: Rim.kept(for: window, isDark: isDark), isDark: isDark) {
                    fades[id] = nil
                }
            } else if let layer = window.contentView?.superview?.layer {
                addFade(to: layer)
            }
        }

        apply()
        for fade in fades.values {
            fade.keepRimOff()
        }
    }

    private static func isCovered(_ window: NSWindow) -> Bool {
        window.isVisible && window.level == .normal && !(window is CoverWindow)
    }

    private static var fades: [ObjectIdentifier: WindowFade] = [:]

    private static func addFade(to layer: CALayer) {
        let fade = CATransition()
        fade.type = .fade
        fade.duration = duration
        fade.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        layer.add(fade, forKey: "theme-crossfade")
    }
}

/// When a window has settled: whether it has stayed as it is for a while, looked at on every frame.
@MainActor
private struct Stillness {
    /// How long the window must stay as it is to count as settled.
    static let stillTime: TimeInterval = 0.2

    private var lastLook: CGImage?
    private var stillSince = Date()

    mutating func reset() {
        lastLook = nil
    }

    /// Looks at the window once more; nil when no picture can be taken.
    mutating func isSettled(_ window: NSWindow) -> Bool? {
        guard let now = WindowPicture.glance(window) else {
            return nil
        }

        if let lastLook, WindowPicture.isSame(now, lastLook) {
            return Date().timeIntervalSince(stillSince) >= Self.stillTime
        }
        lastLook = now
        stillSince = Date()
        return false
    }
}

/// The fade of one window: the cover over it, the wait for the new look to come in, the fade, and
/// the wait for the window to be just as the picture before the cover goes.
@MainActor
private final class WindowFade {
    /// From the change to the picture, when the glass is known: the window redraws at once, the
    /// system's controls a frame or two later.
    private static let firstLook: TimeInterval = 0.15
    /// Something may move all the time (a running animation): the cover goes by then, whatever moves.
    private static let longestWait: TimeInterval = 2

    private weak var window: NSWindow?
    private let cover: CoverWindow
    private let finished: () -> Void

    /// The glass of the new look, to put into the picture; nil when it is not known yet.
    private var glass: [Glass.Patch]?
    /// The rim and shadow of the new look, to put into the picture.
    private var rim: CGImage?
    /// Whether the live window's rim and shadow are off while the cover is up, the pictures
    /// having them instead: whenever the new look's rim is known.
    private let isRimOff: Bool
    private var isDark: Bool
    private var timer: Timer?
    private var changed = Date()
    /// What the cover shows (or fades to); nil before the new look is shown.
    private var shown: CGImage?
    private var stillness = Stillness()

    init(window: NSWindow, before picture: CGImage, glass: [Glass.Patch]?, rim: CGImage?, isDark: Bool,
         finished: @escaping () -> Void) {
        self.window = window
        self.glass = glass
        self.rim = rim
        self.isDark = isDark
        self.finished = finished
        isRimOff = rim != nil && window.hasShadow
        cover = CoverWindow(over: window, showing: isRimOff ? picture : Rim.withoutRim(picture, of: window))
        window.addChildWindow(cover, ordered: .above)
        if isRimOff {
            window.hasShadow = false
        }
        timer = Timer.scheduledTimer(withTimeInterval: 1.0 / 60, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.lookAtWindow() }
        }
    }

    /// The look changed again: the cover goes on from what it shows now, and the waits start again.
    func lookChanges(glass: [Glass.Patch]?, rim: CGImage?, isDark: Bool) {
        self.glass = glass
        self.rim = rim ?? self.rim
        self.isDark = isDark
        changed = Date()
        shown = nil
        stillness.reset()
    }

    /// The window takes its shadow back when its look changes; under the cover it showed twice.
    func keepRimOff() {
        if isRimOff, let window, window.hasShadow {
            window.hasShadow = false
        }
    }

    /// The window as it looks now, with the rim of its look: put in when the live window's is off,
    /// else the live one, but for the window's edges (`Rim.withoutRim`).
    private func picture(from taken: CGImage, of window: NSWindow) -> CGImage {
        if isRimOff, let rim {
            return Rim.put(rim, into: taken, of: window)
        }
        return Rim.withoutRim(taken, of: window)
    }

    private func lookAtWindow() {
        guard let window, window.isVisible, let frameView = window.contentView?.superview?.layer else {
            end()
            return
        }

        keepRimOff()
        skipFades(in: frameView)
        let sinceChange = Date().timeIntervalSince(changed)
        guard sinceChange >= Self.firstLook, !cover.isFading else {
            return
        }

        // The glass is known: the new look is shown at once, with it.
        if shown == nil, let glass, let taken = WindowPicture.take(window) {
            show(Glass.put(glass, into: picture(from: taken, of: window)))
            return
        }

        guard let isStill = stillness.isSettled(window) else {
            end()
            return
        }
        guard isStill || sinceChange >= Self.longestWait, let taken = WindowPicture.take(window) else {
            return
        }

        if !isRimOff, window.hasShadow {
            Rim.keep(from: taken, of: window, isDark: isDark)
        }
        let settled = picture(from: taken, of: window)
        Glass.keep(from: settled, of: window, isDark: isDark)
        if let shown, WindowPicture.isSame(settled, shown) {
            end()
        } else {
            show(settled)
        }
    }

    private func show(_ picture: CGImage) {
        shown = picture
        cover.fade(to: picture)
    }

    private func end() {
        timer?.invalidate()
        timer = nil
        if isRimOff {
            window?.hasShadow = true
        }
        window?.removeChildWindow(cover)
        cover.orderOut(nil)
        finished()
    }
}

/// AppKit fades the system's controls into a new look on its own, over 0.6 s and again at each
/// flip of the glass. Under a cover those fades are not seen and only make the window take longer to
/// settle, so they are taken away.
@MainActor
private func skipFades(in layer: CALayer) {
    if layer.animation(forKey: kCATransition) != nil {
        layer.removeAnimation(forKey: kCATransition)
    }
    layer.sublayers?.forEach(skipFades(in:))
}

/// How the glass of a window's toolbar buttons looks in light and in dark, cut from pictures of the
/// window once it had settled, and kept on disk between launches. Found by AppKit's class name; a
/// window without it needs nothing kept.
@MainActor
private enum Glass {
    /// A piece of a picture, and where it goes, in the picture's pixels from the top left.
    struct Patch {
        let rect: CGRect
        let image: CGImage
    }

    /// How far the pieces reach past the glass (its shadow), and how much of that blends into the
    /// picture, in points.
    private static let margin: CGFloat = 14
    private static let edge: CGFloat = 10

    private static var kept: [String: [Patch]] = [:]
    /// The scale of the windows' pictures, in pixels to a point.
    private static var scale: CGFloat = 2

    /// The glass of the look, if it is kept for the glass where it is now; no patches when the window
    /// has no such glass.
    static func kept(for window: NSWindow, isDark: Bool) -> [Patch]? {
        let rects = places(in: window)
        if rects.isEmpty {
            return []
        }

        let name = name(window, isDark, rects)
        if let patches = kept[name] {
            return patches
        }
        if let patches = read(name, rects) {
            kept[name] = patches
            return patches
        }
        return nil
    }

    static func keep(from picture: CGImage, of window: NSWindow, isDark: Bool) {
        let rects = places(in: window)
        guard !rects.isEmpty else {
            return
        }

        let patches = rects.compactMap { rect in picture.cropping(to: rect).map { Patch(rect: rect, image: $0) } }
        guard patches.count == rects.count, patches.allSatisfy({ CGFloat($0.image.width) == $0.rect.width }) else {
            return
        }

        let name = name(window, isDark, rects)
        kept[name] = patches
        write(patches, name)
    }

    /// The picture with the glass put into it. The glass's shadow reaches past it, so each piece
    /// is larger than the glass and blends into the picture towards its edges.
    static func put(_ patches: [Patch], into picture: CGImage) -> CGImage {
        guard !patches.isEmpty,
              let context = CGContext(data: nil, width: picture.width, height: picture.height, bitsPerComponent: 8, bytesPerRow: 0,
                                      space: picture.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!,
                                      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else {
            return picture
        }

        let height = CGFloat(picture.height)
        context.draw(picture, in: CGRect(x: 0, y: 0, width: picture.width, height: picture.height))
        for patch in patches {
            guard let mask = softEdges(width: patch.image.width, height: patch.image.height, edge: edge * scale) else {
                continue
            }
            let place = CGRect(x: patch.rect.minX, y: height - patch.rect.maxY, width: patch.rect.width, height: patch.rect.height)
            context.saveGState()
            context.clip(to: place, mask: mask)
            context.draw(patch.image, in: place)
            context.restoreGState()
        }
        return context.makeImage() ?? picture
    }

    /// A mask, opaque inside and fading to nothing over `edge` pixels at its sides.
    private static func softEdges(width: Int, height: Int, edge: CGFloat) -> CGImage? {
        var bytes = [UInt8](repeating: 0, count: width * height)
        for row in 0..<height {
            let fromTopOrBottom = CGFloat(min(row, height - 1 - row))
            for column in 0..<width {
                let fromSide = CGFloat(min(column, width - 1 - column))
                let inside = min(1, min(fromTopOrBottom, fromSide) / edge)
                bytes[row * width + column] = UInt8(inside * inside * (3 - 2 * inside) * 255)
            }
        }
        guard let provider = CGDataProvider(data: Data(bytes) as CFData) else {
            return nil
        }
        return CGImage(width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 8, bytesPerRow: width,
                       space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.none.rawValue),
                       provider: provider, decode: nil, shouldInterpolate: false, intent: .defaultIntent)
    }

    /// Glass looks different in a window in front and in one behind.
    private static func name(_ window: NSWindow, _ isDark: Bool, _ rects: [CGRect]) -> String {
        let places = rects.map { "\(Int($0.minX))_\(Int($0.minY))_\(Int($0.width))_\(Int($0.height))" }.joined(separator: "-")
        return "\(isDark ? "dark" : "light")-\(window.isKeyWindow ? "front" : "behind")-\(places)"
    }

    /// Where the toolbar's glass is in a picture of the window, with its shadow.
    private static func places(in window: NSWindow) -> [CGRect] {
        guard let frameView = window.contentView?.superview else {
            return []
        }

        scale = window.backingScaleFactor
        let outset = WindowPicture.outset
        let height = frameView.bounds.height
        let picture = CGRect(x: 0, y: 0, width: (frameView.bounds.width + 2 * outset) * scale, height: (height + 2 * outset) * scale)
        return platters(in: frameView).map { platter in
            let rect = platter.convert(platter.bounds, to: frameView).insetBy(dx: -margin, dy: -margin)
            let top = (frameView.isFlipped ? rect.minY : height - rect.maxY) + outset
            return CGRect(x: (rect.minX + outset) * scale, y: top * scale, width: rect.width * scale, height: rect.height * scale)
                .integral.intersection(picture)
        }
    }

    private static func platters(in view: NSView) -> [NSView] {
        if String(describing: type(of: view)) == "NSToolbarPlatterView" {
            return view.isHiddenOrHasHiddenAncestor ? [] : [view]
        }
        return view.subviews.flatMap(platters(in:))
    }

    // On disk

    private static let folder: URL? = {
        let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first
        let folder = caches?.appendingPathComponent(Bundle.main.bundleIdentifier ?? "Akarui").appendingPathComponent("ThemeGlass")
        if let folder {
            try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        }
        return folder
    }()

    private static func write(_ patches: [Patch], _ name: String) {
        guard let folder else {
            return
        }

        let images = patches.map(\.image)
        DispatchQueue.global(qos: .utility).async {
            for (index, image) in images.enumerated() {
                let url = folder.appendingPathComponent("\(name)-\(index).png") as CFURL
                guard let file = CGImageDestinationCreateWithURL(url, UTType.png.identifier as CFString, 1, nil) else {
                    continue
                }
                CGImageDestinationAddImage(file, image, nil)
                CGImageDestinationFinalize(file)
            }
        }
    }

    private static func read(_ name: String, _ rects: [CGRect]) -> [Patch]? {
        guard let folder else {
            return nil
        }

        var patches: [Patch] = []
        for (index, rect) in rects.enumerated() {
            let url = folder.appendingPathComponent("\(name)-\(index).png") as CFURL
            guard let file = CGImageSourceCreateWithURL(url, nil), let image = CGImageSourceCreateImageAtIndex(file, 0, nil),
                  CGFloat(image.width) == rect.width, CGFloat(image.height) == rect.height else {
                return nil
            }
            patches.append(Patch(rect: rect, image: image))
        }
        return patches
    }
}

/// A window over another, the same size and the window's rim and shadow around it, showing pictures of it;
/// clicks go through it.
private final class CoverWindow: NSWindow {
    private let shown = CALayer()
    private(set) var isFading = false

    init(over window: NSWindow, showing picture: CGImage) {
        let frame = window.frame.insetBy(dx: -WindowPicture.outset, dy: -WindowPicture.outset)
        super.init(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
        isReleasedWhenClosed = false
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = true
        animationBehavior = .none
        collectionBehavior = [.transient, .ignoresCycle, .fullScreenAuxiliary]
        let view = NSView(frame: NSRect(origin: .zero, size: frame.size))
        view.wantsLayer = true
        view.autoresizingMask = [.width, .height]
        contentView = view
        setFrame(frame, display: false)

        let root = view.layer!
        shown.contentsGravity = .resize
        shown.contentsScale = window.backingScaleFactor
        shown.frame = root.bounds
        shown.autoresizingMask = [.layerWidthSizable, .layerHeightSizable]
        shown.contents = picture
        root.addSublayer(shown)
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    /// Fades from what it shows to the picture: one picture dissolving into the other. (The new one
    /// coming in over the old, the old one's shadow, partly clear, stayed under the new one's, and
    /// the shadows showed twice as dark.)
    func fade(to picture: CGImage) {
        isFading = true
        CATransaction.begin()
        CATransaction.setCompletionBlock { [weak self] in
            MainActor.assumeIsolated { self?.isFading = false }
        }
        CATransaction.setDisableActions(true)
        let fade = CATransition()
        fade.type = .fade
        fade.duration = ThemeCrossfade.duration
        fade.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
        shown.add(fade, forKey: "theme-crossfade")
        shown.contents = picture
        CATransaction.commit()
    }
}

/// A picture of one of the app's own windows as the window server shows it, glass included: what
/// the app draws itself (`cacheDisplay`, `render(in:)`) leaves the glass out. The window server's
/// call is no longer in the SDK for Swift, so it is looked up at run time; an app may take pictures
/// of its own windows without the Screen Recording permission. Nil where the call is not there.
@MainActor
private enum WindowPicture {
    private typealias CreateImage = @convention(c) (CGRect, UInt32, CGWindowID, UInt32) -> Unmanaged<CGImage>?

    private static let createImage: CreateImage? = {
        guard let symbol = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGWindowListCreateImage") else {
            return nil
        }
        return unsafeBitCast(symbol, to: CreateImage.self)
    }()

    /// How far a picture reaches past the window, in points: over the window's rim and shadow.
    static let outset: CGFloat = 48

    /// The window as the window server shows it, with its rim and shadow while it has them, in the
    /// screen's full resolution.
    static func take(_ window: NSWindow) -> CGImage? {
        guard let createImage, window.windowNumber > 0, let primaryScreen = NSScreen.screens.first else {
            return nil
        }

        // The window server counts from the top left of the main screen.
        let frame = window.frame.insetBy(dx: -outset, dy: -outset)
        let area = CGRect(x: frame.minX, y: primaryScreen.frame.maxY - frame.maxY, width: frame.width, height: frame.height)
        let includingWindow: UInt32 = 1 << 3
        let bestResolution: UInt32 = 1 << 3
        guard let image = createImage(area, includingWindow, CGWindowID(window.windowNumber), bestResolution)?.takeRetainedValue(),
              image.width > 1, image.height > 1 else {
            return nil
        }
        return image
    }

    /// The window alone, without its rim and shadow, in the screen's full resolution.
    static func alone(_ window: NSWindow) -> CGImage? {
        alone(window, resolution: 1 << 3)
    }

    /// The window alone, in points: faster, to compare.
    static func glance(_ window: NSWindow) -> CGImage? {
        alone(window, resolution: 1 << 4)
    }

    private static func alone(_ window: NSWindow, resolution: UInt32) -> CGImage? {
        guard let createImage, window.windowNumber > 0 else {
            return nil
        }
        let includingWindow: UInt32 = 1 << 3
        let boundsIgnoreFraming: UInt32 = 1 << 0
        guard let image = createImage(.null, includingWindow, CGWindowID(window.windowNumber), boundsIgnoreFraming | resolution)?.takeRetainedValue(),
              image.width > 1, image.height > 1 else {
            return nil
        }
        return image
    }

    /// The image's pixels, premultiplied, in a bitmap of the given size, the image in its middle.
    static func pixels(of image: CGImage, space: CGColorSpace, in size: (Int, Int)? = nil) -> CGContext? {
        let (width, height) = size ?? (image.width, image.height)
        guard let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4, space: space,
                                      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else {
            return nil
        }
        context.setBlendMode(.copy)
        context.draw(image, in: CGRect(x: (width - image.width) / 2, y: (height - image.height) / 2, width: image.width, height: image.height))
        return context
    }

    /// Whether two pictures show the same, but for a few points (a blinking caret), in a sample of
    /// their pixels.
    static func isSame(_ first: CGImage, _ second: CGImage) -> Bool {
        guard first.width == second.width, first.height == second.height, first.bytesPerRow == second.bytesPerRow,
              first.bitsPerPixel == 32, second.bitsPerPixel == 32,
              let firstData = first.dataProvider?.data, let secondData = second.dataProvider?.data,
              let firstBytes = CFDataGetBytePtr(firstData), let secondBytes = CFDataGetBytePtr(secondData) else {
            return false
        }

        let step = first.width > 1600 ? 4 : 2
        var looked = 0
        var differing = 0
        for row in stride(from: 0, to: first.height, by: step) {
            let rowStart = row * first.bytesPerRow
            for pixel in stride(from: 0, to: first.width, by: step) {
                let offset = rowStart + pixel * 4
                looked += 1
                if abs(Int(firstBytes[offset]) - Int(secondBytes[offset])) > 3
                    || abs(Int(firstBytes[offset + 1]) - Int(secondBytes[offset + 1])) > 3 {
                    differing += 1
                }
            }
        }
        return differing * 5000 <= looked
    }
}

/// The window's rim (the lines the window server draws around its edge, darker or lighter in each
/// look) and its shadow.
///
/// Under the cover the live window takes on the new look's rim at once, and around the picture of
/// the old look it showed: dark around a window still light. The cover can darken what is under
/// it, not lighten it. So while the cover is up the live window's rim and shadow are off, and the
/// pictures have them: the first as it was taken, the others with the rim of the new look, kept
/// from an earlier picture in that look, and on disk, like the glass. Only the very first change to
/// a look shows the live rim (`withoutRim`).
@MainActor
private enum Rim {
    /// How far into the window the rim reaches, in points: its inner line.
    private static let inside: CGFloat = 1

    private static var kept: [String: CGImage] = [:]

    /// The rim and shadow of the look, for the window as it is now, if they are kept.
    static func kept(for window: NSWindow, isDark: Bool) -> CGImage? {
        let scale = window.backingScaleFactor
        let width = Int(((window.frame.width + 2 * WindowPicture.outset) * scale).rounded())
        let height = Int(((window.frame.height + 2 * WindowPicture.outset) * scale).rounded())
        let name = name(window, isDark, width, height)
        if let rim = kept[name] {
            return rim
        }
        if let rim = read(name) {
            kept[name] = rim
            return rim
        }
        return nil
    }

    /// Keeps the rim and shadow from a picture of the window taken with them.
    static func keep(from picture: CGImage, of window: NSWindow, isDark: Bool) {
        guard let mask = mask(of: window, width: picture.width, height: picture.height),
              let rim = drawn(picture, over: nil, within: mask) else {
            return
        }
        let name = name(window, isDark, picture.width, picture.height)
        kept[name] = rim
        write(rim, name)
    }

    /// A picture of the window taken without its rim and shadow, with them put in.
    static func put(_ rim: CGImage, into taken: CGImage, of window: NSWindow) -> CGImage {
        guard rim.width == taken.width, rim.height == taken.height,
              let mask = mask(of: window, width: taken.width, height: taken.height) else {
            return taken
        }
        return drawn(rim, over: taken, within: mask) ?? taken
    }

    /// The image where the mask is, and elsewhere what is under it (or nothing).
    private static func drawn(_ image: CGImage, over under: CGImage?, within mask: CGImage) -> CGImage? {
        guard let space = (under ?? image).colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB),
              let context = CGContext(data: nil, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
                                      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else {
            return nil
        }
        let whole = CGRect(x: 0, y: 0, width: image.width, height: image.height)
        context.setBlendMode(.copy)
        if let under {
            context.draw(under, in: whole)
        }
        context.clip(to: whole, mask: mask)
        context.draw(image, in: whole)
        return context.makeImage()
    }

    /// A picture of the window taken with its rim and shadow, to show over the live window, which
    /// has them too: twice, they showed dark. So past the window the picture is clear, and the live
    /// window's own shadow and rim show. Where the window's rounded corners are smoothed, partly
    /// clear, the rim showed twice as a dark line in steps; there the picture is as clear as the
    /// window alone is. Where the window is wholly opaque the picture is kept, with the inner line
    /// of the rim.
    static func withoutRim(_ picture: CGImage, of window: NSWindow) -> CGImage {
        let width = picture.width
        let height = picture.height
        guard let alone = WindowPicture.alone(window), alone.width <= width, alone.height <= height,
              let space = picture.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB),
              let result = WindowPicture.pixels(of: picture, space: space), let resultData = result.data,
              let edges = WindowPicture.pixels(of: alone, space: space, in: (width, height)), let edgesData = edges.data else {
            return picture
        }

        let count = width * height
        let kept = resultData.bindMemory(to: UInt32.self, capacity: count)
        let alonePixels = edgesData.bindMemory(to: UInt32.self, capacity: count)
        for index in 0..<count where alonePixels[index] >> 24 != 0xFF {
            let coverage = alonePixels[index] >> 24
            let pixel = kept[index]
            let alpha = pixel >> 24
            guard coverage > 0, alpha >= coverage else {
                kept[index] = alonePixels[index]
                continue
            }
            // The picture's colour, the rim's line in it, as clear as the window alone is there.
            var scaled = coverage << 24
            for shift: UInt32 in [0, 8, 16] {
                scaled |= ((pixel >> shift & 0xFF) * coverage / alpha) << shift
            }
            kept[index] = scaled
        }
        return result.makeImage() ?? picture
    }

    private static func name(_ window: NSWindow, _ isDark: Bool, _ width: Int, _ height: Int) -> String {
        "\(isDark ? "dark" : "light")-\(window.isKeyWindow ? "front" : "behind")-\(width)x\(height)"
    }

    // Where the rim is

    private struct MaskKey: Hashable {
        let window: Int
        let width: Int
        let height: Int
    }

    private static var masks: [MaskKey: CGImage] = [:]

    /// Where the rim and shadow are in a picture of the window: all but where the window is wholly
    /// opaque, a point in from its edge. The same while the window keeps its size.
    ///
    /// The window is opaque but for its rounded corners, so only they are looked at: a look at every
    /// pixel took a second or two on the first change.
    private static func mask(of window: NSWindow, width: Int, height: Int) -> CGImage? {
        let key = MaskKey(window: window.windowNumber, width: width, height: height)
        if let mask = masks[key] {
            return mask
        }

        guard let alone = WindowPicture.alone(window), alone.width <= width, alone.height <= height,
              let space = CGColorSpace(name: CGColorSpace.sRGB),
              let context = WindowPicture.pixels(of: alone, space: space), let data = context.data else {
            return nil
        }

        // Where the window alone is in the picture, counted from the top left; drawn in its middle.
        let aloneWidth = alone.width
        let aloneHeight = alone.height
        let left = (width - aloneWidth) / 2
        let top = height - aloneHeight - (height - aloneHeight) / 2
        let reach = Int((inside * window.backingScaleFactor).rounded(.up))
        let corner = min(Int(40 * window.backingScaleFactor), aloneWidth / 2, aloneHeight / 2)
        let alonePixels = data.bindMemory(to: UInt32.self, capacity: aloneWidth * aloneHeight)

        var bytes = [UInt8](repeating: 255, count: width * height)
        bytes.withUnsafeMutableBufferPointer { buffer in
            guard let base = buffer.baseAddress, aloneWidth > 2 * reach, aloneHeight > 2 * reach else {
                return
            }
            // Clear inside the window, a point in from its edge.
            for row in (top + reach)..<(top + aloneHeight - reach) {
                (base + row * width + left + reach).update(repeating: 0, count: aloneWidth - 2 * reach)
            }
            // And the rim a point around what is not wholly opaque in its corners.
            let columns = [0..<corner, (aloneWidth - corner)..<aloneWidth]
            let rows = [0..<corner, (aloneHeight - corner)..<aloneHeight]
            for rowRange in rows {
                for columnRange in columns {
                    for row in rowRange {
                        for column in columnRange where alonePixels[row * aloneWidth + column] >> 24 != 0xFF {
                            let y = top + row
                            let x = left + column
                            for markRow in max(0, y - reach)...min(height - 1, y + reach) {
                                let start = max(0, x - reach)
                                (base + markRow * width + start).update(repeating: 255, count: min(width - 1, x + reach) - start + 1)
                            }
                        }
                    }
                }
            }
        }

        guard let provider = CGDataProvider(data: Data(bytes) as CFData),
              let mask = CGImage(width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 8, bytesPerRow: width,
                                 space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.none.rawValue),
                                 provider: provider, decode: nil, shouldInterpolate: false, intent: .defaultIntent) else {
            return nil
        }
        if masks.count > 8 {
            masks = [:]
        }
        masks[key] = mask
        return mask
    }

    // On disk

    private static let folder: URL? = {
        let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first
        let folder = caches?.appendingPathComponent(Bundle.main.bundleIdentifier ?? "Akarui").appendingPathComponent("ThemeRim")
        if let folder {
            try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        }
        return folder
    }()

    private static func write(_ rim: CGImage, _ name: String) {
        guard let url = folder?.appendingPathComponent("\(name).png") else {
            return
        }
        DispatchQueue.global(qos: .utility).async {
            guard let file = CGImageDestinationCreateWithURL(url as CFURL, UTType.png.identifier as CFString, 1, nil) else {
                return
            }
            CGImageDestinationAddImage(file, rim, nil)
            CGImageDestinationFinalize(file)
        }
    }

    private static func read(_ name: String) -> CGImage? {
        guard let url = folder?.appendingPathComponent("\(name).png"),
              let file = CGImageSourceCreateWithURL(url as CFURL, nil) else {
            return nil
        }
        return CGImageSourceCreateImageAtIndex(file, 0, nil)
    }
}
#endif
