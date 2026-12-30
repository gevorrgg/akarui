import SwiftUI

/// Scroll positions live outside the replaceable list so switches and search
/// results cannot overwrite a shelf's position. Never reload the engine on scroll.
@MainActor
final class LessonPositions {
    struct Anchor {
        let id: String
        let top: CGFloat
        let height: CGFloat
    }
    var anchors: [String: Anchor] = [:]
    var focus: [String: String] = [:]
    var browsing: Set<String> = []
    var scrolled: Set<String> = []
    private var offsets: [String: CGFloat] = [:]
    var topInsets: [String: CGFloat] = [:]
    var viewportHeight: CGFloat = 0

    func offset(for shelf: String) -> CGFloat? {
        offsets[shelf]
    }

    func remember(_ offset: CGFloat, for shelf: String) {
        offsets[shelf] = offset
    }
}

/// The path, topic library and individual shelves share the same lazy native
/// rows, hover and Peek behaviour. Disclosure keys are scoped to the category.
struct LessonList: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let library: DeckLibrary
    let disclosures: PathDisclosures
    let positions: LessonPositions
    let shelf: String
    let open: (String) -> Void
    @State private var motions: [Int: Motion] = [:]

    private struct Motion {
        let generation = UUID()
        let limit: Int
    }

    var body: some View {
        let outline = LessonOutline(library: library, disclosures: disclosures, movingSections: motions.mapValues(\.limit))
        LessonViewport(outline: outline, shelf: shelf, positions: positions, toggle: toggle, open: open)
            .onChange(of: motions.mapValues(\.generation)) { previous, current in
                // Measure the bounded prefix at its starting height before animating.
                // Inserting and expanding in one update skips the first layout entirely.
                for (id, generation) in current where generation != previous[id] {
                    if let level = library.levels?.first(where: { $0.id == id }) {
                        animateDisclosure(level, generation: generation)
                    }
                }
            }
    }

    /// Animate only after an explicit press. Preserve the flat list and its scroll
    /// anchors; a second press reverses the motion and invalidates the first completion.
    private func toggle(_ level: DeckLevel) {
        positions.browsing.insert(shelf)
        guard !reduceMotion, akarui.usesAnimations else {
            motions[level.id] = nil
            disclosures.toggle(level, shelf: library.script)
            return
        }
        motions[level.id] = Motion(limit: max(1, Int(positions.viewportHeight / 40) + 2))
    }

    private func animateDisclosure(_ level: DeckLevel, generation: UUID) {
        withAnimation(.easeInOut(duration: 0.22), completionCriteria: .removed) {
            disclosures.toggle(level, shelf: library.script)
        } completion: {
            if motions[level.id]?.generation == generation {
                motions[level.id] = nil
            }
        }
    }
}

/// Keep scroll observations local: moving down the list does not rebuild its outline.
private struct LessonViewport: View {
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var widthClass
    #endif
    let outline: LessonOutline
    let shelf: String
    let positions: LessonPositions
    let toggle: (DeckLevel) -> Void
    let open: (String) -> Void
    @State private var position = ScrollPosition(idType: String.self)
    @State private var placed = false
    @ScaledMetric(relativeTo: .body) private var typicalRowHeight: CGFloat = 52

    var body: some View {
        ScrollViewReader { reader in
            listing
                .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { height in
                    positions.viewportHeight = height
                    if height > 0 && !placed { placeBeforeDisplay(reader, height: height) }
                }
                .onChange(of: outline.currentLesson) { previous, current in
                    guard previous != current, let current, !outline.searching else { return }
                    if !positions.browsing.contains(shelf) {
                        reader.scrollTo(outline.initialTarget ?? current, anchor: Self.focusPoint)
                    }
                    positions.focus[shelf] = current
                }
        }
    }

    // ScrollViewReader uses the whole viewport, including the translucent header.
    // Keep the target within the unobscured upper third, not behind the controls.
    private static let focusPoint = UnitPoint(x: 0.5, y: 0.42)

    /// Preserve a stable row and its displacement, even when a disclosure above it has
    /// changed height. An explicit user scroll takes priority over a newly scheduled row.
    private func placeBeforeDisplay(_ reader: ScrollViewProxy, height: CGFloat) {
        var instant = Transaction(animation: nil)
        instant.disablesAnimations = true
        withTransaction(instant) {
            let followsCourse = !positions.browsing.contains(shelf) &&
                (!positions.scrolled.contains(shelf) || positions.focus[shelf] != outline.currentLesson)
            if followsCourse, let target = outline.initialTarget {
                // Do not push the first alphabet halfway under the glass just
                // because a static topic caption was added above the first N5 row.
                // Short windows and larger type still need to reveal the lesson.
                let visibleLead = max(2, Int(height * Self.focusPoint.y / typicalRowHeight))
                if let index = outline.rows.firstIndex(where: { $0.id == target }), index > visibleLead {
                    reader.scrollTo(target, anchor: Self.focusPoint)
                }
            } else if positions.scrolled.contains(shelf), let offset = positions.offset(for: shelf), offset > 0 {
                // SwiftUI interprets scrollTo(y: 0) as a content coordinate, not
                // as the natural top with the bar inset. Replaying it would scroll
                // a stationary shelf further under its header on every return.
                if let anchor = positions.anchors[shelf], outline.rows.contains(where: { $0.id == anchor.id }) {
                    // The row frame is relative to the readable area. The reader uses
                    // the whole scroll surface, including the top bar, as its origin.
                    let top = anchor.top + (positions.topInsets[shelf] ?? 0)
                    reader.scrollTo(anchor.id, anchor: UnitPoint(x: 0.5, y: top / max(1, height - anchor.height)))
                } else {
                    position.scrollTo(y: offset - (positions.topInsets[shelf] ?? 0))
                }
            }
            positions.focus[shelf] = outline.currentLesson
            placed = true
        }
    }

    private struct ScrollSample: Equatable {
        let offset, topInset: CGFloat
    }

    private var listing: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 0) {
                ForEach(outline.rows) { row in
                    let reveal = outline.reveals[row.id]
                    LessonRevealLayout(reveal: reveal, progress: reveal?.expanding == false ? 0 : 1) {
                        rowView(row)
                    }
                        .clipped()
                        .id(row.id)
                        .onGeometryChange(for: CGRect?.self) { proxy in
                            let frame = proxy.frame(in: .scrollView)
                            return frame.minY <= 0 && frame.maxY > 0 ? frame : nil
                        } action: { frame in
                            if placed, !outline.searching, positions.scrolled.contains(shelf), let frame {
                                positions.anchors[shelf] = .init(id: row.id, top: frame.minY, height: frame.height)
                            }
                        }
                }
            }
            #if os(iOS)
            .frame(maxWidth: 840)
            .padding(.horizontal, widthClass == .regular ? 20 : 16)
            #else
            .frame(maxWidth: 700)
            .padding(.horizontal, 16)
            #endif
            .padding(.bottom, 24)
            .frame(maxWidth: .infinity)
        }
        .scrollPosition($position)
        .onScrollPhaseChange { _, phase in
            if (phase == .interacting || phase == .decelerating) && !outline.searching {
                positions.browsing.insert(shelf)
                positions.scrolled.insert(shelf)
            }
        }
        .onScrollGeometryChange(for: ScrollSample.self) { geometry in
            ScrollSample(offset: geometry.contentOffset.y, topInset: geometry.contentInsets.top)
        } action: { _, sample in
            if placed && !outline.searching {
                positions.topInsets[shelf] = sample.topInset
                positions.remember(max(0, sample.offset + sample.topInset), for: shelf)
            }
        }
        .scrollDismissesKeyboard(.immediately)
    }

    @ViewBuilder
    private func rowView(_ row: LessonOutline.Row) -> some View {
        switch row {
        case .stage(let level, let expanded):
            PathHeading(level: level, expanded: expanded) {
                toggle(level)
            }
        case .heading(_, let title):
            #if os(iOS)
            let heading = Heading(outline.searching ? "Search Results" : title).padding(.leading, 4)
            #else
            let heading = Text(title).font(.studySection).padding(.leading, 10)
            #endif
            heading
                .padding(.top, 20)
                .padding(.bottom, 10)
                .accessibilityAddTraits(.isHeader)
        case .topic(let firstLesson, let title, let firstInStage):
            Text(verbatim: title)
                #if os(iOS)
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(.secondary)
                .padding(.horizontal, 12)
                .padding(.bottom, 8)
                #else
                .font(.lessonTopic)
                .padding(.leading, 34)
                .padding(.trailing, 12)
                .padding(.bottom, 5)
                #endif
                .fixedSize(horizontal: false, vertical: true)
                .padding(.top, firstInStage ? 8 : 22)
                .accessibilityAddTraits(.isHeader)
                .accessibilityIdentifier("path.topic." + firstLesson)
        case .note(_, let text):
            Text(text)
                .font(.footnote)
                .foregroundStyle(.secondary)
                .padding(.horizontal, 10)
                .padding(.top, 10)
        case .lesson(let deck, let first, let last):
            // Round only the group's outer corners. Each row remains an independent
            // lazy scroll target, including during disclosure and search.
            #if os(iOS)
            let radius: CGFloat = 20
            let inset: CGFloat = 12
            #else
            let radius: CGFloat = 12
            let inset: CGFloat = 9
            #endif
            let shape = UnevenRoundedRectangle(topLeadingRadius: first ? radius : 0, bottomLeadingRadius: last ? radius : 0,
                                             bottomTrailingRadius: last ? radius : 0, topTrailingRadius: first ? radius : 0,
                                             style: .continuous)
            DeckRow(deck: deck, showsLevel: outline.searching,
                    insets: EdgeInsets(top: inset, leading: 12, bottom: inset, trailing: 12), open: open)
                #if os(iOS)
                .background(akarui.colors.surface, in: shape)
                #else
                .clipShape(shape)
                #endif
                .overlay(alignment: .bottom) {
                    if !last { Divider().padding(.horizontal, 12) }
                }
        }
    }
}

/// A single moving edge reveals the already measured rows in order. Never squeeze
/// the labels or change the proposal used to wrap text during an animation.
private struct LessonRevealLayout: Layout {
    let reveal: LessonOutline.Reveal?
    var progress: CGFloat
    var animatableData: CGFloat {
        get { progress }
        set { progress = newValue }
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let available = ProposedViewSize(width: proposal.width, height: nil)
        var size = subviews.first?.sizeThatFits(available) ?? .zero
        if let reveal { size.height *= reveal.visibleFraction(at: progress) }
        return size
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: bounds.origin, anchor: .topLeading,
                              proposal: ProposedViewSize(width: proposal.width, height: nil))
    }
}

private struct PathHeading: View {
    let level: DeckLevel
    let expanded: Bool
    let toggle: () -> Void

    var body: some View {
        Button(action: toggle) {
            HStack(spacing: 10) {
                Image(systemName: "chevron.forward")
                    .rotationEffect(.degrees(expanded ? 90 : 0))
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                    .frame(width: 14)
                Text(level.name)
                    #if os(iOS)
                    .font(.title3.bold())
                    #else
                    .font(.studySection)
                    #endif
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 0)
                if let learned = level.learnedCount, let total = level.totalCount {
                    Text(verbatim: level.progressText ?? "\(learned)/\(total)")
                        .font(.lessonProgress)
                        .foregroundStyle(.secondary)
                        .fixedSize()
                        .accessibilityLabel(level.progressText ?? "\(learned) of \(total) learned")
                }
            }
            .frame(minHeight: 44)
            #if os(iOS)
            .padding(.horizontal, 4)
            #else
            .padding(.horizontal, 10)
            #endif
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .padding(.top, 8)
        .accessibilityIdentifier("path.stage.\(level.id)")
        .accessibilityValue(expanded ? "Expanded" : "Collapsed")
        .accessibilityAddTraits(.isHeader)
        .help(expanded ? "Collapse \(level.name)" : "Expand \(level.name)")
    }
}
