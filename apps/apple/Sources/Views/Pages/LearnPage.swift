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
                    Page { mainAction.frame(maxWidth: .infinity).padding(.top, 24) }
                } secondary: {
                    Page { practice.frame(maxWidth: .infinity).padding(.top, 48) }
                }
            } else {
                Page {
                    VStack(spacing: 24) {
                        mainAction
                        practice
                    }
                    .frame(maxWidth: .infinity)
                    .padding(.top, 24)
                }
            }
        }
    }

    /// The script, the next character and Start Learning.
    private var mainAction: some View {
        VStack(spacing: 24) {
            if home.scripts.count > 1 {
                SegmentedChoice(choices: home.scripts, chosenValue: home.script) { script in
                    Task { await state.attempt("Changing the script") { try await state.changeSetting(group: "study", key: "script", value: .string(script)) } }
                }
                .fixedSize()
            }

            VStack(spacing: 12) {
                if !home.nextSymbol.isEmpty {
                    JapaneseText(home.nextSymbol, size: 88, color: akarui.colors.ink.opacity(0.85))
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
            }
            .padding(.vertical, 24)
        }
    }

    /// What was done today and in the last months.
    private var practice: some View {
        VStack(spacing: 24) {
            if !home.today.text.isEmpty {
                MutedText(home.today.text).multilineTextAlignment(.center)
            }

            ActivitySquaresView(activity: home.activity)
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
