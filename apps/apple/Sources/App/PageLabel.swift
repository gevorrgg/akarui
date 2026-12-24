import SwiftUI

/// A page's name and icon in the tab bar or sidebar.
///
/// The Cards page has 字, "character", for its icon: clearer than any abstract symbol. It is a
/// template image (KanjiVG strokes), so tab bars and sidebars tint it like the system symbols.
struct PageLabel: View {
    let page: AppPage
    /// Whether the page is the one shown: the tab bar of iPhone draws the others grey.
    var isShown = false
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    @Environment(\.akarui) private var akarui
    #endif

    var body: some View {
        #if os(iOS)
        if sizeClass == .compact, let iconInFinalColor {
            // The bottom tab bar draws a tab in black while it moves to it, and the tabs not shown in
            // black too, whatever tint it is given. Drawn in their colours already, the tabs not
            // shown are grey and the shown one in the accent colour, at every moment.
            Label {
                Text(page.title)
            } icon: {
                Image(uiImage: iconInFinalColor)
            }
        } else {
            standardLabel
        }
        #else
        standardLabel
        #endif
    }

    @ViewBuilder
    private var standardLabel: some View {
        if let systemImage = page.systemImage {
            Label(page.title, systemImage: systemImage)
                // The tab bar fills its symbols; outlined, they are lighter, as the drawn 字 of Cards is.
                .environment(\.symbolVariants, .none)
        } else {
            #if os(macOS)
            Label {
                Text(page.title)
            } icon: {
                Image(nsImage: Self.sidebarSizedCardsIcon)
            }
            #else
            Label(page.title, image: "CardsTab")
            #endif
        }
    }

    #if os(iOS)
    private var iconInFinalColor: UIImage? {
        let icon = page.systemImage.flatMap { UIImage(systemName: $0) } ?? UIImage(named: "CardsTab")
        let color = isShown ? UIColor(akarui.colors.controlTint) : .secondaryLabel
        return icon?.withTintColor(color, renderingMode: .alwaysOriginal)
    }
    #endif

    #if os(macOS)
    /// The sidebar sizes an icon by its image's own size, not by a frame, and its symbols are
    /// smaller than the 25-point tab bar artwork: so the image itself is made sidebar-sized.
    private static let sidebarSizedCardsIcon: NSImage = {
        let image = (NSImage(named: "CardsTab")?.copy() as? NSImage) ?? NSImage()
        image.size = NSSize(width: 14, height: 14)
        image.isTemplate = true
        return image
    }()
    #endif
}
