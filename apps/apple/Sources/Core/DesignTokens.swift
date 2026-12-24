import SwiftUI

/// The colours of one palette in one mode, as spec/design-tokens.json defines them for every platform.
struct AkaruiColors: Equatable {
    let isDark: Bool
    let page: Color
    let surface: Color
    let ink: Color
    let muted: Color
    let ghost: Color
    let accent: Color
    let accentSoft: Color
    let onAccent: Color
    /// The track of a switch that is on: the light mode's accent in both modes. The dark accents are
    /// pale, and on them the white knob of a switch all but disappears.
    let switchTrack: Color

    /// What the system's controls are tinted with: default and prominent buttons, pickers. On the
    /// Mac the deeper light mode accent, as on switches, since a whole button of the pale dark mode
    /// accent glares out of the page; elsewhere the accent itself.
    var controlTint: Color {
        #if os(macOS)
        switchTrack
        #else
        accent
        #endif
    }

    /// The fill of the one strong button of a screen and the text on it.
    var primaryFill: Color {
        #if os(macOS)
        switchTrack
        #else
        accent
        #endif
    }

    var onPrimaryFill: Color {
        #if os(macOS)
        .white
        #else
        onAccent
        #endif
    }
    let good: Color
    let goodSoft: Color
    let fair: Color
    let fairSoft: Color
    let missed: Color
    let missedSoft: Color
    let activityShades: [Color]

    func tone(_ tone: String) -> Color {
        switch tone {
        case "good": return good
        case "fair": return fair
        default: return missed
        }
    }

    func toneSoft(_ tone: String) -> Color {
        switch tone {
        case "good": return goodSoft
        case "fair": return fairSoft
        default: return missedSoft
        }
    }

    /// The surface with a touch of ink, for hovered and pressed controls.
    func surfaceTinted(by share: Double) -> Color {
        surface.mix(with: ink, by: share)
    }
}

/// The shared design tokens, read once from the bundle, so the Apple apps draw from exactly the same
/// values as Windows, Linux and Android.
struct DesignTokens {
    private let root: JSONValue

    static func load(bundle: Bundle = .main) -> DesignTokens {
        let fileUrl = bundle.url(forResource: "design-tokens", withExtension: "json")
        let data = fileUrl.flatMap { try? Data(contentsOf: $0) } ?? Data("{}".utf8)
        let root = (try? EngineCoding.decoder.decode(JSONValue.self, from: data)) ?? .object([:])

        return DesignTokens(root: root)
    }

    var paletteNames: [String] { root["palettes"]?.objectValue.keys.sorted() ?? [] }

    func colors(palette paletteName: String, isDark: Bool) -> AkaruiColors {
        let mode = isDark ? "dark" : "light"
        let palettes = root["palettes"] ?? .null
        let chosenPalette = palettes[paletteName] ?? palettes["blue"] ?? .null
        let palette = chosenPalette[mode] ?? .null
        let semantic = root["semantic"]?[mode] ?? .null
        let activity = root["activity"]?[mode]?.arrayValue ?? []

        func paletteColor(_ name: String) -> Color { Self.parseColor(palette[name]?.text ?? "#000000") }
        let lightAccent = Self.parseColor(chosenPalette["light"]?["accent"]?.text ?? "#000000")
        func semanticColor(_ name: String) -> Color { Self.parseColor(semantic[name]?.text ?? "#000000") }

        // With the red palette, mistakes are purple so that they do not look like selections.
        let usesPurpleForMistakes = paletteName == "red"
        let missed = usesPurpleForMistakes ? Self.parseColor(isDark ? "#dba6f2" : "#7d2a96") : semanticColor("missed")
        let missedSoft = usesPurpleForMistakes ? Self.parseColor(isDark ? "#402350" : "#f4e4fa") : semanticColor("missedSoft")

        #if os(macOS)
        // On the Mac the window keeps the system's backgrounds, as the sidebar, the toolbar and every
        // other Mac app do; the palette shows in the accent and the other colours.
        let page = Color(nsColor: .windowBackgroundColor)
        // Cards sit on the window as grouped Form sections do: a step lighter in dark, a step greyer in light
        // (in light the window background is already white, the same as controlBackgroundColor).
        let surface = Color(white: isDark ? 0.17 : 0.955)
        #else
        let page = paletteColor("page")
        let surface = paletteColor("surface")
        #endif

        return AkaruiColors(
            isDark: isDark,
            page: page,
            surface: surface,
            ink: paletteColor("ink"),
            muted: paletteColor("muted"),
            ghost: paletteColor("ghost"),
            accent: paletteColor("accent"),
            accentSoft: paletteColor("accentSoft"),
            onAccent: paletteColor("onAccent"),
            switchTrack: lightAccent,
            good: semanticColor("good"),
            goodSoft: semanticColor("goodSoft"),
            fair: semanticColor("fair"),
            fairSoft: semanticColor("fairSoft"),
            missed: missed,
            missedSoft: missedSoft,
            activityShades: activity.map { Self.parseColor($0.text) }
        )
    }

    func characterSize(_ name: String) -> CGFloat {
        let size = root["typography"]?["characterSize"]?[name]?.numberValue
        return CGFloat(size ?? 136)
    }

    func canvasSize(_ name: String) -> CGFloat {
        let size = root["drawing"]?["canvasSize"]?[name]?.numberValue
        return CGFloat(size ?? 336)
    }

    var modelBox: CGFloat {
        CGFloat(root["drawing"]?["modelBox"]?.numberValue ?? 109)
    }

    func radius(_ name: String) -> CGFloat {
        CGFloat(root["radius"]?[name]?.numberValue ?? 12)
    }

    /// Reads "#rrggbb" or "#rrggbbaa".
    static func parseColor(_ hex: String) -> Color {
        let digits = hex.hasPrefix("#") ? String(hex.dropFirst()) : hex
        let value = UInt64(digits, radix: 16) ?? 0
        let hasAlpha = digits.count == 8

        let red: UInt64
        let green: UInt64
        let blue: UInt64
        let alpha: UInt64

        if hasAlpha {
            red = (value >> 24) & 0xff
            green = (value >> 16) & 0xff
            blue = (value >> 8) & 0xff
            alpha = value & 0xff
        } else {
            red = (value >> 16) & 0xff
            green = (value >> 8) & 0xff
            blue = value & 0xff
            alpha = 0xff
        }

        return Color(.sRGB, red: Double(red) / 255, green: Double(green) / 255, blue: Double(blue) / 255, opacity: Double(alpha) / 255)
    }
}

/// Everything about how the app looks, made from the settings and the tokens.
struct AkaruiAppearance: Equatable {
    let colors: AkaruiColors
    let characterFontName: String?
    let characterSize: CGFloat
    let canvasSize: CGFloat
    let isCompact: Bool
    let usesAnimations: Bool
    let colorScheme: ColorScheme

    /// The font for large characters: Klee One, or the system's gothic face.
    /// Text-sized characters (readings, furigana, words) follow the learner's text size; display
    /// glyphs above `largestScaledCharacterSize` keep the size the settings chose.
    func characterFont(size: CGFloat) -> Font {
        let scales = size <= largestScaledCharacterSize
        let textStyle = Font.TextStyle.closest(to: size)

        guard let characterFontName else {
            return scales ? .system(textStyle).weight(.regular) : .system(size: size, weight: .regular)
        }

        return scales ? .custom(characterFontName, size: size, relativeTo: textStyle) : .custom(characterFontName, fixedSize: size)
    }

    /// A restrained animation, or none when the learner turned animations off.
    func animation(_ animation: Animation = .easeOut(duration: 0.24)) -> Animation? {
        usesAnimations ? animation : nil
    }

    var spacing: CGFloat { isCompact ? 12 : 20 }
}

extension AkaruiAppearance {
    /// What views show before the settings are read, and in previews.
    static let fallback: AkaruiAppearance = {
        let tokens = DesignTokens.load()

        return AkaruiAppearance(
            colors: tokens.colors(palette: "blue", isDark: false),
            characterFontName: "KleeOne-SemiBold",
            characterSize: tokens.characterSize("medium"),
            canvasSize: tokens.canvasSize("medium"),
            isCompact: false,
            usesAnimations: true,
            colorScheme: .light
        )
    }()
}

private struct AppearanceKey: EnvironmentKey {
    static let defaultValue = AkaruiAppearance.fallback
}

extension EnvironmentValues {
    var akarui: AkaruiAppearance {
        get { self[AppearanceKey.self] }
        set { self[AppearanceKey.self] = newValue }
    }
}

/// The sizes every platform shares (spec/design-tokens.json).
enum Radius {
    static let control: CGFloat = 12
    static let option: CGFloat = 19
    static let card: CGFloat = 28
}

enum DrawingMetrics {
    static let modelBox: CGFloat = 109
    static let inkWidth: CGFloat = 4.2
    static let modelStrokeWidth: CGFloat = 3.6
    static let ghostOpacity: Double = 0.28
    static let strokeSecondsPerUnit: Double = 0.006
}
