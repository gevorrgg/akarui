import SwiftUI

/// With accessibility text, preserve the whole exercise name even if it needs its own row.
struct QuickPracticeGrid: View {
    @Environment(\.dynamicTypeSize) private var typeSize
    let pins: [PracticePin]
    var compact = false

    var body: some View {
        #if os(iOS)
        let gap: CGFloat = compact ? 10 : 12
        #else
        let gap: CGFloat = 12
        #endif
        PracticeGridLayout(columns: typeSize.isAccessibilitySize ? 1 : 2, gap: gap) {
            ForEach(pins) { PracticeButton(pin: $0, compact: compact) }
        }
    }
}

/// Measure every label at its final width before laying out the buttons. Unlike a lazy
/// grid, this also gives the second row the height needed by a long name in the first.
struct PracticeGridLayout: Layout {
    let columns: Int
    var gap: CGFloat = 12
    private var columnGaps: CGFloat { CGFloat(columns - 1) * gap }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard !subviews.isEmpty else { return .zero }
        let width: CGFloat
        if let proposed = proposal.width, proposed.isFinite {
            width = proposed
        } else {
            let widest = subviews.map { $0.sizeThatFits(.unspecified).width }.max() ?? 0
            width = widest * CGFloat(columns) + columnGaps
        }
        let tile = ProposedViewSize(width: max(0, width - columnGaps) / CGFloat(columns), height: nil)
        let height = subviews.map { $0.sizeThatFits(tile).height }.max() ?? 0
        let rows = (subviews.count + columns - 1) / columns
        return CGSize(width: width, height: CGFloat(rows) * height + CGFloat(rows - 1) * gap)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        guard !subviews.isEmpty else { return }
        let rows = (subviews.count + columns - 1) / columns
        let width = max(0, bounds.width - columnGaps) / CGFloat(columns)
        let height = max(0, bounds.height - CGFloat(rows - 1) * gap) / CGFloat(rows)
        for (position, button) in subviews.enumerated() {
            let left = bounds.minX + CGFloat(position % columns) * (width + gap)
            let top = bounds.minY + CGFloat(position / columns) * (height + gap)
            button.place(at: CGPoint(x: left, y: top), proposal: ProposedViewSize(width: width, height: height))
        }
    }
}

private struct PracticeButton: View {
    @Environment(Navigator.self) private var navigator
    let pin: PracticePin
    let compact: Bool

    var body: some View {
        Button {
            navigator.startSession(focus: SessionFocus(quickId: pin.id))
        } label: {
            #if os(iOS)
            MobilePracticeShortcut(pin: pin, compact: compact)
            #else
            PracticeTile(pin: pin)
            #endif
        }
        .buttonStyle(PracticePress(usesGlass: false))
        .iPadPointerHighlight(radius: Radius.option)
        .disabled(!pin.available)
        .help(pin.available ? pin.name : "Requires a compatible script or Japanese voice")
    }
}

#if os(iOS)
/// Shortcuts are part of the scrolling content, below the floating glass controls.
private struct MobilePracticeShortcut: View {
    @ScaledMetric(relativeTo: .body) private var iconSize: CGFloat = 23
    @Environment(\.horizontalSizeClass) private var widthClass
    let pin: PracticePin
    let compact: Bool

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: 20, style: .continuous)
        VStack(alignment: .leading, spacing: 0) {
            Image(systemName: pin.icon)
                .font(.system(size: iconSize, weight: .medium))
                .foregroundStyle(.blue)
                .frame(height: iconSize + 2)
                .accessibilityHidden(true)
            Spacer(minLength: compact ? 6 : 12)
            Text(pin.name)
                .font(.callout.weight(.semibold))
                .foregroundStyle(.primary)
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(.horizontal, 16)
        .padding(.vertical, compact ? 10 : 14)
        .frame(maxWidth: .infinity, minHeight: compact ? 72 : (widthClass == .regular ? 112 : 90),
               maxHeight: .infinity, alignment: .leading)
        .mobileContentCard()
        .contentShape(shape)
    }
}
#endif

/// Share the visual tile, not its activation: no session can start from the editor.
struct PracticeTile: View {
    @Environment(\.akarui) private var akarui
    @State private var hovered = false
    @ScaledMetric private var minimumHeight: CGFloat = 68
    @ScaledMetric private var iconSize: CGFloat = 24
    let pin: PracticePin
    var editable = false
    var highlighted = false
    static let shape = RoundedRectangle(cornerRadius: Radius.card, style: .continuous)

    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    private var compact: Bool { sizeClass == .compact }
    #else
    private let compact = false
    #endif

    var body: some View {
        HStack(spacing: compact ? 6 : 10) {
            Image(systemName: pin.icon).font(.title3)
                .foregroundStyle(akarui.colors.accent)
                .frame(width: compact ? iconSize * 0.8 : iconSize, height: iconSize)
                .accessibilityHidden(true)
            Text(pin.name)
                .font((compact ? Font.subheadline : Font.body).weight(.medium))
                .minimumScaleFactor(0.88)
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
            if editable {
                Spacer(minLength: 0)
                Image(systemName: "chevron.down")
                    .font(.caption.weight(.medium))
                    .foregroundStyle(.secondary)
                    .accessibilityHidden(true)
            }
        }
        .padding(.horizontal, compact ? 10 : 14)
        .padding(.vertical, 10)
        .frame(maxWidth: .infinity, minHeight: minimumHeight, maxHeight: .infinity,
               alignment: .leading)
        .mobileGlass(in: Self.shape) {
            $0.background(akarui.colors.surfaceTinted(by: hovered ? 0.08 : 0), in: Self.shape)
        }
        .overlay {
            if highlighted {
                Self.shape.strokeBorder(akarui.colors.controlTint, lineWidth: 2)
                    .allowsHitTesting(false)
                    .accessibilityHidden(true)
            }
        }
        .contentShape(Self.shape)
        .onHover { hovered = $0 }
    }
}

struct PracticePress: ButtonStyle {
    var usesGlass = true
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        if usesGlass && MobileGlass.enabled {
            configuration.label.opacity(isEnabled ? 1 : 0.5)
        } else {
            configuration.label
                .scaleEffect(configuration.isPressed && !reduceMotion ? 0.975 : 1)
                .opacity(!isEnabled ? 0.5 : configuration.isPressed ? 0.75 : 1)
                .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.1)), value: configuration.isPressed)
        }
    }
}
