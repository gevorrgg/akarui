// Prints the number, title and size of each window of the apps whose name starts with the argument,
// for `screencapture -l <number>`, which captures one window and never the rest of the screen.
import CoreGraphics

let ownerPrefix = CommandLine.arguments.dropFirst().first ?? "Akarui"
let windows = CGWindowListCopyWindowInfo([.optionAll], kCGNullWindowID) as? [[String: Any]] ?? []

for window in windows {
    guard let owner = window[kCGWindowOwnerName as String] as? String, owner.hasPrefix(ownerPrefix) else {
        continue
    }

    let bounds = window[kCGWindowBounds as String] as? [String: Any] ?? [:]
    let number = window[kCGWindowNumber as String] ?? 0
    let title = window[kCGWindowName as String] as? String ?? ""
    print(number, bounds["Width"] ?? 0, bounds["Height"] ?? 0, title, separator: "\t")
}
