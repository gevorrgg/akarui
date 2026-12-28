import AppKit
import Foundation

/// Run from the repository root. Test the actual PNGs linked by the README,
/// including alternate dark-mode images and the larger linked screenshots.
let readme = try String(contentsOfFile: "README.md", encoding: .utf8)
let screenshots = Set(readme.matches(of: #/docs/[\w/-]+\.png/#).map { String($0.output) })
var failures = [String]()

/// A native menu can extend below the window. Locate the two sides of the
/// window rather than treating the transparent margin as its bottom corners.
func checkWindow(_ path: String) throws {
    guard let pixels = NSBitmapImageRep(data: try Data(contentsOf: URL(fileURLWithPath: path))),
          pixels.hasAlpha else {
        failures.append("\(path): expected an RGBA screenshot")
        return
    }
    let width = pixels.pixelsWide
    let height = pixels.pixelsHigh
    func opacity(_ column: Int, _ row: Int) -> CGFloat {
        pixels.colorAt(x: column, y: row)?.alphaComponent ?? 0
    }
    for right in [false, true] {
        let edge = right ? width - 1 : 0
        let inset = right ? width - 1 - width / 6 : width / 6
        for bottom in [false, true] {
            let outside = bottom ? height - 1 : 0
            let corner = (bottom ? "bottom" : "top") + (right ? " right" : " left")
            guard opacity(edge, outside) == 0,
                  let margin = (0..<height / 2).first(where: { offset in
                      opacity(inset, bottom ? outside - offset : offset) > 0.5
                  }) else {
                failures.append("\(path): opaque exterior or missing window at \(corner)")
                continue
            }

            let boundary = bottom ? outside - margin : margin
            let distances = 0..<min(width / 6, height / 6)
            let diagonal = distances.lazy.map { distance in
                opacity(right ? edge - distance : distance, bottom ? boundary - distance : boundary + distance)
            }
            guard diagonal.first == 0, let interior = diagonal.firstIndex(where: { $0 >= 0.99 }),
                  diagonal[..<interior].contains(where: { $0 > 0 && $0 < 1 }) else {
                failures.append("\(path): no antialiased transition at \(corner)")
                continue
            }
        }
    }
}

for path in screenshots.sorted() {
    try autoreleasepool { try checkWindow(path) }
}
guard !screenshots.isEmpty, failures.isEmpty else {
    for failure in failures { print(failure) }
    exit(1)
}
print("Verified transparent, antialiased corners on \(screenshots.count) README screenshots.")
