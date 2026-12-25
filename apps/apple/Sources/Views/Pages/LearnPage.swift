import SwiftUI

/// The home page has one main action: Start Learning. Around it, quietly: what is waiting today,
/// the next character, what was done today, and the last months of practice.
struct LearnPage: View {
    @Environment(AppState.self) private var state
    @State private var home: Loaded<HomeState> = .loading

    var body: some View {
        LoadedView(loaded: home) { shownHome in
            HomeContent(home: shownHome)
        }
        .task(id: reloadKey) {
            home = await Loaded.run { try await state.home() }
        }
    }

    /// The home reloads when progress or settings change.
    private var reloadKey: String {
        let settingsKey = state.settings.map { "\($0.study)" } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(settingsKey)"
    }
}

private struct HomeContent: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let home: HomeState

    var body: some View {
        FoldReader { fold in
            if let fold {
                // On a folding display the main action keeps one side; the day's practice the other.
                FoldSplit(fold: fold) {
                    Page { mainAction(isCompact: false).frame(maxWidth: .infinity).padding(.top, 24) }
                } secondary: {
                    Page { practice(isCompact: false).frame(maxWidth: .infinity).padding(.top, 48) }
                }
            } else {
                fitted
            }
        }
    }

    /// The page without scrolling wherever it can be: as it is on a tall screen; on a short, wide one
    /// (a phone on its side, the closed iPhone Duo held sideways) the main action and the practice
    /// side by side; on a short, narrow one, tighter. Only text made very large still scrolls.
    private var fitted: some View {
        GeometryReader { proxy in
            let size = proxy.size
            let isTall = size.height >= heightForFullLayout
            // Only a phone on its side is this short; an iPad on its side keeps one centred column.
            let isWide = size.width > size.height && size.height < Self.heightForOneColumn

            ScrollView {
                Group {
                    if isTall {
                        stacked(isCompact: false)
                    } else if isWide {
                        sideBySide
                    } else {
                        stacked(isCompact: true)
                    }
                }
                .frame(minHeight: size.height, alignment: isTall ? .top : .center)
            }
            .scrollBounceBehavior(.basedOnSize)
            .scrollIndicators(.hidden)
        }
        .background(akarui.colors.page)
        .toolbarHaze()
    }

    /// The height the page takes as it is, with the usual text size: less, and it is laid out tighter.
    private var heightForFullLayout: CGFloat {
        let heightForKnownAlphabetButton: CGFloat = home.kanaToConfirm == nil ? 0 : 56
        return 660 + heightForKnownAlphabetButton
    }

    /// Below this the tighter column does not fit either, and the parts go side by side.
    private static let heightForOneColumn: CGFloat = 480

    private func stacked(isCompact: Bool) -> some View {
        VStack(spacing: isCompact ? 8 : 24) {
            mainAction(isCompact: isCompact)
            practice(isCompact: isCompact)
        }
        .frame(maxWidth: 680)
        .padding(.horizontal, 20)
        .padding(.top, isCompact ? 8 : 44)
        .padding(.bottom, isCompact ? 8 : 20)
        .frame(maxWidth: .infinity)
    }

    private var sideBySide: some View {
        HStack(alignment: .center, spacing: 32) {
            // No large next character here: the row is too short for it beside Start Learning.
            mainAction(isCompact: true, showsNextSymbol: false)
                .frame(maxWidth: .infinity)
            practice(isCompact: true)
                .frame(maxWidth: .infinity)
        }
        .frame(maxWidth: 760)
        .padding(.horizontal, 20)
        .padding(.vertical, 8)
        .frame(maxWidth: .infinity)
    }

    /// The script, the next character and Start Learning.
    private func mainAction(isCompact: Bool, showsNextSymbol: Bool = true) -> some View {
        VStack(spacing: isCompact ? 12 : 24) {
            if home.scripts.count > 1 {
                // The same glass choice as the script on Cards.
                GlassChoice(choices: home.scripts, chosenValue: home.script, label: "Script", choose: changeScript)
            }

            VStack(spacing: 12) {
                if showsNextSymbol, !home.nextSymbol.isEmpty {
                    JapaneseText(home.nextSymbol, size: isCompact ? 60 : 88, color: akarui.colors.ink.opacity(0.85))
                        .contentTransition(.opacity)
                }

                PageTitle(home.workText).multilineTextAlignment(.center)

                if home.hasReachedLimit {
                    MutedText(home.limitText).multilineTextAlignment(.center)
                }

                Button("Start Learning") { navigator.startSession() }
                    .buttonStyle(.primary)
                    .keyboardShortcut(.defaultAction)
                    .padding(.top, 8)

                ProfileChooser(home: home)

                if let kana = home.kanaToConfirm {
                    KnownAlphabetButton(kana: kana)
                }
            }
            .padding(.vertical, isCompact ? 4 : 24)
        }
    }

    /// What was done today and in the last months.
    private func practice(isCompact: Bool) -> some View {
        VStack(spacing: isCompact ? 12 : 24) {
            if !home.today.text.isEmpty {
                MutedText(home.today.text).multilineTextAlignment(.center)
            }

            ActivitySquaresView(activity: home.activity, square: isCompact ? 9 : 11, gap: isCompact ? 2 : 3)
        }
    }

    /// Studies another script (kanji, hiragana or katakana) from now on.
    private func changeScript(to script: String) {
        Task {
            await state.attempt("Changing the script") {
                try await state.changeSetting(group: "study", key: "script", value: .string(script))
            }
        }
    }
}

/// "I already know hiragana": marks the whole alphabet as known, once the learner has confirmed it.
private struct KnownAlphabetButton: View {
    @Environment(AppState.self) private var state
    let kana: KanaToConfirm
    @State private var isAsking = false

    var body: some View {
        Button(kana.buttonLabel) { isAsking = true }
            .buttonStyle(.quiet)
            .alert(kana.title, isPresented: $isAsking) {
                Button(kana.confirmLabel) { Task { await markAlphabetAsKnown() } }
                Button("Cancel", role: .cancel) {}
            } message: {
                Text(kana.question)
            }
    }

    private func markAlphabetAsKnown() async {
        await state.attempt("Marking the alphabet as known") {
            _ = try await state.engine.send("kana.mark-known", ["script": .string(kana.script)])
            try await state.reloadAfterProgressChange()
        }
    }
}

/// The session type Start Learning uses ("Smart session", "Handwriting"…), changed from a small
/// menu under the button; the Exercises page changes what each one asks.
private struct ProfileChooser: View {
    @Environment(AppState.self) private var state
    @State private var profiles: [ProfileSummary] = []
    let home: HomeState

    var body: some View {
        Menu {
            ForEach(profiles) { profile in
                Button {
                    Task { await activate(profile) }
                } label: {
                    Text(profile.name)
                    Text(profile.description)
                }
            }
        } label: {
            Text(home.profile.name)
        }
        .menuStyle(.button)
        .buttonStyle(.textAction)
        .fixedSize()
        .task(id: "\(home.profile.id)|\(state.sessionTypesVersion)") {
            let loaded = await state.attempt("Loading the session types") { try await state.engine.send("profiles", as: ProfilesState.self) }
            profiles = loaded?.profiles ?? []
        }
    }

    private func activate(_ profile: ProfileSummary) async {
        await state.attempt("Changing the session type") {
            _ = try await state.engine.send("profile.activate", ["id": .string(profile.id)])
            state.sessionTypesChanged()
        }
    }
}
