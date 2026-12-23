import SwiftUI

/// Reads the path data of KanjiVG strokes ("M10,20c3,4 …") into SwiftUI paths, in the 109-unit box.
enum SvgPath {
    static func parse(_ pathData: String) -> Path {
        var reader = PathDataReader(pathData)
        var builder = PathBuilder()

        while let command = reader.nextCommand() {
            builder.follow(command, reading: &reader)
        }

        return builder.path
    }

    /// The length of a path, measured along a polyline close enough for timing an animation.
    static func length(of path: Path) -> CGFloat {
        var length: CGFloat = 0
        var previousPoint: CGPoint?
        let flattened = path.trimmedPath(from: 0, to: 1)

        flattened.forEach { element in
            let endPoint: CGPoint?

            switch element {
            case .move(let point):
                previousPoint = point
                endPoint = nil
            case .line(let point):
                endPoint = point
            case .quadCurve(let point, _):
                endPoint = point
            case .curve(let point, let firstControl, let secondControl):
                length += curveLength(from: previousPoint ?? point, firstControl, secondControl, to: point)
                previousPoint = point
                endPoint = nil
            case .closeSubpath:
                endPoint = nil
            }

            if let endPoint, let start = previousPoint {
                length += distance(start, endPoint)
                previousPoint = endPoint
            }
        }

        return length
    }

    private static func curveLength(from start: CGPoint, _ firstControl: CGPoint, _ secondControl: CGPoint, to end: CGPoint) -> CGFloat {
        let sampleCount = 16
        var length: CGFloat = 0
        var previous = start

        for sample in 1...sampleCount {
            let share = CGFloat(sample) / CGFloat(sampleCount)
            let point = pointOnCurve(start, firstControl, secondControl, end, at: share)
            length += distance(previous, point)
            previous = point
        }

        return length
    }

    private static func pointOnCurve(_ start: CGPoint, _ firstControl: CGPoint, _ secondControl: CGPoint, _ end: CGPoint, at share: CGFloat) -> CGPoint {
        let rest = 1 - share
        let startWeight = rest * rest * rest
        let firstWeight = 3 * rest * rest * share
        let secondWeight = 3 * rest * share * share
        let endWeight = share * share * share

        let x = startWeight * start.x + firstWeight * firstControl.x + secondWeight * secondControl.x + endWeight * end.x
        let y = startWeight * start.y + firstWeight * firstControl.y + secondWeight * secondControl.y + endWeight * end.y

        return CGPoint(x: x, y: y)
    }

    private static func distance(_ first: CGPoint, _ second: CGPoint) -> CGFloat {
        hypot(second.x - first.x, second.y - first.y)
    }
}

/// Splits path data into command letters and numbers.
private struct PathDataReader {
    private let characters: [Character]
    private var position = 0

    init(_ text: String) {
        characters = Array(text)
    }

    mutating func nextCommand() -> Character? {
        skipSeparators()

        guard position < characters.count else {
            return nil
        }

        let character = characters[position]

        if character.isLetter {
            position += 1
            return character
        }

        // Numbers without a letter repeat the last command; the builder handles that.
        return nil
    }

    var hasNumberNext: Bool {
        mutating get {
            skipSeparators()

            guard position < characters.count else {
                return false
            }

            let character = characters[position]
            return character.isNumber || character == "-" || character == "+" || character == "."
        }
    }

    mutating func number() -> CGFloat {
        skipSeparators()

        let start = position
        var hasDot = false
        var hasExponent = false

        if position < characters.count, characters[position] == "-" || characters[position] == "+" {
            position += 1
        }

        while position < characters.count {
            let character = characters[position]
            let isDigit = character.isNumber
            let isFirstDot = character == "." && !hasDot && !hasExponent
            let isExponent = (character == "e" || character == "E") && !hasExponent

            if isDigit {
                position += 1
            } else if isFirstDot {
                hasDot = true
                position += 1
            } else if isExponent {
                hasExponent = true
                position += 1

                if position < characters.count, characters[position] == "-" || characters[position] == "+" {
                    position += 1
                }
            } else {
                break
            }
        }

        let text = String(characters[start..<position])
        return CGFloat(Double(text) ?? 0)
    }

    private mutating func skipSeparators() {
        while position < characters.count {
            let character = characters[position]
            let isSeparator = character == "," || character.isWhitespace

            if !isSeparator {
                break
            }

            position += 1
        }
    }
}

/// Follows path commands, keeping the current point and the last control point for smooth curves.
private struct PathBuilder {
    var path = Path()
    private var current = CGPoint.zero
    private var subpathStart = CGPoint.zero
    private var lastControl: CGPoint?

    mutating func follow(_ command: Character, reading reader: inout PathDataReader) {
        let isRelative = command.isLowercase
        var kind = Character(command.uppercased())

        repeat {
            draw(kind, isRelative: isRelative, reading: &reader)

            // Points after a move are lines, as SVG defines it.
            if kind == "M" {
                kind = "L"
            }
        } while kind != "Z" && reader.hasNumberNext
    }

    private mutating func draw(_ kind: Character, isRelative: Bool, reading reader: inout PathDataReader) {
        switch kind {
        case "M":
            let point = readPoint(&reader, isRelative: isRelative)
            path.move(to: point)
            current = point
            subpathStart = point
            lastControl = nil

        case "L":
            lineTo(readPoint(&reader, isRelative: isRelative))

        case "H":
            let x = reader.number() + (isRelative ? current.x : 0)
            lineTo(CGPoint(x: x, y: current.y))

        case "V":
            let y = reader.number() + (isRelative ? current.y : 0)
            lineTo(CGPoint(x: current.x, y: y))

        case "C":
            let firstControl = readPoint(&reader, isRelative: isRelative)
            let secondControl = readPoint(&reader, isRelative: isRelative)
            let end = readPoint(&reader, isRelative: isRelative)
            curveTo(end, firstControl, secondControl)

        case "S":
            let firstControl = reflectedControl()
            let secondControl = readPoint(&reader, isRelative: isRelative)
            let end = readPoint(&reader, isRelative: isRelative)
            curveTo(end, firstControl, secondControl)

        case "Q":
            let control = readPoint(&reader, isRelative: isRelative)
            let end = readPoint(&reader, isRelative: isRelative)
            path.addQuadCurve(to: end, control: control)
            current = end
            lastControl = control

        case "Z":
            path.closeSubpath()
            current = subpathStart
            lastControl = nil

        default:
            // A command KanjiVG does not use: skip its numbers.
            while reader.hasNumberNext {
                _ = reader.number()
            }
        }
    }

    private mutating func lineTo(_ point: CGPoint) {
        path.addLine(to: point)
        current = point
        lastControl = nil
    }

    private mutating func curveTo(_ end: CGPoint, _ firstControl: CGPoint, _ secondControl: CGPoint) {
        path.addCurve(to: end, control1: firstControl, control2: secondControl)
        current = end
        lastControl = secondControl
    }

    /// The first control point of a smooth curve mirrors the last control point of the one before.
    private func reflectedControl() -> CGPoint {
        guard let lastControl else {
            return current
        }

        return CGPoint(x: 2 * current.x - lastControl.x, y: 2 * current.y - lastControl.y)
    }

    private func readPoint(_ reader: inout PathDataReader, isRelative: Bool) -> CGPoint {
        let x = reader.number()
        let y = reader.number()

        if isRelative {
            return CGPoint(x: current.x + x, y: current.y + y)
        }

        return CGPoint(x: x, y: y)
    }
}
