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
    let shape: Shape

    func body(content: Content) -> some View {
        if #available(iOS 26, macOS 26, *) {
            content
                .contentShape(shape)
                .glassEffect(.regular.interactive(), in: shape)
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
    @Environment(\.akarui) private var akarui
    let systemImage: String
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Image(systemName: systemImage)
                .font(.body.weight(.medium))
                .foregroundStyle(akarui.colors.ink)
                .frame(width: ExpandingSearchField.closedWidth, height: ExpandingSearchField.closedWidth)
                .glassBackground(in: Circle())
        }
        .buttonStyle(.plain)
    }
}
