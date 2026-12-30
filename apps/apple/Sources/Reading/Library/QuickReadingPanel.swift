import SwiftUI

/// Quick Reading: Find a Text picks the text of the library that suits the learner best now; each
/// further press skips previous suggestions until all matching texts have been shown. Topic,
/// difficulty, length and script are optional and start automatic.
struct QuickReadingPanel: View {
    @Environment(AppState.self) private var state
    @IsShownPage private var isShown: Bool
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let openText: (String, Bool) -> Void
    var pairedSettings = false

    @AppStorage("reading.quick.category") private var topic = ""
    @AppStorage("reading.quick.level") private var difficulty = -1
    @AppStorage("reading.quick.length") private var length = QuickReadingLength.automatic.rawValue
    @AppStorage("reading.quick.script") private var script = ReadingScript.any.rawValue
    private var suggestions: QuickReadingSession { reading.suggestions }

    var body: some View {
        VStack(alignment: .leading, spacing: ReadingPageLayout.usesMobileControls ? 12 : 16) {
            #if os(iOS)
            HStack(spacing: 12) {
                Text("Quick Reading")
                    .font(ReadingPageLayout.sectionFont)
                    .accessibilityAddTraits(.isHeader)
                if pairedSettings {
                    Spacer(minLength: 0)
                    findButton.modifier(LearningActionStyle()).frame(width: 222)
                }
            }
            settingsMenus.readingCard(verticalInset: 4)
            if !pairedSettings { findButton.modifier(LearningActionStyle()) }
            #else
            headingWithAction
            settingsMenus
            #endif

            if let pickedText = suggestions.choice {
                #if os(macOS)
                Divider()
                #endif
                QuickReadingResult(choice: pickedText, categoryName: reading.categoryName(pickedText.text.primaryCategory)) {
                    openText(pickedText.text.uid, pickedText.text.isHiraganaEdition)
                }
                #if os(iOS)
                .readingCard()
                #endif
                .disabled(suggestions.isChoosing)
                .opacity(suggestions.isChoosing ? 0.5 : 1)
                .id(pickedText.text.uid)
                .transition(.opacity)
            } else if suggestions.foundNothing {
                Text("No text matches all these filters. Try Any Topic, a different level or Automatic length.")
                    .foregroundStyle(.secondary)
            }
        }
        #if os(macOS)
        .padding(24)
        .background(RoundedRectangle(cornerRadius: Radius.card, style: .continuous).fill(akarui.colors.surface))
        #endif
        .animation(akarui.animation(.easeOut(duration: 0.2)), value: suggestions.choice?.text.uid)
    }

    private var settingsMenus: some View {
        QuickReadingSettingsMenus(topic: $topic, difficulty: $difficulty, length: $length, script: $script,
                                  pairedSettings: pairedSettings)
            .onChange(of: settings, initial: true) { suggestions.use(settings) }
    }

    #if os(macOS)
    private var headingWithAction: some View {
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .center, spacing: 16) {
                QuickReadingHeading()
                Spacer()
                findButton
            }
            VStack(alignment: .leading, spacing: 14) {
                QuickReadingHeading()
                findButton
            }
        }
        .prominentAction()
        .controlSize(.large)
    }
    #endif

    private var findButton: some View {
        let isFirstPick = suggestions.choice == nil
        return Button {
            let filters = settings
            Task { await pickText(for: filters) }
        } label: {
            Label(isFirstPick ? "Find a Text" : "Another Text", systemImage: isFirstPick ? "text.magnifyingglass" : "arrow.clockwise")
                #if os(iOS)
                .font(.body.weight(.semibold))
                .frame(maxWidth: .infinity, minHeight: 22)
                #else
                .padding(.horizontal, 6)
                #endif
        }
        .keyboardShortcut(isShown ? KeyboardShortcut("g", modifiers: .command) : nil)
        .help(isFirstPick ? "Pick a text for you from the library (⌘G)" : "Pick the next best text for you (⌘G)")
        .disabled(reading.library == nil || suggestions.isChoosing)
    }

    private var settings: QuickReadingSettings {
        QuickReadingSettings(
            category: topic.isEmpty ? nil : topic,
            level: ReadingLevel(rawValue: difficulty),
            length: QuickReadingLength(rawValue: length) ?? .automatic,
            script: ReadingScript(rawValue: script) ?? .any
        )
    }

    private func pickText(for filters: QuickReadingSettings) async {
        guard let library = reading.library else { return }
        _ = await state.attempt("Choosing a text") {
            try await suggestions.find(for: filters) { skipped in
                await reading.reloadProfile(from: state)
                return try await QuickReading.choose(
                    library: library, profile: reading.profile, history: reading.historySnapshot,
                    settings: filters, skipping: skipped
                )
            }
        }
    }
}

#if os(macOS)
private struct QuickReadingHeading: View {
    @Environment(\.akarui) private var akarui

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Quick Reading")
                .font(.librarySection)
                .foregroundStyle(akarui.colors.ink)
            Text("Picks a text from the library that suits what you know now.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
    }
}
#endif

/// Each mobile setting has a full touch target. Mac adapts the menus to the window.
private struct QuickReadingSettingsMenus: View {
    @Environment(ReadingState.self) private var reading
    @Binding var topic: String
    @Binding var difficulty: Int
    @Binding var length: String
    @Binding var script: String
    let pairedSettings: Bool

    var body: some View {
        if pairedSettings {
            VStack(spacing: 0) {
                menuPair { topicMenu } second: { difficultyMenu }
                Divider()
                menuPair { lengthMenu } second: { scriptMenu }
            }
        } else if ReadingPageLayout.usesMobileControls {
            VStack(spacing: 0) {
                topicMenu
                Divider()
                difficultyMenu
                Divider()
                lengthMenu
                Divider()
                scriptMenu
            }
        } else {
            adaptiveMenus
        }
    }

    /// Equal-width columns keep the controls aligned even if a longer option wraps.
    private func menuPair(@ViewBuilder first: () -> some View, @ViewBuilder second: () -> some View) -> some View {
        HStack(spacing: 16) {
            first().frame(maxWidth: .infinity)
            Divider().frame(height: 22)
            second().frame(maxWidth: .infinity)
        }
    }

    /// Lay out each native menu once. Measuring several copies also builds all
    /// of their picker options on every visit to Reading.
    private var adaptiveMenus: some View {
        QuickReadingMenuLayout {
            LabeledMenu(label: "Topic") { topicMenu }
            LabeledMenu(label: "Difficulty") { difficultyMenu }
            LabeledMenu(label: "Length") { lengthMenu }
            LabeledMenu(label: "Script") { scriptMenu }
        }
    }

    private var topicMenu: some View {
        FilterMenu(title: "Topic", selection: $topic, options: [("", "Any Topic")] + reading.categories.map { ($0.id, $0.name) },
                   isSettingRow: ReadingPageLayout.usesMobileControls)
    }

    private var difficultyMenu: some View {
        FilterMenu(title: "Difficulty", selection: $difficulty, options: [(-1, "Automatic")] + ReadingLevel.allCases.map { ($0.rawValue, $0.name) },
                   isSettingRow: ReadingPageLayout.usesMobileControls)
    }

    private var lengthMenu: some View {
        FilterMenu(title: "Length", selection: $length, options: QuickReadingLength.allCases.map { ($0.rawValue, $0.name) },
                   isSettingRow: ReadingPageLayout.usesMobileControls)
    }

    private var scriptMenu: some View {
        FilterMenu(title: "Script", selection: $script, options: ReadingScript.allCases.map { ($0.rawValue, $0 == .any ? "Any" : $0.name) },
                   isSettingRow: ReadingPageLayout.usesMobileControls)
            .help("Hiragana Only includes offline reading editions. The level badge refers to the original.")
    }
}

/// Keep all four settings together when possible. Only the selected values
/// compress; narrower windows use aligned pairs rather than a lone last menu.
private struct QuickReadingMenuLayout: Layout {
    private let columnGap: CGFloat = 14
    private let rowGap: CGFloat = 10

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let ideal = subviews.map { $0.sizeThatFits(.unspecified) }
        let naturalWidth = ideal.reduce(0) { $0 + $1.width } + 3 * columnGap
        let width = min(proposal.width ?? naturalWidth, naturalWidth)
        let columns = columnWidths(for: width, subviews: subviews)
        let rows = CGFloat(subviews.count / columns.count)
        let height = ideal.map(\.height).max() ?? 0
        return CGSize(width: width, height: height * rows + rowGap * (rows - 1))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let columns = columnWidths(for: bounds.width, subviews: subviews)
        let rows = CGFloat(subviews.count / columns.count)
        let height = (bounds.height - rowGap * (rows - 1)) / rows
        for (index, menu) in subviews.enumerated() {
            let column = index % columns.count
            let left = bounds.minX + columns.prefix(column).reduce(0, +) + CGFloat(column) * columnGap
            let top = bounds.minY + CGFloat(index / columns.count) * (height + rowGap)
            menu.place(at: CGPoint(x: left, y: top), proposal: ProposedViewSize(width: columns[column], height: height))
        }
    }

    private func columnWidths(for width: CGFloat, subviews: Subviews) -> [CGFloat] {
        let minimum = subviews.map { $0.sizeThatFits(ProposedViewSize(width: 0, height: nil)).width }
        var available = width - 3 * columnGap - minimum.reduce(0, +)
        if available < 0 {
            let half = (width - columnGap) / 2
            return minimum.allSatisfy { $0 <= half } ? [half, half] : [width]
        }

        // Fit short values first so a long script or topic cannot truncate all four.
        let extra = zip(subviews, minimum).map { max(0, $0.sizeThatFits(.unspecified).width - $1) }
        var widths = minimum
        let shortestFirst = extra.indices.sorted { extra[$0] < extra[$1] }
        for (position, index) in shortestFirst.enumerated() {
            let addition = min(extra[index], available / CGFloat(extra.count - position))
            widths[index] += addition
            available -= addition
        }
        return widths
    }
}

/// The picked text: its title, level, author and length, its opening, why it was picked, and Read.
private struct QuickReadingResult: View {
    @Environment(\.akarui) private var akarui
    @IsShownPage private var isShown: Bool
    let choice: QuickReadingChoice
    let categoryName: String?
    let read: () -> Void

    private var details: String {
        ([choice.text.isHiraganaEdition ? nil : choice.text.author, categoryName, "\(choice.text.readingMinutes) min"] as [String?])
            .compactMap { $0 }
            .joined(separator: " · ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 4) {
                HStack(alignment: .firstTextBaseline, spacing: 10) {
                    Text(choice.text.title)
                        .font(akarui.characterFont(size: 24))
                        .foregroundStyle(akarui.colors.ink)
                    LevelBadge(level: choice.text.level)
                    Spacer()
                }
                Text(details)
                    .foregroundStyle(.secondary)
            }

            Text(choice.text.excerpt)
                .font(akarui.characterFont(size: 15))
                .foregroundStyle(akarui.colors.ink.opacity(0.85))
                .lineLimit(2)

            reasons

            if choice.isHarderThanWanted {
                Label("This may be more challenging than you prefer: it is the closest text the library has.", systemImage: "exclamationmark.triangle")
                    .font(.callout)
                    .foregroundStyle(akarui.colors.ink)
            }

            Button("Read", action: read)
                .buttonStyle(.bordered)
                #if os(iOS)
                .buttonBorderShape(.capsule)
                .controlSize(.large)
                #endif
                .keyboardShortcut(isShown ? .defaultAction : nil)
                .padding(.top, 4)
        }
    }

    /// Why this text was picked.
    private var reasons: some View {
        VStack(alignment: .leading, spacing: 2) {
            ForEach(choice.reasons, id: \.self) { reason in
                Text(reason).font(.callout).foregroundStyle(.secondary)
            }
        }
    }
}
