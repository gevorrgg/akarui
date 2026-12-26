// Only the process launched with sample progress may supply a window. A learner's
// normal Akarui window can have exactly the same title, and may be larger.
import AppKit

guard let argument = CommandLine.arguments.dropFirst().first,
      let process = Int(argument), process > 0 else { exit(1) }
let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []

for window in windows {
    guard window[kCGWindowOwnerPID as String] as? Int == process,
          window[kCGWindowLayer as String] as? Int == 0 else {
        continue
    }

    let bounds = window[kCGWindowBounds as String] as? [String: Any] ?? [:]
    let number = window[kCGWindowNumber as String] ?? 0
    let title = window[kCGWindowName as String] as? String ?? ""
    print(number, bounds["Width"] ?? 0, bounds["Height"] ?? 0, title, separator: "\t")
}
