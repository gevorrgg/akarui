import SwiftUI

/// The Exercises page, the same on the Mac, iPad and iPhone. It lists what can be started — session
/// types, the JLPT levels, difficult cards, liked exercises, then the library of exercises by kind — and every row
/// starts its session at once. The gear opens Exercise Settings as a page of its own; Back returns
/// here. On the Mac it is one column beside the app's own sidebar, never a second sidebar.
struct ExercisesHome: View {
    @Environment(AppState.self) private var state
    let loaded: ExercisesState
    @State private var openedPages: [ExercisesRoute] = []
    /// The exercises with their likes: changed here at once, then as the engine says.
    @State private var exercises: [ExerciseInfo]

    init(loaded: ExercisesState) {
        self.loaded = loaded
        _exercises = State(initialValue: loaded.exercises)
    }

    var body: some View {
        PageNavigationStack(path: $openedPages) {
            startList
                .pageTitle("Exercises")
                .toolbar {
                    ToolbarItem(placement: .primaryAction) {
                        ExerciseSettingsButton { openedPages.append(.settings) }
                    }
                }
                .closesOverLearn()
                .navigationDestination(for: ExercisesRoute.self, destination: page(for:))
        }
        .onChange(of: loaded.exercises) { _, newExercises in exercises = newExercises }
    }

    private var startList: some View {
        Form {
            SessionTypesSection(profiles: loaded.profiles)
            JLPTLevelsSection(activeSessionTypeName: activeSessionTypeName)
            DifficultCardsSection(repeats: loaded.repeats)
            FavoritesSection(favorites: likedExercises, sessionType: activeSessionType, prefer: prefer)
            LibrarySection(categories: categoriesWithExercises, exerciseCount: { exercises(in: $0).count })
        }
        .akaruiForm()
        .toolbarHaze()
    }

    @ViewBuilder
    private func page(for route: ExercisesRoute) -> some View {
        switch route {
        case .category(let category):
            ExerciseCategoryPage(
                category: categoriesWithExercises.first { $0.value == category }
                    ?? NamedChoice(value: category, label: category, description: DefaultText(wrappedValue: "")),
                exercises: exercises(in: category),
                sessionType: activeSessionType,
                prefer: prefer
            )
        case .difficultCards:
            DifficultCardsPage(repeats: loaded.repeats)
        case .settings:
            ExerciseSettingsPage(loaded: loaded, exercises: exercises)
        case .characters(let id):
            WithSessionType(id: id) { editing in CharactersPage(editing: editing) }
        case .exercises(let id):
            WithSessionType(id: id) { editing in ExerciseListPage(editing: editing, loaded: loaded) }
        }
    }

    // MARK: - What the page reads

    private var activeSessionTypeName: String {
        loaded.profiles.profiles.first { $0.id == loaded.profiles.activeProfileId }?.name ?? ""
    }

    private var activeSessionType: SessionType {
        SessionType(json: loaded.active.profile)
    }

    /// The exercises for the script studied now.
    private var exercisesForScript: [ExerciseInfo] {
        exercises.filter(\.suitsScript)
    }

    private var likedExercises: [ExerciseInfo] {
        exercisesForScript.filter { $0.preference == "like" }
    }

    /// The kinds that have exercises for the script studied now, in the engine's order.
    private var categoriesWithExercises: [NamedChoice] {
        loaded.active.categories.filter { category in !exercises(in: category.value).isEmpty }
    }

    /// The exercises of one kind: liked first, then neither, then disliked; otherwise in the
    /// engine's order.
    private func exercises(in category: String) -> [ExerciseInfo] {
        func rank(_ exercise: ExerciseInfo) -> Int {
            switch exercise.preference {
            case "like": 0
            case "dislike": 2
            default: 1
            }
        }

        return exercisesForScript
            .enumerated()
            .filter { $0.element.category == category }
            .sorted { first, second in
                let firstRank = rank(first.element)
                let secondRank = rank(second.element)
                return firstRank == secondRank ? first.offset < second.offset : firstRank < secondRank
            }
            .map(\.element)
    }

    /// Likes or dislikes an exercise, or neither: shown at once, and put back if the engine refuses.
    private func prefer(_ exercise: ExerciseInfo, _ preference: String) {
        let exercisesBefore = exercises
        if let index = exercises.firstIndex(where: { $0.id == exercise.id }) {
            exercises[index].preference = preference
        }

        Task {
            let updated = await state.attempt("Saving how you like “\(exercise.name)”") {
                try await state.engine.send("exercise.prefer", ["id": .string(exercise.id), "preference": .string(preference)], as: [ExerciseInfo].self)
            }
            exercises = updated ?? exercisesBefore
        }
    }
}

/// The pages Exercises can open.
enum ExercisesRoute: Hashable {
    /// One kind of exercise, such as reading or writing.
    case category(String)
    /// The cards repeated more often, and those often missed.
    case difficultCards
    case settings
    /// Which characters a session type takes, by the session type's id.
    case characters(String)
    /// Every exercise of a session type, by the session type's id.
    case exercises(String)
}

private struct ExerciseSettingsButton: View {
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Label("Exercise Settings", systemImage: "gearshape")
        }
        .help("Exercise Settings")
    }
}

/// Every session type, each starting a session of its own. Start Learning uses the active one.
private struct SessionTypesSection: View {
    @Environment(Navigator.self) private var navigator
    let profiles: ProfilesState

    private var activeName: String {
        profiles.profiles.first { $0.id == profiles.activeProfileId }?.name ?? ""
    }

    var body: some View {
        FormSection(title: "Sessions", footer: "Start Learning uses \(activeName). Change it in Exercise Settings.") {
            ForEach(profiles.profiles) { profile in
                LaunchRow(
                    icon: ExerciseIcon.forSessionType(profile.id),
                    title: profile.name,
                    detail: profile.description,
                    badge: profile.id == profiles.activeProfileId ? "Start Learning" : nil
                ) {
                    navigator.startSession(focus: SessionFocus(profileId: profile.id))
                }
            }
        }
    }
}

/// A session of only one JLPT level's kanji, for each level.
private struct JLPTLevelsSection: View {
    private static let levels = [5, 4, 3, 2, 1]
    private static let colors: [Int: Color] = [5: .green, 4: .teal, 3: .blue, 2: .indigo, 1: .purple]
    private static let descriptions: [Int: String] = [
        5: "The first kanji, for everyday basics",
        4: "Kanji of daily life and simple texts",
        3: "Kanji for everyday reading and conversation",
        2: "Kanji of newspapers, work and general writing",
        1: "The full set for advanced reading",
    ]

    @Environment(Navigator.self) private var navigator
    let activeSessionTypeName: String

    var body: some View {
        FormSection(title: "JLPT", footer: "Only the kanji of that level, new and known, in the mix of \(activeSessionTypeName).") {
            ForEach(Self.levels, id: \.self) { level in
                LaunchRow(
                    icon: ExerciseIcon(symbol: "\(level).square", color: Self.colors[level] ?? .gray),
                    title: "JLPT N\(level)",
                    detail: Self.descriptions[level] ?? "",
                    badge: nil
                ) {
                    navigator.startSession(focus: SessionFocus(level: level))
                }
            }
        }
    }
}

/// The exercises the learner liked, when there are any.
private struct FavoritesSection: View {
    let favorites: [ExerciseInfo]
    let sessionType: SessionType
    let prefer: (ExerciseInfo, String) -> Void

    var body: some View {
        if !favorites.isEmpty {
            FormSection(title: "Favorites", footer: "Liked exercises come up more often in mixed sessions.") {
                ForEach(favorites, id: \.id) { exercise in
                    ExerciseLaunchRow(exercise: exercise, sessionType: sessionType, prefer: prefer)
                }
            }
        }
    }
}

/// Every kind of exercise, each opening a page of its exercises.
private struct LibrarySection: View {
    let categories: [NamedChoice]
    let exerciseCount: (String) -> Int

    var body: some View {
        FormSection(title: "Library") {
            ForEach(categories, id: \.value) { category in
                NavigationLink(value: ExercisesRoute.category(category.value)) {
                    HStack(spacing: 10) {
                        ExerciseIcon.forCategory(category.value)
                        RowLabel(title: category.label, detail: category.description)
                            .frame(maxWidth: .infinity, alignment: .leading)
                        Text("\(exerciseCount(category.value))")
                            .monospacedDigit()
                            .foregroundStyle(.secondary)
                    }
                }
            }
        }
    }
}
