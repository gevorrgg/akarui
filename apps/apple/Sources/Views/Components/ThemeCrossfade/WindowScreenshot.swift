#if os(macOS)
import AppKit

/// Screenshots of the app's own windows exactly as the window server shows them, glass included.
///
/// What the app can draw by itself (`cacheDisplay`, `render(in:)`) leaves the system's glass out,
/// so the window server is asked instead, through `CGWindowListCreateImage`. That function is no
/// longer offered to Swift, so it is looked up by name when the app runs. An app may photograph its
/// own windows without the Screen Recording permission. Every function returns nil where the call
/// is missing.
@MainActor
enum WindowScreenshot {
    /// How far a screenshot reaches past each side of the window, in points: far enough to hold
    /// its border and its shadow (measured at up to 41 points).
    static let marginAroundWindow: CGFloat = 48

    /// Full-screen windows have no external shadow. A larger child window would
    /// be constrained to the screen and shift the picture down by the margin.
    static func captureFrame(of window: NSWindow) -> CGRect {
        if window.styleMask.contains(.fullScreen) { return window.frame }
        return window.frame.insetBy(dx: -marginAroundWindow, dy: -marginAroundWindow)
    }

    /// The window with its border and shadow, as wide as `marginAroundWindow` around it, at the
    /// screen's full resolution.
    static func withShadow(of window: NSWindow) -> CGImage? {
        if window.styleMask.contains(.fullScreen) {
            return withoutShadow(of: window)
        }
        guard let createImage = WindowServer.createImage, window.windowNumber > 0, let mainScreen = NSScreen.screens.first else {
            return nil
        }

        // The window server counts from the top left of the main screen, AppKit from the bottom left.
        let frame = captureFrame(of: window)
        let areaFromTopLeft = CGRect(x: frame.minX, y: mainScreen.frame.maxY - frame.maxY, width: frame.width, height: frame.height)
        let image = createImage(areaFromTopLeft, WindowServer.onlyThisWindow, CGWindowID(window.windowNumber),
                                WindowServer.fullResolution)?.takeRetainedValue()
        return validated(image)
    }

    /// The window alone, without border and shadow, at the screen's full resolution.
    static func withoutShadow(of window: NSWindow) -> CGImage? {
        withoutShadow(of: window, resolution: WindowServer.fullResolution)
    }

    /// The window alone at one pixel per point: quicker, good enough to compare two moments.
    static func quickWithoutShadow(of window: NSWindow) -> CGImage? {
        withoutShadow(of: window, resolution: WindowServer.onePixelPerPoint)
    }

    private static func withoutShadow(of window: NSWindow, resolution: UInt32) -> CGImage? {
        guard let createImage = WindowServer.createImage, window.windowNumber > 0 else {
            return nil
        }
        if let panel = window.fullScreenToolbarPanel {
            // Capture both layers in one pass: separately rendered glass has no
            // backdrop and would darken as soon as the old picture appears.
            guard let composite = WindowServer.createComposite, panel.windowNumber > 0,
                  let identifiers = CFArrayCreateMutable(nil, 2, nil) else { return nil }
            // Core Graphics takes raw window IDs, frontmost first, not CFNumbers.
            CFArrayAppendValue(identifiers, UnsafeRawPointer(bitPattern: panel.windowNumber))
            CFArrayAppendValue(identifiers, UnsafeRawPointer(bitPattern: window.windowNumber))
            return validated(composite(.null, identifiers, WindowServer.withoutFrame | resolution)?.takeRetainedValue())
        }
        let image = createImage(.null, WindowServer.onlyThisWindow, CGWindowID(window.windowNumber),
                                WindowServer.withoutFrame | resolution)?.takeRetainedValue()
        return validated(image)
    }

    private static func validated(_ image: CGImage?) -> CGImage? {
        guard let image, image.width > 1, image.height > 1 else {
            return nil
        }
        return image
    }

    /// Whether two screenshots show the same thing, allowing for a few changed points (a blinking
    /// text cursor). Compares a sample of the pixels: every second one, or every fourth in large
    /// pictures.
    static func areNearlyIdentical(_ first: CGImage, _ second: CGImage) -> Bool {
        guard first.width == second.width, first.height == second.height, first.bytesPerRow == second.bytesPerRow,
              first.bitsPerPixel == 32, second.bitsPerPixel == 32,
              let firstData = first.dataProvider?.data, let secondData = second.dataProvider?.data,
              let firstBytes = CFDataGetBytePtr(firstData), let secondBytes = CFDataGetBytePtr(secondData) else {
            return false
        }

        let sampleStep = first.width > 1600 ? 4 : 2
        let toleratedColourDifference = 3
        var sampledPixels = 0
        var differentPixels = 0
        for row in stride(from: 0, to: first.height, by: sampleStep) {
            let rowStart = row * first.bytesPerRow
            for column in stride(from: 0, to: first.width, by: sampleStep) {
                let offset = rowStart + column * 4
                sampledPixels += 1
                let firstChannelDiffers = abs(Int(firstBytes[offset]) - Int(secondBytes[offset])) > toleratedColourDifference
                let secondChannelDiffers = abs(Int(firstBytes[offset + 1]) - Int(secondBytes[offset + 1])) > toleratedColourDifference
                if firstChannelDiffers || secondChannelDiffers {
                    differentPixels += 1
                }
            }
        }
        // At most one pixel in 5 000 may differ.
        return differentPixels * 5000 <= sampledPixels
    }
}

/// The window server's screenshot function and its option flags, looked up when the app runs.
@MainActor
private enum WindowServer {
    typealias CreateImage = @convention(c) (CGRect, UInt32, CGWindowID, UInt32) -> Unmanaged<CGImage>?

    /// `CGWindowListCreateImage`, or nil where the system no longer has it.
    static let createImage: CreateImage? = {
        let searchAllLoadedLibraries = UnsafeMutableRawPointer(bitPattern: -2)
        guard let symbol = dlsym(searchAllLoadedLibraries, "CGWindowListCreateImage") else {
            return nil
        }
        return unsafeBitCast(symbol, to: CreateImage.self)
    }()

    typealias CreateComposite = @convention(c) (CGRect, CFArray, UInt32) -> Unmanaged<CGImage>?

    /// The multiple-window counterpart used only for a detached full-screen toolbar.
    static let createComposite: CreateComposite? = {
        let searchAllLoadedLibraries = UnsafeMutableRawPointer(bitPattern: -2)
        guard let symbol = dlsym(searchAllLoadedLibraries, "CGWindowListCreateImageFromArray") else {
            return nil
        }
        return unsafeBitCast(symbol, to: CreateComposite.self)
    }()

    /// `kCGWindowListOptionIncludingWindow`: only the given window.
    static let onlyThisWindow: UInt32 = 1 << 3
    /// `kCGWindowImageBoundsIgnoreFraming`: the window without its border and shadow.
    static let withoutFrame: UInt32 = 1 << 0
    /// `kCGWindowImageBestResolution`: as many pixels as the screen has.
    static let fullResolution: UInt32 = 1 << 3
    /// `kCGWindowImageNominalResolution`: one pixel per point.
    static let onePixelPerPoint: UInt32 = 1 << 4
}
#endif
