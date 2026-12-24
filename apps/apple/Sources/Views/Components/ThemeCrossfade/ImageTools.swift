#if os(macOS)
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

/// Small Core Graphics helpers shared by the theme fade's image work.
enum Bitmap {
    /// An empty drawing surface of the given size, 32 bits per pixel with premultiplied alpha.
    /// - Parameter bytesPerRow: 0 lets Core Graphics choose; give `width * 4` to read pixels directly.
    static func makeCanvas(width: Int, height: Int, colorSpace: CGColorSpace?, bytesPerRow: Int = 0) -> CGContext? {
        CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: bytesPerRow,
                  space: colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!,
                  bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
    }

    /// The image's pixels in a canvas of the given size (the image's own when nil), the image
    /// centred in it, so each pixel can be read and changed.
    static func readablePixels(of image: CGImage, colorSpace: CGColorSpace, canvasSize: (width: Int, height: Int)? = nil) -> CGContext? {
        let (width, height) = canvasSize ?? (image.width, image.height)
        guard let canvas = makeCanvas(width: width, height: height, colorSpace: colorSpace, bytesPerRow: width * 4) else {
            return nil
        }
        canvas.setBlendMode(.copy)
        canvas.draw(image, in: CGRect(x: (width - image.width) / 2, y: (height - image.height) / 2, width: image.width, height: image.height))
        return canvas
    }

    /// A greyscale mask from one byte per pixel: 255 lets the drawing through, 0 blocks it.
    static func grayscaleMask(bytes: [UInt8], width: Int, height: Int) -> CGImage? {
        guard let provider = CGDataProvider(data: Data(bytes) as CFData) else {
            return nil
        }
        return CGImage(width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 8, bytesPerRow: width,
                       space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.none.rawValue),
                       provider: provider, decode: nil, shouldInterpolate: false, intent: .defaultIntent)
    }
}

/// A folder of PNG pictures in the app's caches, which survive between launches.
struct CachedPictureFolder {
    private let folder: URL?

    /// - Parameter name: The folder's name inside the app's caches folder.
    init(named name: String) {
        let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first
        folder = caches?.appendingPathComponent(Bundle.main.bundleIdentifier ?? "Akarui").appendingPathComponent(name)
        if let folder {
            try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        }
    }

    /// Saves the picture in the background, replacing one of the same name.
    func save(_ picture: CGImage, as fileName: String) {
        guard let url = folder?.appendingPathComponent("\(fileName).png") else {
            return
        }
        DispatchQueue.global(qos: .utility).async {
            guard let file = CGImageDestinationCreateWithURL(url as CFURL, UTType.png.identifier as CFString, 1, nil) else {
                return
            }
            CGImageDestinationAddImage(file, picture, nil)
            CGImageDestinationFinalize(file)
        }
    }

    /// The picture saved under that name, or nil.
    func load(_ fileName: String) -> CGImage? {
        guard let url = folder?.appendingPathComponent("\(fileName).png"),
              let file = CGImageSourceCreateWithURL(url as CFURL, nil) else {
            return nil
        }
        return CGImageSourceCreateImageAtIndex(file, 0, nil)
    }
}
#endif
