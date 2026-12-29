import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

/// A personal identity is not a training profile. The engine owns the generated name,
/// illustration and edit times. Native code only prepares pixels for the two display sizes.
struct LearnerIdentity: Sendable {
    var name: String
    var avatarId: String
    var illustration: CGImage?
    var photo: ProfilePhoto?

    private struct Presentation: Decodable, Sendable {
        let name: String
        let avatarId: String
        let illustration: String?
        let photo: String?
    }

    var trimmedName: String { name.trimmingCharacters(in: .whitespacesAndNewlines) }
    var isValid: Bool { !trimmedName.isEmpty && trimmedName.unicodeScalars.count <= 80 }

    /// Decode once outside the main actor. Never request a photo from a statistics view.
    static func load(from engine: EngineConnection) async throws -> Self {
        try await read(from: engine, command: "identity.get")
    }

    static func suggest(from engine: EngineConnection, previousName: String) async throws -> Self {
        try await read(from: engine, command: "identity.suggest", arguments: ["previousName": .string(previousName)])
    }

    private static func read(from engine: EngineConnection, command: String,
                             arguments: [String: JSONValue] = [:], cached: LearnerIdentity? = nil) async throws -> Self {
        let identity = try await engine.send(command, arguments, as: Presentation.self)
        let illustration = identity.avatarId == cached?.avatarId ? cached?.illustration
            : identity.illustration.flatMap(ProfilePhoto.decode)
        let photo = identity.photo == cached?.photo?.base64 ? cached?.photo
            : identity.photo.flatMap(ProfilePhoto.init(base64:))
        return Self(name: identity.name, avatarId: identity.avatarId, illustration: illustration, photo: photo)
    }

    /// A sync can update the identity while the sheet is open. Send only the fields
    /// the learner actually edited, including an explicit null to remove their photo.
    func changes(from original: Self) -> [String: JSONValue] {
        var changes: [String: JSONValue] = [:]
        if trimmedName != original.name { changes["name"] = .string(trimmedName) }
        if avatarId != original.avatarId { changes["avatarId"] = .string(avatarId) }
        if photo?.base64 != original.photo?.base64 {
            changes["photo"] = photo.map { .string($0.base64) } ?? .null
        }
        return changes
    }

    func saving(in engine: EngineConnection, changes: [String: JSONValue]) async throws -> Self {
        try await Self.read(from: engine, command: "identity.save", arguments: changes, cached: self)
    }

    /// The dice change the underlying illustration even if it is currently hidden by a photo.
    mutating func applySuggestion(_ suggestion: Self) {
        name = suggestion.name
        avatarId = suggestion.avatarId
        illustration = suggestion.illustration
    }
}

/// Store only an orientation-corrected, centred square. ImageIO downsamples the selected
/// image before cropping. Re-encoding from pixels drops GPS, camera and other metadata.
struct ProfilePhoto: Sendable {
    let base64: String
    let image: CGImage

    enum ImageError: LocalizedError {
        case unreadable

        var errorDescription: String? { "Choose a different photo. This image could not be opened." }
    }

    init?(base64: String) {
        guard let image = Self.decode(base64) else { return nil }
        self.image = image
        self.base64 = base64
    }

    static func decode(_ base64: String) -> CGImage? {
        guard let bytes = Data(base64Encoded: base64),
              let source = CGImageSourceCreateWithData(bytes as CFData, nil) else { return nil }
        return thumbnail(source, maximum: 256)
    }

    private static func thumbnail(_ source: CGImageSource, maximum: Int) -> CGImage? {
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceShouldCacheImmediately: true,
            kCGImageSourceThumbnailMaxPixelSize: maximum,
        ]
        return CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary)
    }

    static func prepare(file: URL) async throws -> Self {
        let obtained = file.startAccessingSecurityScopedResource()
        defer { if obtained { file.stopAccessingSecurityScopedResource() } }
        return try await prepare(bytes: Data(contentsOf: file, options: .mappedIfSafe))
    }

    static func prepare(bytes: Data) async throws -> Self {
        guard let source = CGImageSourceCreateWithData(bytes as CFData, nil),
              let scaled = thumbnail(source, maximum: 1024) else { throw ImageError.unreadable }
        let side = 256
        guard let canvas = CGContext(data: nil, width: side, height: side, bitsPerComponent: 8,
                                     bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
                                     bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { throw ImageError.unreadable }
        let bounds = CGRect(x: 0, y: 0, width: side, height: side)
        canvas.setFillColor(gray: 1, alpha: 1)
        canvas.fill(bounds)
        canvas.interpolationQuality = .high
        let scale = CGFloat(side) / CGFloat(min(scaled.width, scaled.height))
        let width = CGFloat(scaled.width) * scale
        let height = CGFloat(scaled.height) * scale
        canvas.draw(scaled, in: CGRect(x: bounds.midX - width / 2, y: bounds.midY - height / 2, width: width, height: height))
        guard let cropped = canvas.makeImage() else { throw ImageError.unreadable }

        for quality in [0.85, 0.65, 0.45] {
            let encoded = NSMutableData()
            guard let destination = CGImageDestinationCreateWithData(encoded, UTType.jpeg.identifier as CFString, 1, nil)
            else { throw ImageError.unreadable }
            CGImageDestinationAddImage(destination, cropped, [kCGImageDestinationLossyCompressionQuality: quality] as CFDictionary)
            guard CGImageDestinationFinalize(destination) else { throw ImageError.unreadable }
            let base64 = (encoded as Data).base64EncodedString()
            if base64.utf8.count <= 128 * 1024, let result = Self(base64: base64) { return result }
        }
        throw ImageError.unreadable
    }
}
