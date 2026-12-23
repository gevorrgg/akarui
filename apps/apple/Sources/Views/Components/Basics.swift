import SwiftUI

/// A scrolling page whose content stays at a readable width on iPad and Mac.
struct Page<Content: View>: View {
    @Environment(\.akarui) private var akarui
    var maximumWidth: CGFloat = 680
    @ViewBuilder let content: Content

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: akarui.spacing) {
                content
            }
            .frame(maxWidth: maximumWidth)
            .padding(20)
            .frame(maxWidth: .infinity)
        }
        .scrollIndicators(.hidden)
        .background(akarui.colors.page)
    }
}

struct CenteredMessage: View {
    let text: String

    var body: some View {
        MutedText(text)
            .multilineTextAlignment(.center)
            .padding(32)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

struct Heading: View {
    @Environment(\.akarui) private var akarui
    let text: String

    init(_ text: String) { self.text = text }

    var body: some View {
        Text(text).font(.system(size: 18, weight: .semibold)).foregroundStyle(akarui.colors.ink)
    }
}

struct PageTitle: View {
    @Environment(\.akarui) private var akarui
    let text: String

    init(_ text: String) { self.text = text }

    var body: some View {
        Text(text).font(.system(size: 22, weight: .semibold)).foregroundStyle(akarui.colors.ink)
    }
}

struct MutedText: View {
    @Environment(\.akarui) private var akarui
    let text: String
    var size: CGFloat = 14

    init(_ text: String, size: CGFloat = 14) {
        self.text = text
        self.size = size
    }

    var body: some View {
        Text(text).font(.system(size: size)).foregroundStyle(akarui.colors.muted)
    }
}

/// Japanese text in the learner's chosen typeface.
struct JapaneseText: View {
    @Environment(\.akarui) private var akarui
    let text: String
    let size: CGFloat
    var color: Color?

    init(_ text: String, size: CGFloat, color: Color? = nil) {
        self.text = text
        self.size = size
        self.color = color
    }

    var body: some View {
        Text(text)
            .font(akarui.characterFont(size: size))
            .foregroundStyle(color ?? akarui.colors.ink)
            .multilineTextAlignment(.center)
    }
}

/// The one strong button of a screen: flat accent, fully rounded.
struct PrimaryButtonStyle: ButtonStyle {
    @Environment(\.akarui) private var akarui
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 16, weight: .semibold))
            .padding(.horizontal, 28)
            .padding(.vertical, 14)
            .foregroundStyle(akarui.colors.onAccent)
            .background(Capsule().fill(akarui.colors.accent.opacity(configuration.isPressed ? 0.85 : 1)))
            .opacity(isEnabled ? 1 : 0.45)
            .contentShape(Capsule())
    }
}

/// A quiet button with a hairline edge.
struct QuietButtonStyle: ButtonStyle {
    @Environment(\.akarui) private var akarui
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 15))
            .padding(.horizontal, 22)
            .padding(.vertical, 12)
            .foregroundStyle(akarui.colors.ink)
            .background(Capsule().fill(akarui.colors.surfaceTinted(by: configuration.isPressed ? 0.12 : 0)))
            .overlay(Capsule().strokeBorder(akarui.colors.ghost, lineWidth: 1))
            .opacity(isEnabled ? 1 : 0.45)
            .contentShape(Capsule())
    }
}

/// Text in the accent colour, for small actions.
struct LinkButtonStyle: ButtonStyle {
    @Environment(\.akarui) private var akarui

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 15))
            .padding(.horizontal, 10)
            .padding(.vertical, 8)
            .foregroundStyle(akarui.colors.accent.opacity(configuration.isPressed ? 0.6 : 1))
            .contentShape(Rectangle())
    }
}

extension ButtonStyle where Self == PrimaryButtonStyle {
    static var primary: PrimaryButtonStyle { PrimaryButtonStyle() }
}

extension ButtonStyle where Self == QuietButtonStyle {
    static var quiet: QuietButtonStyle { QuietButtonStyle() }
}

extension ButtonStyle where Self == LinkButtonStyle {
    static var link: LinkButtonStyle { LinkButtonStyle() }
}

/// A quiet raised area: the palette's surface colour with a hairline edge, no shadow.
struct SurfaceBox<Content: View>: View {
    @Environment(\.akarui) private var akarui
    var radius: CGFloat = Radius.option
    var padding: CGFloat = 16
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            content
        }
        .padding(padding)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: radius, style: .continuous).fill(akarui.colors.surface))
        .overlay(RoundedRectangle(cornerRadius: radius, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
    }
}

struct HairlineDivider: View {
    @Environment(\.akarui) private var akarui

    var body: some View {
        Rectangle().fill(akarui.colors.ghost).frame(height: 1).padding(.vertical, 4)
    }
}

/// A row that tints softly under the pointer and when pressed, for tiles and options.
struct HoverHighlight: ViewModifier {
    @Environment(\.akarui) private var akarui
    @State private var isHovered = false
    var radius: CGFloat = 16
    var isChosen = false

    func body(content: Content) -> some View {
        let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
        let fill = isChosen ? akarui.colors.accentSoft : akarui.colors.surfaceTinted(by: isHovered ? 0.07 : 0)

        content
            .background(shape.fill(fill))
            .contentShape(shape)
            .onHover { isInside in isHovered = isInside }
            .animation(akarui.animation(.easeOut(duration: 0.15)), value: isHovered)
    }
}

extension View {
    func hoverHighlight(radius: CGFloat = 16, isChosen: Bool = false) -> some View {
        modifier(HoverHighlight(radius: radius, isChosen: isChosen))
    }
}
