import SwiftUI

extension View {
    /// Puts Liquid Glass behind the view, in the given shape, as on the system's own search fields
    /// and toolbar buttons. Before iOS 26 and macOS 26, which have no glass, it is the surface
    /// colour with a thin edge.
    func glassBackground<Shape: InsettableShape>(in shape: Shape) -> some View {
        modifier(GlassBackground(shape: shape))
    }
}

private struct GlassBackground<Shape: InsettableShape>: ViewModifier {
    @Environment(\.akarui) private var akarui
    @Environment(\.colorScheme) private var colorScheme
    let shape: Shape

    func body(content: Content) -> some View {
        if #available(iOS 26, macOS 26, *) {
            content
                .contentShape(shape)
                .glassEffect(.regular.interactive(), in: shape)
                // Built anew when light or dark changes: glass that is already there takes about
                // 1.5 s to settle into the new look, while the page around it changes at once, so
                // the theme fade either waited for it or let it change in view afterwards.
                .id(colorScheme)
        } else {
            content
                .background(shape.fill(akarui.colors.surface))
                .overlay(shape.strokeBorder(akarui.colors.ghost, lineWidth: 1))
                .contentShape(shape)
        }
    }
}

/// A round glass button with an icon, as large as the closed search beside it.
struct GlassCircleButton: View {
    let systemImage: String
    let action: () -> Void

    var body: some View {
        Button(action: action) { GlassCircleLabel(systemImage: systemImage) }
            .buttonStyle(.plain)
    }
}

/// Keep toolbar actions aligned whether a click opens a menu or runs a command.
struct GlassCircleLabel: View {
    @Environment(\.akarui) private var akarui
    let systemImage: String

    var body: some View {
        Image(systemName: systemImage)
            .font(.body.weight(.medium))
            .foregroundStyle(akarui.colors.ink)
            .frame(width: ExpandingSearchField.closedWidth, height: ExpandingSearchField.closedWidth)
            .glassBackground(in: Circle())
    }
}
