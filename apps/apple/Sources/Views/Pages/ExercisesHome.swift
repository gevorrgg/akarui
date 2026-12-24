import SwiftUI

/// Exercises, the same on the Mac, iPad and iPhone. The page lists what can be started (session types,
/// the JLPT levels, liked exercises, then the library of exercises by kind); every row starts its
/// session at once. The gear opens Exercise Settings as a page of its own, and Back returns here. On
/// the Mac it is one column under the app's own sidebar, never a second one.
struct ExercisesHome: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let loaded: ExercisesState
    @State private var path: [ExercisesRoute] = []
    /// The exercises with their likes, changed here at once and then as the engine says.
    @State private var exercises: [ExerciseInfo]

    init(loaded: ExercisesState) {
        self.loaded = loaded
        _exercises = State(initialValue: loaded.exercises)
    }

    var body: some View {
        PageNavigationStack(path: $path) {
            home
                .pageTitle("Exercises")
                .toolbar {
                    ToolbarItem(placement: .primaryAction) {
                        Button {
                            path.append(.settings)
                        } label: {
                            Label("Exercise Settings", systemImage: "gearshape")
                        }
                        .help("Exercise Settings")
                    }
                }
                .closesOverLearn()
                .navigationDestination(for: ExercisesRoute.self, destination: destination)
        }
        .onChange(of: loaded.exercises) { _, newExercises in exercises = newExercises }
    }

    // Exercises

    private var home: some View {
        Form {
            FormSection(title: "Sessions", footer: "Start Learning uses \(activeName). Change it in Exercise Settings.") {
                ForEach(loaded.profiles.profiles) { profile in
                    LaunchRow(
                        icon: ExerciseIcon.forSessionType(profile.id),
                        title: profile.name,
                        detail: profile.description,
                        badge: profile.id == loaded.profiles.activeProfileId ? "Start Learning" : nil
                    ) {
                        navigator.startSession(focus: SessionFocus(profileId: profile.id))
                    }
                }
            }

            FormSection(title: "JLPT", footer: "Only the kanji of that level, new and known, in the mix of \(activeName).") {
                ForEach([5, 4, 3, 2, 1], id: \.self) { level in
                    LaunchRow(
                        icon: ExerciseIcon(symbol: "\(level).square", color: Self.levelColors[level] ?? .gray),
                        title: "JLPT N\(level)",
                        detail: Self.levelDetails[level] ?? "",
                        badge: nil
                    ) {
                        navigator.startSession(focus: SessionFocus(level: level))
                    }
                }
            }

            let favorites = available.filter { $0.preference == "like" }

            if !favorites.isEmpty {
                FormSection(title: "Favorites", footer: "Liked exercises come up more often in mixed sessions.") {
                    ForEach(favorites, id: \.id) { exercise in
                        ExerciseLaunchRow(exercise: exercise, sessionType: activeSessionType, prefer: prefer)
                    }
                }
            }

            FormSection(title: "Library") {
                ForEach(categories, id: \.value) { category in
                    NavigationLink(value: ExercisesRoute.category(category.value)) {
                        HStack(spacing: 10) {
                            ExerciseIcon.forCategory(category.value)
                            RowLabel(title: category.label, detail: category.description)
                                .frame(maxWidth: .infinity, alignment: .leading)
                            Text("\(exercises(in: category.value).count)")
                                .monospacedDigit()
                                .foregroundStyle(.secondary)
                        }
                    }
                }
            }
        }
        .akaruiForm()
        .toolbarHaze()
    }

    @ViewBuilder
    private func destination(_ route: ExercisesRoute) -> some View {
        switch route {
        case .category(let category):
            ExerciseCategoryPage(
                category: categories.first { $0.value == category } ?? NamedChoice(value: category, label: category, description: DefaultText(wrappedValue: "")),
                exercises: exercises(in: category),
                sessionType: activeSessionType,
                prefer: prefer
            )
        case .settings:
            ExerciseSettingsPage(loaded: loaded, exercises: exercises)
        case .characters(let id):
            WithSessionType(id: id) { editing in CharactersPage(editing: editing) }
        case .exercises(let id):
            WithSessionType(id: id) { editing in ExerciseListPage(editing: editing, loaded: loaded) }
        }
    }

    private static let levelColors: [Int: Color] = [5: .green, 4: .teal, 3: .blue, 2: .indigo, 1: .purple]
    private static let levelDetails: [Int: String] = [
        5: "The first kanji, for everyday basics",
        4: "Kanji of daily life and simple texts",
        3: "Kanji for everyday reading and conversation",
        2: "Kanji of newspapers, work and general writing",
        1: "The full set for advanced reading",
    ]

    // What the page reads

    private var activeName: String {
        loaded.profiles.profiles.first { $0.id == loaded.profiles.activeProfileId }?.name ?? ""
    }

    private var activeSessionType: SessionType {
        SessionType(json: loaded.active.profile)
    }

    /// The exercises of the script studied now.
    private var available: [ExerciseInfo] {
        exercises.filter(\.suitsScript)
    }

    /// The kinds that have exercises for the script studied now, in the engine's order.
    private var categories: [NamedChoice] {
        loaded.active.categories.filter { category in !exercises(in: category.value).isEmpty }
    }

    /// Liked first, then neither, then disliked; otherwise in the engine's order.
    private func exercises(in category: String) -> [ExerciseInfo] {
        let rank = ["like": 0, "dislike": 2]

        return available
            .enumerated()
            .filter { $0.element.category == category }
            .sorted { first, second in
                let firstRank = rank[first.element.preference] ?? 1
                let secondRank = rank[second.element.preference] ?? 1
                return firstRank == secondRank ? first.offset < second.offset : firstRank < secondRank
            }
            .map(\.element)
    }

    /// Likes or dislikes an exercise, or neither: shown at once, put back if the engine refuses.
    private func prefer(_ exercise: ExerciseInfo, _ preference: String) {
        let previous = exercises

        if let index = exercises.firstIndex(where: { $0.id == exercise.id }) {
            exercises[index].preference = preference
        }

        Task {
            let updated = await state.attempt("Saving how you like “\(exercise.name)”") {
                try await state.engine.send("exercise.prefer", ["id": .string(exercise.id), "preference": .string(preference)], as: [ExerciseInfo].self)
            }

            exercises = updated ?? previous
        }
    }
}

/// Where Exercises leads.
enum ExercisesRoute: Hashable {
    case category(String)
    case settings
    case characters(String)
    case exercises(String)
}

// The library

/// One kind of exercise: a row that starts a session of all of them, then each exercise, liked
/// ones first.
private struct ExerciseCategoryPage: View {
    #if os(macOS)
    private static let pressWord = "Click"
    #else
    private static let pressWord = "Tap"
    #endif

    @Environment(Navigator.self) private var navigator
    let category: NamedChoice
    let exercises: [ExerciseInfo]
    let sessionType: SessionType
    let prefer: (ExerciseInfo, String) -> Void

    var body: some View {
        Form {
            FormSection(title: "") {
                LaunchRow(icon: ExerciseIcon.forCategory(category.value), title: "Practice \(category.label)", detail: category.description, badge: nil) {
                    navigator.startSession(focus: SessionFocus(category: category.value))
                }
            }

            FormSection(title: "Exercises", footer: "\(Self.pressWord) an exercise to practise only it. A heart brings it up more often in mixed sessions, a thumbs-down less often.") {
                ForEach(exercises, id: \.id) { exercise in
                    ExerciseLaunchRow(exercise: exercise, sessionType: sessionType, prefer: prefer)
                }
            }
        }
        .akaruiForm()
        .toolbarHaze()
        .pageTitle(category.label)
    }
}

/// A row that starts something when clicked, lit up under the pointer like a list row.
private struct LaunchRow: View {
    let icon: ExerciseIcon
    let title: String
    let detail: String
    let badge: String?
    let start: () -> Void

    var body: some View {
        Button(action: start) {
            HStack(spacing: 10) {
                icon
                RowLabel(title: title, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)

                if let badge {
                    Text(badge)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 2)
                        .background(.quaternary, in: Capsule())
                }

                Image(systemName: "play.fill")
                    .font(.caption)
                    .foregroundStyle(.tertiary)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(HoverRowStyle())
        .accessibilityLabel("Start \(title)")
        .accessibilityHint(detail)
    }
}

/// One exercise: clicked, it starts a session of only it; beside it, the heart and the thumbs-down.
private struct ExerciseLaunchRow: View {
    @Environment(Navigator.self) private var navigator
    let exercise: ExerciseInfo
    let sessionType: SessionType
    let prefer: (ExerciseInfo, String) -> Void

    var body: some View {
        HStack(spacing: 10) {
            Button {
                navigator.startSession(focus: SessionFocus(exerciseId: exercise.id))
            } label: {
                RowLabel(title: exercise.name, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .contentShape(Rectangle())
            }
            .buttonStyle(HoverRowStyle())
            .disabled(!exercise.canBeHeard)
            .accessibilityLabel("Start \(exercise.name)")

            PreferenceButtons(exercise: exercise, prefer: prefer)
        }
    }

    private var detail: String {
        guard exercise.canBeHeard else {
            return "Needs a Japanese voice on this device"
        }

        let isOff = !sessionType.isEnabled(exercise: exercise.id)
        return [exercise.description.isEmpty ? exercise.trains : exercise.description, isOff ? "Off in mixed sessions" : ""]
            .filter { !$0.isEmpty }
            .joined(separator: " · ")
    }
}

/// Like, dislike, or neither: choosing the one already chosen goes back to neither.
private struct PreferenceButtons: View {
    /// A finger needs the larger target Apple asks for; a pointer does not.
    #if os(macOS)
    private static let buttonSize = CGSize(width: 24, height: 22)
    #else
    private static let buttonSize = CGSize(width: 40, height: 44)
    #endif

    let exercise: ExerciseInfo
    let prefer: (ExerciseInfo, String) -> Void

    var body: some View {
        HStack(spacing: 4) {
            button(for: "like", symbol: "heart", color: .pink, label: "Like")
            button(for: "dislike", symbol: "hand.thumbsdown", color: .secondary, label: "Dislike")
        }
        .fixedSize()
    }

    private func button(for preference: String, symbol: String, color: Color, label: String) -> some View {
        let isChosen = exercise.preference == preference

        return Button {
            prefer(exercise, isChosen ? "neutral" : preference)
        } label: {
            Image(systemName: isChosen ? "\(symbol).fill" : symbol)
                .foregroundStyle(isChosen ? AnyShapeStyle(color) : AnyShapeStyle(.tertiary))
                .frame(width: Self.buttonSize.width, height: Self.buttonSize.height)
                .contentShape(Rectangle())
        }
        .buttonStyle(.borderless)
        .help(isChosen ? "\(label)d. Click to undo." : label)
        #if os(iOS)
        .sensoryFeedback(.selection, trigger: isChosen)
        #endif
        .accessibilityLabel("\(label) \(exercise.name)")
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }
}

/// A plain row button that lights up softly under the pointer and when pressed.
private struct HoverRowStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        HoverRow(configuration: configuration)
    }

    private struct HoverRow: View {
        @Environment(\.isEnabled) private var isEnabled
        let configuration: ButtonStyleConfiguration
        @State private var isHovered = false

        var body: some View {
            configuration.label
                .foregroundStyle(isEnabled ? .primary : .secondary)
                .padding(.vertical, 3)
                .padding(.horizontal, 6)
                .background {
                    RoundedRectangle(cornerRadius: 6, style: .continuous)
                        .fill(.primary.opacity(configuration.isPressed ? 0.1 : (isHovered && isEnabled ? 0.05 : 0)))
                }
                .padding(.horizontal, -6)
                .onHover { isHovered = $0 }
                .animation(.easeOut(duration: 0.12), value: isHovered)
        }
    }
}

/// The small coloured square before a row, as in System Settings and the Settings app.
struct ExerciseIcon: View {
    #if os(macOS)
    private static let side: CGFloat = 22
    #else
    private static let side: CGFloat = 29
    #endif

    let symbol: String
    let color: Color

    var body: some View {
        RoundedRectangle(cornerRadius: Self.side * 0.24, style: .continuous)
            .fill(color.gradient)
            .frame(width: Self.side, height: Self.side)
            .overlay {
                Image(systemName: symbol)
                    .font(.system(size: Self.side * 0.55, weight: .medium))
                    .foregroundStyle(.white)
            }
            .accessibilityHidden(true)
    }

    static func forSessionType(_ id: String) -> ExerciseIcon {
        switch id {
        case "smart": ExerciseIcon(symbol: "sparkles", color: .blue)
        case "writer": ExerciseIcon(symbol: "pencil.and.scribble", color: .orange)
        case "reader": ExerciseIcon(symbol: "book", color: .teal)
        case "listener": ExerciseIcon(symbol: "ear", color: .pink)
        case "five-way": ExerciseIcon(symbol: "shuffle", color: .purple)
        case "rescue": ExerciseIcon(symbol: "scope", color: .red)
        default: ExerciseIcon(symbol: "slider.horizontal.3", color: .gray)
        }
    }

    static func forCategory(_ category: String) -> ExerciseIcon {
        switch category {
        case "recognition": ExerciseIcon(symbol: "eye", color: .indigo)
        case "reading": ExerciseIcon(symbol: "character.book.closed", color: .teal)
        case "writing": ExerciseIcon(symbol: "pencil.and.scribble", color: .orange)
        case "listening": ExerciseIcon(symbol: "ear", color: .pink)
        case "vocabulary": ExerciseIcon(symbol: "text.bubble", color: .green)
        case "structure": ExerciseIcon(symbol: "square.grid.2x2", color: .brown)
        case "recall": ExerciseIcon(symbol: "brain.head.profile", color: .purple)
        default: ExerciseIcon(symbol: "circle", color: .gray)
        }
    }
}

// Exercise Settings

/// Everything that shapes automatic sessions, on one page in the manner of System Settings: which
/// session type Start Learning uses, its length, its kinds and their weights, its exercises, how likes
/// and dislikes count, and the settings of every session.
private struct ExerciseSettingsPage: View {
    @Environment(AppState.self) private var state
    let loaded: ExercisesState
    let exercises: [ExerciseInfo]
    @State private var values: JSONValue
    @State private var isConfirmingDelete = false

    init(loaded: ExercisesState, exercises: [ExerciseInfo]) {
        self.loaded = loaded
        self.exercises = exercises
        _values = State(initialValue: loaded.settings.values)
    }

    private var activeId: String { loaded.profiles.activeProfileId }

    var body: some View {
        WithSessionType(id: activeId) { editing in
            form(editing)
        }
        .pageTitle("Exercise Settings")
        .onChange(of: loaded.settings.values) { _, newValues in values = newValues }
    }

    private func form(_ editing: SessionTypeEditing) -> some View {
        let sessionType = editing.sessionType
        let choices = editing.detail.choices

        return Form {
            FormSection(title: "Session type", footer: "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own.") {
                Picker("Start Learning uses", selection: Binding(get: { activeId }, set: activate)) {
                    ForEach(loaded.profiles.profiles) { profile in
                        Text(profile.name).tag(profile.id)
                    }
                }

                if !editing.detail.isBuiltIn {
                    CommittedTextField(title: "Name", text: sessionType.name) { name in
                        var changed = sessionType
                        changed.name = name
                        editing.save(changed, "Renaming the session type")
                    }
                }

                HStack {
                    Button("Make a Copy") { Task { await copy() } }

                    if !editing.detail.isBuiltIn {
                        Button("Delete…", role: .destructive) { isConfirmingDelete = true }
                            .confirmationDialog("Delete “\(sessionType.name)”?", isPresented: $isConfirmingDelete) {
                                Button("Delete", role: .destructive) { Task { await delete() } }
                            } message: {
                                Text("Start Learning then uses another session type. Your progress is not affected.")
                            }
                    }
                }
                .frame(maxWidth: .infinity, alignment: .trailing)
            }

            FormSection(title: "Session") {
                Stepper(value: editing.binding(\.questionCount, while: "Changing the length"), in: 5...100, step: 5) {
                    LabeledContent("Questions", value: String(sessionType.questionCount))
                }

                NamedPicker(title: "Difficulty", choices: choices.difficulty, value: editing.binding(\.difficulty, while: "Changing the difficulty"))

                PercentSlider(
                    title: "Recall from memory",
                    detail: "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
                    value: sessionType.recallShare,
                    range: 0...100,
                    step: 10,
                    format: { "\($0)%" }
                ) { recallShare in
                    var changed = sessionType
                    changed.recallShare = recallShare
                    editing.save(changed, "Changing recall from memory")
                }

                Toggle(isOn: editing.binding(\.adaptsToWeakSkills, while: "Changing the mix")) {
                    RowLabel(title: "Lean toward weak skills", detail: "Moves the mix toward what you forget")
                }
                .akaruiSwitch()

                NavigationLink(value: ExercisesRoute.characters(activeId)) {
                    LabeledContent {
                        Text(choices.source.first { $0.value == sessionType.source }?.label ?? "")
                    } label: {
                        RowLabel(title: "Characters", detail: "Which ones, in which order, and which skills")
                    }
                }
            }

            FormSection(title: "Categories", footer: "A category that is off never comes up in this session type. You can still practise it from the library.") {
                ForEach(editing.detail.categories, id: \.value) { category in
                    Toggle(isOn: Binding(get: { sessionType.share(of: category.value) > 0 }, set: { isOn in
                        var changed = sessionType
                        changed.setShare(isOn ? Self.shareWhenTurnedOn : 0, of: category.value)
                        editing.save(changed, isOn ? "Turning on \(category.label)" : "Turning off \(category.label)")
                    })) {
                        HStack(spacing: 10) {
                            ExerciseIcon.forCategory(category.value)
                            RowLabel(title: category.label, detail: category.description)
                        }
                    }
                    .akaruiSwitch()
                }
            }

            let weighted = editing.detail.categories.filter { sessionType.share(of: $0.value) > 0 }

            FormSection(title: "Selection weights", footer: "How much of a session each category takes. The weights are relative; the percentage is the part of a session.") {
                ForEach(weighted, id: \.value) { category in
                    PercentSlider(
                        title: category.label,
                        detail: "",
                        value: sessionType.share(of: category.value),
                        range: 5...100,
                        step: 5,
                        format: { share in Self.describeShare(share, of: category.value, in: sessionType) }
                    ) { share in
                        var changed = sessionType
                        changed.setShare(share, of: category.value)
                        editing.save(changed, "Changing the weights")
                    }
                }
            }

            FormSection(title: "Individual exercises", footer: "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.") {
                NavigationLink(value: ExercisesRoute.exercises(activeId)) {
                    LabeledContent {
                        Text(exercisesSummary(sessionType))
                    } label: {
                        RowLabel(title: "Exercises", detail: "Each one on or off, how often it comes, and how many times at least")
                    }
                }
            }

            FormSection(title: "Likes and dislikes", footer: "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.") {
                Toggle(isOn: Binding(get: { favorsLiked }, set: { changePreferences(["favorsLiked": .bool($0)]) })) {
                    RowLabel(title: "Liked exercises come more often", detail: "Exercises with a heart get a higher priority")
                }
                .akaruiSwitch()

                Picker(selection: Binding(get: { dislikedHandling }, set: { changePreferences(["dislikedHandling": .string($0)]) })) {
                    Text("Come less often").tag("less")
                    Text("Never come automatically").tag("exclude")
                } label: {
                    RowLabel(title: "Disliked exercises", detail: "Exercises with a thumbs-down")
                }
                .pickerStyle(.menu)
            }

            EngineSettingSections(
                sections: loaded.settings.sections.filter(\.isForLearning),
                values: values,
                firstFooter: "This applies to every session, whichever its type.",
                change: changeSetting
            )
        }
        .akaruiForm()
        .toolbarHaze()
    }

    /// A category turned back on starts with a modest weight, which the learner can then move.
    private static let shareWhenTurnedOn = 15

    private static func describeShare(_ share: Int, of category: String, in sessionType: SessionType) -> String {
        let total = sessionType.totalShare - sessionType.share(of: category) + share
        return total > 0 ? "\(Int((Double(share) / Double(total) * 100).rounded()))%" : "0%"
    }

    private func exercisesSummary(_ sessionType: SessionType) -> String {
        let usable = exercises.filter { $0.suitsScript && $0.canBeHeard }
        return "\(usable.filter { sessionType.isEnabled(exercise: $0.id) }.count) of \(usable.count) on"
    }

    private var favorsLiked: Bool {
        values["exercises"]?["favorsLiked"]?.boolValue ?? true
    }

    private var dislikedHandling: String {
        values["exercises"]?["dislikedHandling"]?.text ?? "less"
    }

    private func changePreferences(_ changes: [String: JSONValue]) {
        Task {
            let result = await state.attempt("Changing how likes and dislikes count") {
                try await state.engine.send("exercises.preferences", changes, as: SettingsValues.self)
            }

            if let result {
                values = result.values
            }
        }
    }

    private func changeSetting(_ setting: SettingDescription, to value: JSONValue) {
        Task {
            let newValues = await state.attempt("Changing “\(setting.title)”") {
                try await state.changeSetting(group: setting.group, key: setting.key, value: value)
            }

            if let newValues {
                values = newValues
            }
        }
    }

    private func activate(_ id: String) {
        Task {
            await state.attempt("Choosing the session type") {
                _ = try await state.engine.send("profile.activate", ["id": .string(id)])
                state.sessionTypesChanged()
            }
        }
    }

    private func copy() async {
        await state.attempt("Copying the session type") {
            _ = try await state.engine.send("profile.copy", ["id": .string(activeId)])
            state.sessionTypesChanged()
        }
    }

    private func delete() async {
        await state.attempt("Deleting the session type") {
            _ = try await state.engine.send("profile.delete", ["id": .string(activeId)])
            state.sessionTypesChanged()
        }
    }
}
