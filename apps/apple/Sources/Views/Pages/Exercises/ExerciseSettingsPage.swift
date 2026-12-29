import SwiftUI

/// Everything that shapes automatic sessions, on one page in the manner of System Settings: which
/// session type Start Learning uses, its length, its kinds and their weights, its exercises, how
/// likes and dislikes count, and the settings of every session.
struct ExerciseSettingsPage: View {
    @Environment(AppState.self) private var state
    let loaded: ExercisesState
    let exercises: [ExerciseInfo]
    /// The engine's setting values, changed here as the engine answers.
    @State private var settingValues: JSONValue

    init(loaded: ExercisesState, exercises: [ExerciseInfo]) {
        self.loaded = loaded
        self.exercises = exercises
        _settingValues = State(initialValue: loaded.settings.values)
    }

    private var activeSessionTypeID: String { loaded.profiles.activeProfileId }

    var body: some View {
        WithSessionType(id: activeSessionTypeID, catalogue: loaded) { editing in
            Form {
                ActiveSessionTypeSection(profiles: loaded.profiles, editing: editing)
                SessionShapeSection(editing: editing, sessionTypeID: activeSessionTypeID)
                CategoriesSection(editing: editing)
                SelectionWeightsSection(editing: editing)
                IndividualExercisesSection(editing: editing, exercises: exercises, sessionTypeID: activeSessionTypeID)
                LikesAndDislikesSection(settingValues: $settingValues)
                EngineSettingSections(
                    sections: loaded.settings.sections.filter(\.isForLearning),
                    values: settingValues,
                    firstFooter: "This applies to every session, whichever its type.",
                    change: changeSetting
                )
            }
            .akaruiForm()
            .toolbarHaze()
        }
        .pageTitle("Exercise Settings")
        .onChange(of: loaded.settings.values) { _, newValues in settingValues = newValues }
    }

    private func changeSetting(_ setting: SettingDescription, to value: JSONValue) {
        Task {
            let newValues = await state.attempt("Changing “\(setting.title)”") {
                try await state.changeSetting(group: setting.group, key: setting.key, value: value)
            }
            if let newValues {
                settingValues = newValues
            }
        }
    }
}

/// Which session type Start Learning uses; renaming (own types only), copying and deleting it.
private struct ActiveSessionTypeSection: View {
    @Environment(AppState.self) private var state
    let profiles: ProfilesState
    let editing: SessionTypeEditing
    @State private var isConfirmingDelete = false

    private var sessionType: SessionType { editing.sessionType }
    private var isOwnSessionType: Bool { !editing.detail.isBuiltIn }

    var body: some View {
        FormSection(title: "Session type", footer: "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own.") {
            Picker("Start Learning uses", selection: Binding(get: { profiles.activeProfileId }, set: activate)) {
                ForEach(profiles.profiles) { profile in
                    Label(profile.name, systemImage: ExerciseSymbol.name(for: profile.id)).tag(profile.id)
                }
            }
            .accessibilityIdentifier("exercises.sessionType")

            if isOwnSessionType {
                CommittedTextField(title: "Name", text: sessionType.name) { name in
                    var changed = sessionType
                    changed.name = name
                    editing.save(changed, "Renaming the session type")
                }
            }

            HStack {
                Button("Make a Copy") { Task { await copyActiveSessionType() } }
                if isOwnSessionType {
                    deleteButton
                }
            }
            .frame(maxWidth: .infinity, alignment: .trailing)
        }
    }

    private var deleteButton: some View {
        Button("Delete…", role: .destructive) { isConfirmingDelete = true }
            .confirmationDialog("Delete “\(sessionType.name)”?", isPresented: $isConfirmingDelete) {
                Button("Delete", role: .destructive) { Task { await deleteActiveSessionType() } }
            } message: {
                Text("Start Learning then uses another session type. Your progress is not affected.")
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

    private func copyActiveSessionType() async {
        await state.attempt("Copying the session type") {
            _ = try await state.engine.send("profile.copy", ["id": .string(profiles.activeProfileId)])
            state.sessionTypesChanged()
        }
    }

    private func deleteActiveSessionType() async {
        await state.attempt("Deleting the session type") {
            _ = try await state.engine.send("profile.delete", ["id": .string(profiles.activeProfileId)])
            state.sessionTypesChanged()
        }
    }
}

/// The length, difficulty and mix of a session, and which characters it takes.
private struct SessionShapeSection: View {
    let editing: SessionTypeEditing
    let sessionTypeID: String

    private var sessionType: SessionType { editing.sessionType }
    private var choices: SessionTypeChoices { editing.detail.choices }

    private var chosenSourceLabel: String {
        choices.source.first { $0.value == sessionType.source }?.label ?? ""
    }

    var body: some View {
        FormSection(title: "Session") {
            Stepper(value: editing.binding(\.questionCount, while: "Changing the length"), in: 5...100, step: 5) {
                LabeledContent("Questions", value: String(sessionType.questionCount))
            }

            NamedPicker(title: "Difficulty", choices: choices.difficulty, value: editing.binding(\.difficulty, while: "Changing the difficulty"))

            PercentSlider(
                title: "Recall from memory",
                detail: "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
                value: sessionType.recallShare,
                recommended: editing.detail.recommended.recallShare,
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

            NavigationLink(value: PageRoute.practice(.characters(sessionTypeID))) {
                LabeledContent {
                    Text(chosenSourceLabel)
                } label: {
                    RowLabel(title: "Characters", detail: "Which ones, in which order, and which skills")
                }
            }
        }
    }
}

/// A switch for each kind of exercise: whether the session type uses it at all.
private struct CategoriesSection: View {
    /// A category turned back on starts with a modest weight, which the learner can then move.
    private static let weightWhenTurnedOn = 15

    let editing: SessionTypeEditing

    private var sessionType: SessionType { editing.sessionType }

    var body: some View {
        FormSection(title: "Categories", footer: "A category that is off never comes up in this session type. You can still practise it from the library.") {
            ForEach(editing.detail.categories, id: \.value) { category in
                Toggle(isOn: isOn(category)) {
                    HStack(spacing: 10) {
                        ExerciseIcon.forCategory(category.value)
                        RowLabel(title: category.label, detail: category.description)
                    }
                }
                .akaruiSwitch()
            }
        }
    }

    private func isOn(_ category: NamedChoice) -> Binding<Bool> {
        Binding(
            get: { sessionType.share(of: category.value) > 0 },
            set: { turnOn in
                var changed = sessionType
                changed.setShare(turnOn ? Self.weightWhenTurnedOn : 0, of: category.value)
                editing.save(changed, turnOn ? "Turning on \(category.label)" : "Turning off \(category.label)")
            }
        )
    }
}

/// A slider for each kind of exercise in use: how much of a session it takes.
private struct SelectionWeightsSection: View {
    let editing: SessionTypeEditing

    private var sessionType: SessionType { editing.sessionType }

    private var categoriesInUse: [NamedChoice] {
        editing.detail.categories.filter { sessionType.share(of: $0.value) > 0 }
    }

    var body: some View {
        FormSection(title: "Selection weights", footer: "How much of a session each category takes. The weights are relative; the percentage is the part of a session.") {
            ForEach(categoriesInUse, id: \.value) { category in
                PercentSlider(
                    title: category.label,
                    detail: "",
                    value: sessionType.share(of: category.value),
                    recommended: editing.detail.recommended.categoryShares[category.value],
                    range: 5...100,
                    step: 5,
                    format: { weight in percentOfSession(weight, of: category.value) }
                ) { weight in
                    var changed = sessionType
                    changed.setShare(weight, of: category.value)
                    editing.save(changed, "Changing the weights")
                }
            }
        }
    }

    /// The part of a session the category would take with this weight, as the slider moves.
    private func percentOfSession(_ weight: Int, of category: String) -> String {
        let totalWeight = sessionType.totalShare - sessionType.share(of: category) + weight
        guard totalWeight > 0 else {
            return "0%"
        }
        return "\(Int((Double(weight) / Double(totalWeight) * 100).rounded()))%"
    }
}

/// How many exercises are on, and the way to the list of them.
private struct IndividualExercisesSection: View {
    let editing: SessionTypeEditing
    let exercises: [ExerciseInfo]
    let sessionTypeID: String

    /// "12 of 30 on", counting only exercises for the studied script that this device can play.
    private var summary: String {
        let usableExercises = exercises.filter { $0.suitsScript && $0.canBeHeard }
        let onCount = usableExercises.filter { editing.sessionType.isEnabled(exercise: $0.id) }.count
        return "\(onCount) of \(usableExercises.count) on"
    }

    var body: some View {
        FormSection(title: "Individual exercises", footer: "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.") {
            NavigationLink(value: PageRoute.practice(.exercises(sessionTypeID))) {
                LabeledContent {
                    Text(summary)
                } label: {
                    RowLabel(title: "Exercises", detail: "Each one on or off, how often it comes, and how many times at least")
                }
            }
        }
    }
}

/// How hearts and thumbs-downs shape the automatic choice of exercises.
private struct LikesAndDislikesSection: View {
    @Environment(AppState.self) private var state
    @Binding var settingValues: JSONValue

    private var likedComeMoreOften: Bool {
        settingValues["exercises"]?["favorsLiked"]?.boolValue ?? true
    }

    /// "less" or "exclude".
    private var dislikedHandling: String {
        settingValues["exercises"]?["dislikedHandling"]?.text ?? "less"
    }

    var body: some View {
        FormSection(title: "Likes and dislikes", footer: "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.") {
            Toggle(isOn: Binding(get: { likedComeMoreOften }, set: { change(["favorsLiked": .bool($0)]) })) {
                RowLabel(title: "Liked exercises come more often", detail: "Exercises with a heart get a higher priority")
            }
            .akaruiSwitch()

            Picker(selection: Binding(get: { dislikedHandling }, set: { change(["dislikedHandling": .string($0)]) })) {
                Text("Come less often").tag("less")
                Text("Never come automatically").tag("exclude")
            } label: {
                RowLabel(title: "Disliked exercises", detail: "Exercises with a thumbs-down")
            }
            .pickerStyle(.menu)
        }
    }

    private func change(_ changes: [String: JSONValue]) {
        Task {
            let result = await state.attempt("Changing how likes and dislikes count") {
                try await state.engine.send("exercises.preferences", changes, as: SettingsValues.self)
            }
            if let result {
                settingValues = result.values
            }
        }
    }
}
