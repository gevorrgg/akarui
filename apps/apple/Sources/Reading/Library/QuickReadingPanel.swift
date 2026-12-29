import SwiftUI

/// Quick Reading: Find a Text picks the text of the library that suits the learner best now; each
/// further press skips previous suggestions until all matching texts have been shown. Topic,
/// difficulty, length and script are optional and start automatic.
struct QuickReadingPanel: View {
    #if os(macOS)
    private static let padding: CGFloat = 24
    #else
    private static let padding: CGFloat = 20
    #endif

    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let openText: (String, Bool) -> Void

    @AppStorage("reading.quick.category") private var topic = ""
    @AppStorage("reading.quick.level") private var difficulty = -1
    @AppStorage("reading.quick.length") private var length = QuickReadingLength.automatic.rawValue
    @AppStorage("reading.quick.script") private var script = ReadingScript.any.rawValue
    private var suggestions: QuickReadingSession { reading.suggestions }

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            // The button beside the title, or under it when they do not fit side by side (iPhone).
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

            QuickReadingSettingsMenus(topic: $topic, difficulty: $difficulty, length: $length, script: $script)
                .onChange(of: settings, initial: true) { suggestions.use(settings) }

            if let pickedText = suggestions.choice {
                Divider()
                QuickReadingResult(choice: pickedText, categoryName: reading.categoryName(pickedText.text.primaryCategory)) {
                    openText(pickedText.text.uid, pickedText.text.isHiraganaEdition)
                }
                .disabled(suggestions.isChoosing)
                .opacity(suggestions.isChoosing ? 0.5 : 1)
                .id(pickedText.text.uid)
                .transition(.opacity)
            } else if suggestions.foundNothing {
                Text("No text matches all these filters. Try Any Topic, a different level or Automatic length.")
                    .foregroundStyle(.secondary)
            }
        }
        .padding(Self.padding)
        .background(RoundedRectangle(cornerRadius: Radius.card, style: .continuous).fill(akarui.colors.surface))
        .animation(akarui.animation(.easeOut(duration: 0.2)), value: suggestions.choice?.text.uid)
    }

    private var findButton: some View {
        let isFirstPick = suggestions.choice == nil
        return Button {
            let filters = settings
            Task { await pickText(for: filters) }
        } label: {
            Label(isFirstPick ? "Find a Text" : "Another Text", systemImage: isFirstPick ? "text.magnifyingglass" : "arrow.clockwise")
                .padding(.horizontal, 6)
        }
        .prominentAction()
        .controlSize(.large)
        .keyboardShortcut("g", modifiers: .command)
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

/// Topic, difficulty, length and script: on one line, in two lines of two, or, on a narrow
/// screen, a row each with the name before the menu.
private struct QuickReadingSettingsMenus: View {
    @Environment(ReadingState.self) private var reading
    @Binding var topic: String
    @Binding var difficulty: Int
    @Binding var length: String
    @Binding var script: String

    var body: some View {
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 18) {
                LabeledMenu(label: "Topic") { topicMenu }
                LabeledMenu(label: "Difficulty") { difficultyMenu }
                LabeledMenu(label: "Length") { lengthMenu }
                LabeledMenu(label: "Script") { scriptMenu }
            }

            VStack(alignment: .leading, spacing: 10) {
                HStack(spacing: 18) {
                    LabeledMenu(label: "Topic") { topicMenu }
                    LabeledMenu(label: "Difficulty") { difficultyMenu }
                }
                HStack(spacing: 18) {
                    LabeledMenu(label: "Length") { lengthMenu }
                    LabeledMenu(label: "Script") { scriptMenu }
                }
            }

            Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 8) {
                settingRow("Topic") { topicMenu }
                settingRow("Difficulty") { difficultyMenu }
                settingRow("Length") { lengthMenu }
                settingRow("Script") { scriptMenu }
            }
        }
    }

    private func settingRow(_ name: String, @ViewBuilder menu: () -> some View) -> some View {
        GridRow {
            Text(name)
                .foregroundStyle(.secondary)
                .fixedSize()
            menu()
        }
    }

    private var topicMenu: some View {
        FilterMenu(title: "Topic", selection: $topic, options: [("", "Any Topic")] + reading.categories.map { ($0.id, $0.name) })
    }

    private var difficultyMenu: some View {
        FilterMenu(title: "Difficulty", selection: $difficulty, options: [(-1, "Automatic")] + ReadingLevel.allCases.map { ($0.rawValue, $0.name) })
    }

    private var lengthMenu: some View {
        FilterMenu(title: "Length", selection: $length, options: QuickReadingLength.allCases.map { ($0.rawValue, $0.name) })
    }

    private var scriptMenu: some View {
        FilterMenu(title: "Script", selection: $script, options: ReadingScript.allCases.map { ($0.rawValue, $0 == .any ? "Any" : $0.name) })
            .help("Hiragana Only includes offline reading editions. The level badge refers to the original.")
    }
}

/// The picked text: its title, level, author and length, its opening, why it was picked, and Read.
private struct QuickReadingResult: View {
    @Environment(\.akarui) private var akarui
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
                .keyboardShortcut(.defaultAction)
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
