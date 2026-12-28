import SwiftUI

/// A page's name and icon in the tab bar or sidebar.
///
/// The Cards page has 字, "character", for its icon: clearer than any abstract symbol. It is a
/// template image (KanjiVG strokes), so tab bars and sidebars tint it like the system symbols.
struct PageLabel: View {
    let page: AppPage

    // UIKit changes the active tint while the glass is moving, before TabView commits a
    // selection. Pre-tinted images cannot follow it. CardsTab is a template in the asset catalog.
    var body: some View {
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
