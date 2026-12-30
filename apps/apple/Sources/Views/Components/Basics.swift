import SwiftUI

/// A scrolling page whose content stays at a readable width on iPad and Mac.
struct Page<Content: View>: View {
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var widthClass
    #endif
    var maximumWidth: CGFloat = 680
    @ViewBuilder let content: Content

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: akarui.spacing) {
                content
            }
            .frame(maxWidth: maximumWidth)
            #if os(iOS)
            .padding(.horizontal, widthClass == .regular ? 20 : 16)
            .padding(.vertical, 16)
            #else
            .padding(20)
            #endif
            .frame(maxWidth: .infinity)
        }
        .scrollIndicators(.hidden)
        .background(akarui.colors.page)
        .toolbarHaze()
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
        #if os(iOS)
        Text(text).font(.title3.bold()).foregroundStyle(.primary).accessibilityAddTraits(.isHeader)
        #else
        Text(text).scaledFont(18, weight: .semibold).foregroundStyle(akarui.colors.ink)
        #endif
    }
}

struct PageTitle: View {
    @Environment(\.akarui) private var akarui
    let text: String

    init(_ text: String) { self.text = text }

    var body: some View {
        Text(text).scaledFont(22, weight: .semibold).foregroundStyle(akarui.colors.ink)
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
        Text(text).scaledFont(size).foregroundStyle(akarui.colors.muted)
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

/// The main action of a screen, with an optional glass surface on iPhone and iPad.
struct PrimaryButtonStyle: ButtonStyle {
    @Environment(\.akarui) private var akarui
    @Environment(\.isEnabled) private var isEnabled
    var usesMobileGlass = false

    func makeBody(configuration: Configuration) -> some View {
        let glassTint = akarui.colors.primaryFill.opacity(akarui.colors.isDark ? 0.86 : 0.92)
        configuration.label
            .scaledFont(16, weight: .semibold)
            .padding(.horizontal, 28)
            .padding(.vertical, 14)
            .foregroundStyle(akarui.colors.onPrimaryFill)
            .mobileGlass(in: Capsule(), enabled: usesMobileGlass, tint: glassTint) { label in
                label.background(Capsule().fill(akarui.colors.primaryFill.opacity(configuration.isPressed ? 0.85 : 1)))
            }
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
            .scaledFont(15)
            .padding(.horizontal, 22)
            .padding(.vertical, 12)
            .foregroundStyle(akarui.colors.ink)
            .background(Capsule().fill(akarui.colors.surfaceTinted(by: configuration.isPressed ? 0.12 : 0)))
            .overlay(Capsule().strokeBorder(akarui.colors.ghost, lineWidth: 1))
            .opacity(isEnabled ? 1 : 0.45)
            .contentShape(Capsule())
    }
}

/// Text in the accent colour, for small actions. (Not named "link": SwiftUI has its own on macOS.)
struct TextActionButtonStyle: ButtonStyle {
    @Environment(\.akarui) private var akarui

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .scaledFont(15)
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

extension ButtonStyle where Self == TextActionButtonStyle {
    static var textAction: TextActionButtonStyle { TextActionButtonStyle() }
}

extension View {
    /// Content stays opaque below the floating navigation controls. Shadow only the
    /// background shape so that text and interactive elements don't get their own shadows.
    @ViewBuilder
    func mobileContentCard(radius: CGFloat = 20) -> some View {
        #if os(iOS)
        background {
            RoundedRectangle(cornerRadius: radius, style: .continuous)
                .fill(Color(uiColor: .secondarySystemGroupedBackground))
                .shadow(color: .black.opacity(0.045), radius: 5, y: 2)
        }
        #else
        self
        #endif
    }
}

/// A grouped content surface on mobile, with a hairline edge on the Mac.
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
        #if os(iOS)
        .mobileContentCard(radius: radius)
        #else
        .background(RoundedRectangle(cornerRadius: radius, style: .continuous).fill(akarui.colors.surface))
        .overlay(RoundedRectangle(cornerRadius: radius, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        #endif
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
    /// On iPad the pointer takes the shape of the control, as system controls do. (On the Mac the
    /// hover tint above is the convention.)
    @ViewBuilder
    func iPadPointerHighlight(radius: CGFloat) -> some View {
        #if os(iOS)
        contentShape(.hoverEffect, RoundedRectangle(cornerRadius: radius, style: .continuous))
            .hoverEffect(.highlight)
        #else
        self
        #endif
    }

    func hoverHighlight(radius: CGFloat = 16, isChosen: Bool = false) -> some View {
        modifier(HoverHighlight(radius: radius, isChosen: isChosen))
    }
}

/// Closes a sheet: the system's close button where it has one (Liquid Glass), else "Done".
struct CloseButton: View {
    let action: () -> Void

    var body: some View {
        if #available(iOS 26, macOS 26, *) {
            Button(role: .close, action: action)
        } else {
            Button("Done", action: action)
        }
    }
}

extension View {
    /// The name of the page shown. On the Mac it stands centred at the top of the window, as in System
    /// Settings, in place of the app's name; elsewhere it is the usual navigation title.
    func pageTitle(_ title: String, documentTitle: String? = nil) -> some View {
        modifier(WindowPageTitle(title: title, documentTitle: documentTitle))
    }

    /// The top of a Mac window as macOS 26 draws its own apps: no band behind the toolbar; what
    /// scrolls under it fades out softly. Earlier systems keep their usual toolbar.
    func softWindowTop() -> some View {
        modifier(SoftWindowTop())
    }

    /// The main action of a Mac page: a prominent button in the deeper, light mode accent. The dark
    /// mode accents are pale, and a whole button of one glares out of the page.
    func prominentAction() -> some View {
        modifier(ProminentAction())
    }

    /// What scrolls under the toolbar (the navigation bar on iPhone and iPad) fades into the page:
    /// the system's soft edge alone is faint over the app's pages, and on the Mac it does not show in
    /// full screen.
    /// - Parameter color: The colour of what lies under the haze; nil for the app's page colour.
    @ViewBuilder
    func toolbarHaze(color: Color? = nil) -> some View {
        #if os(iOS)
        // The system's scroll edge already separates a glass toolbar from the page.
        // A second overlay also fades the large navigation title at rest.
        if #available(iOS 26, *) {
            self
        } else {
            overlay(alignment: .top) { ToolbarHaze(color: color) }
        }
        #else
        overlay(alignment: .top) { ToolbarHaze(color: color) }
        #endif
    }
}

private struct WindowPageTitle: ViewModifier {
    let title: String
    let documentTitle: String?
    @Environment(\.isCoveredBySession) private var isCoveredBySession

    func body(content: Content) -> some View {
        #if os(macOS)
        // The title stays for the Window menu and VoiceOver; the toolbar shows it centred instead.
        content
            .navigationTitle(documentTitle ?? title)
            .toolbar(removing: documentTitle == nil ? .title : nil)
            .toolbar {
                // While a session covers the page the title would float above it, so it goes.
                if !isCoveredBySession && documentTitle == nil {
                    // Plain text, as a window title: no glass capsule behind it on macOS 26.
                    if #available(macOS 26, *) {
                        ToolbarItem(placement: .principal) {
                            titleText
                        }
                        .sharedBackgroundVisibility(.hidden)
                    } else {
                        ToolbarItem(placement: .principal) {
                            titleText
                        }
                    }
                }
            }
        #else
        content.navigationTitle(title)
        #endif
    }

    private var titleText: some View {
        Text(title)
            .font(.headline)
            .accessibilityAddTraits(.isHeader)
            // AppKit caches the accessibility label of a persistent principal item.
            // Renew the title alone, never the navigation stack or its glass controls.
            .id(title)
    }
}

private struct SoftWindowTop: ViewModifier {
    func body(content: Content) -> some View {
        #if os(macOS)
        if #available(macOS 26, *) {
            // The system's soft edge is hidden: every page draws its own haze of the page's
            // colour under the toolbar (`toolbarHaze`, `pageHeader`). The system's took about
            // 1.5 s to settle into a new theme, so it changed in view after the rest of the page.
            content
                .toolbarBackgroundVisibility(.hidden, for: .windowToolbar)
                .scrollEdgeEffectHidden(true, for: .top)
        } else {
            content
        }
        #else
        if #available(iOS 26, *) {
            content.scrollEdgeEffectStyle(.soft, for: .top)
        } else {
            content
        }
        #endif
    }
}

/// What scrolls under the window's toolbar fading into the page: the page's colour under the
/// toolbar, thinning out just below it. For where the system's soft scroll edge does not show.
struct ToolbarHaze: View {
    @Environment(\.akarui) private var akarui
    /// The colour of what lies under the haze; nil for the app's page colour.
    var color: Color?

    var body: some View {
        GeometryReader { geometry in
            let toolbar = geometry.safeAreaInsets.top
            // On iOS a large title is drawn in the page just under the bar: the haze ends at the bar.
            #if os(macOS)
            let height = toolbar + 28
            #else
            let height = max(toolbar, 1)
            #endif
            let page = color ?? akarui.colors.page

            #if os(macOS)
            let stops: [Gradient.Stop] = [
                .init(color: page, location: 0),
                .init(color: page.opacity(0.95), location: toolbar * 0.6 / height),
                .init(color: page.opacity(0.7), location: toolbar / height),
                .init(color: page.opacity(0), location: 1),
            ]
            #else
            let stops: [Gradient.Stop] = [
                .init(color: page, location: 0),
                .init(color: page.opacity(0.9), location: 0.55),
                .init(color: page.opacity(0), location: 1),
            ]
            #endif

            LinearGradient(
                stops: stops,
                startPoint: .top,
                endPoint: .bottom
            )
            .frame(height: height)
            .ignoresSafeArea(edges: .top)
        }
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
}

/// A veil of the page's colour behind controls that a list scrolls under: solid at their top, thinning
/// out a little below them, so what passes under them fades instead of being cut off at an edge.
struct PageHaze: View {
    let color: Color
    /// How far below the controls the veil reaches.
    var overhang: CGFloat = 22

    var body: some View {
        LinearGradient(
            stops: [
                .init(color: color, location: 0),
                .init(color: color.opacity(0.92), location: 0.45),
                .init(color: color.opacity(0.6), location: 0.78),
                .init(color: color.opacity(0), location: 1),
            ],
            startPoint: .top,
            endPoint: .bottom
        )
        .padding(.bottom, -overhang)
        #if os(macOS)
        // Up under the toolbar. On iOS the bar has a haze of its own, and a large title is drawn in
        // the page, where this would cover it.
        .ignoresSafeArea(edges: .top)
        #endif
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
}

private struct ProminentAction: ViewModifier {
    @Environment(\.akarui) private var akarui

    func body(content: Content) -> some View {
        content
            .buttonStyle(.borderedProminent)
            .tint(akarui.colors.controlTint)
    }
}
