import SwiftUI

/// A page's name and icon in the tab bar or sidebar.
///
/// The Cards page has 字, "character", for its icon: clearer than any abstract symbol. It is a
/// template image (KanjiVG strokes), so tab bars and sidebars tint it like the system symbols.
struct PageLabel: View {
    let page: AppPage
    #if os(iOS)
    @Environment(\.colorSchemeContrast) private var contrast
    #endif

    // UIKit changes the active tint while the glass is moving, before TabView commits a
    // selection. Pre-tinted images cannot follow it. CardsTab is a template in the asset catalog.
    var body: some View {
        Label {
            Text(page.title)
        } icon: {
            tabImage
        }
        .environment(\.symbolVariants, .none)
    }

    private var tabImage: Image {
        #if os(iOS)
        if #available(iOS 26, *), UIDevice.current.userInterfaceIdiom == .phone,
           let icon = PhoneTabIcon.byTitle[page.title] {
            return Image(uiImage: contrast == .increased ? icon.selected : icon.resting).renderingMode(.template)
        }
        #endif
        if let name = page.systemImage { return symbol(named: name) }
        #if os(macOS)
        return Image(nsImage: Self.sidebarSizedCardsIcon)
        #else
        return Image("CardsTab")
        #endif
    }

    /// Configure only the stroke weight. The tab bar still owns all tint changes during a drag.
    private func symbol(named name: String) -> Image {
        #if os(iOS)
        if UIDevice.current.userInterfaceIdiom == .phone,
           let icon = UIImage(systemName: name, withConfiguration: UIImage.SymbolConfiguration(weight: .light)) {
            return Image(uiImage: icon).renderingMode(.template)
        }
        #endif
        return Image(systemName: name)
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

#if os(iOS)
/// The glass bar overrides normal icon colours. Vary the coverage of the template
/// instead, leaving the actual colour and moving selection entirely to UIKit.
@MainActor
struct PhoneTabIcon {
    let resting: UIImage
    let selected: UIImage

    static let byTitle: [String: PhoneTabIcon] = Dictionary(uniqueKeysWithValues:
        AppPage.shownPages.compactMap { page in
            guard let icon = PhoneTabIcon(page: page) else { return nil }
            return (page.title, icon)
        }
    )

    /// SwiftUI owns the resting image and can reapply it when the theme changes.
    /// Provide the full-strength alternative on the tab, never on a selected page.
    static func configureSelection(in controller: UITabBarController) {
        if #available(iOS 26.1, *) {
            for tab in controller.tabs {
                guard let icon = byTitle[tab.title], tab.selectedImage !== icon.selected else { continue }
                tab.selectedImage = icon.selected
            }
        } else {
            for tab in controller.tabBar.items ?? [] {
                guard let title = tab.title, let icon = byTitle[title], tab.selectedImage !== icon.selected else { continue }
                tab.selectedImage = icon.selected
            }
        }
    }

    private init?(page: AppPage) {
        let artwork: UIImage?
        if let symbol = page.systemImage {
            artwork = UIImage(systemName: symbol, withConfiguration: UIImage.SymbolConfiguration(pointSize: 20, weight: .light))
        } else {
            artwork = UIImage(named: "CardsTab")
        }
        guard let artwork else { return nil }
        // UIKit owns the glass capsule. Inset both templates equally within its icon slot
        // so the drawing keeps clear of the edge without changing the tap target.
        let size = page.systemImage == nil ? CGSize(width: 21, height: 21) : artwork.size
        let slot = CGSize(width: size.width, height: max(size.height, 24))
        let bounds = CGRect(x: 0, y: (slot.height - size.height) / 2, width: size.width, height: size.height)
        let renderer = UIGraphicsImageRenderer(size: slot)
        func mask(opacity: CGFloat) -> UIImage {
            renderer.image { _ in
                artwork.draw(in: bounds, blendMode: .normal, alpha: opacity)
            }.withRenderingMode(.alwaysTemplate)
        }
        resting = mask(opacity: 0.65)
        selected = mask(opacity: 1)
    }
}
#endif
