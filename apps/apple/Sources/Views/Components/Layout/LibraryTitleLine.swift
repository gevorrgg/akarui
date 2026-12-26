#if os(iOS)
import SwiftUI

/// Give the title the centre of the column, not the centre of the space between actions.
/// When the keyboard is up a width change only moves the field; it never replaces the editor.
struct LibraryTitleLine<Leading: View, Trailing: View>: View {
    let title: String
    @Binding var search: String
    let prompt: String
    let closeRequests: Int
    let leading: Leading
    let trailing: Trailing
    @Environment(\.akarui) private var akarui
    @Environment(\.isOverLearn) private var isOverLearn
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(Navigator.self) private var navigator
    @State private var searchOpen = false
    @State private var lineWidth: CGFloat = 0
    @State private var headingWidth: CGFloat = 0
    @State private var actionWidth: CGFloat = 0
    @ScaledMetric(relativeTo: .largeTitle) private var minimumFieldWidth: CGFloat = 112

    @ScaledMetric(relativeTo: .body) private var fieldHeight: CGFloat = 38
    private let buttonSize = ExpandingSearchField.closedWidth
    private let gap: CGFloat = 10

    private var wing: CGFloat {
        max(buttonSize, floor((lineWidth - headingWidth) / 2) - gap)
    }

    private var reservedWidth: CGFloat {
        Trailing.self == EmptyView.self ? 0 : actionWidth + gap
    }

    private var separateLine: Bool {
        searchOpen && wing - reservedWidth < minimumFieldWidth
    }

    private var fieldWidth: CGFloat {
        if separateLine { return max(buttonSize, lineWidth) }
        return min(ExpandingSearchField.openWidth, max(buttonSize, wing - reservedWidth))
    }

    var body: some View {
        titleAndActions
            .padding(.bottom, separateLine ? max(buttonSize, fieldHeight) + gap : 0)
            .overlay(alignment: separateLine ? .bottomTrailing : .trailing) {
                ExpandingSearchField(text: $search, prompt: prompt, isOpen: $searchOpen,
                                     expandedWidth: fieldWidth, closeRequests: closeRequests)
                    .padding(.trailing, separateLine ? 0 : reservedWidth)
            }
        .onGeometryChange(for: CGFloat.self) { $0.size.width } action: { lineWidth = $0 }
        .padding(.horizontal, 16)
        .padding(.top, 4)
        .padding(.bottom, 8)
        .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.18)), value: searchOpen)
    }

    private var titleAndActions: some View {
        Text(title)
            .font(.largeTitle.bold())
            .foregroundStyle(akarui.colors.ink)
            .lineLimit(1)
            .minimumScaleFactor(0.5)
            .accessibilityAddTraits(.isHeader)
            .onGeometryChange(for: CGFloat.self) { $0.size.width } action: { headingWidth = $0 }
            .padding(.horizontal, buttonSize + gap + reservedWidth)
            .frame(maxWidth: .infinity, minHeight: searchOpen && !separateLine ? max(buttonSize, fieldHeight) : buttonSize)
            .overlay(alignment: .leading) {
                if isOverLearn {
                    CloseButton { navigator.pageOverLearn = nil }
                        .frame(width: buttonSize, height: buttonSize)
                        .glassBackground(in: Circle())
                } else {
                    leading.frame(maxWidth: wing, alignment: .leading)
                }
            }
            .overlay(alignment: .trailing) {
                trailing.onGeometryChange(for: CGFloat.self) { $0.size.width } action: { actionWidth = $0 }
            }
    }
}
#endif
