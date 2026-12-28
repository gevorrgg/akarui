import SwiftUI

/// What can be practised, the same on the Mac, iPad and iPhone: a list of sessions and exercises, each
/// started with a tap or a click, and beside the title a gear that opens every setting of automatic
/// sessions (see ExercisesHome).
struct ExercisesPage: View {
    @Environment(AppState.self) private var state
    @State private var loaded: Loaded<ExercisesState> = .loading
    @State private var lastLoad = PageFreshness()

    var body: some View {
        LoadedView(loaded: loaded) { shown in
            ExercisesHome(loaded: shown)
        }
        .task(id: reloadKey) {
            let requested = reloadKey
            guard !lastLoad.contains(requested) else { return }
            let reloaded = await Loaded.run { try await ExercisesState.load(from: state.engine, settings: state.settingsPage) }
            guard !Task.isCancelled, requested == reloadKey else { return }
            if reloaded.value != nil { lastLoad.confirm(requested) }

            // A failed reload keeps the page as it was, and says so.
            if case .failed(let reason) = reloaded, loaded.value != nil {
                state.report(EngineError(code: "load", message: reason), while: "Loading the exercises")
                return
            }

            loaded = reloaded
        }
    }

    /// Reloads when progress, settings (the script decides which exercises exist) or session types change.
    private var reloadKey: String {
        let script = state.settings.map { String(describing: $0.study) } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(script)"
    }
}

/// Everything the page shows, read from the engine in one go.
struct ExercisesState: Sendable {
    let profiles: ProfilesState
    let exercises: [ExerciseInfo]
    let settings: SettingsState
    /// The session type Start Learning uses, with the names of the kinds of exercise.
    let active: SessionTypeDetail

    static func load(from engine: EngineConnection, settings: SettingsState? = nil) async throws -> ExercisesState {
        let profiles = try await engine.send("profiles", as: ProfilesState.self)
        let exercises = try await engine.send("exercises", as: [ExerciseInfo].self)
        let presentation: SettingsState
        if let settings { presentation = settings }
        else { presentation = try await engine.send("settings", as: SettingsState.self) }
        let active = try await engine.send("profile.get", ["id": .string(profiles.activeProfileId)], as: SessionTypeDetail.self)

        return ExercisesState(profiles: profiles, exercises: exercises, settings: presentation, active: active)
    }

    /// The exercises that can be asked with the chosen script, in the engine's order.
    func exercises(in category: String) -> [ExerciseInfo] {
        exercises.filter { exercise in exercise.category == category && exercise.suitsScript }
    }
}

// Loading and saving a session type

/// One session type as the pages edit it: what the engine said about it, the type as it now is, and
/// saving a change. Every change is saved at once; the engine refuses anything a session could not
/// follow, and the page then shows what is really saved.
struct SessionTypeEditing: Sendable {
    let detail: SessionTypeDetail
    let sessionType: SessionType
    let save: @MainActor @Sendable (SessionType, String) -> Void

    @MainActor
    func binding<Value>(_ keyPath: WritableKeyPath<SessionType, Value> & Sendable, while action: String) -> Binding<Value> {
        Binding {
            sessionType[keyPath: keyPath]
        } set: { newValue in
            var changed = sessionType
            changed[keyPath: keyPath] = newValue
            save(changed, action)
        }
    }
}

/// Reads a session type from the engine, again whenever any session type changes, and gives its
/// content the means to change it.
struct WithSessionType<Content: View>: View {
    @Environment(AppState.self) private var state
    let id: String
    @ViewBuilder let content: (SessionTypeEditing) -> Content
    @State private var detail: Loaded<SessionTypeDetail> = .loading
    @State private var sessionType: SessionType?

    var body: some View {
        LoadedView(loaded: detail) { detail in
            content(SessionTypeEditing(detail: detail, sessionType: sessionType ?? SessionType(json: detail.profile), save: save))
        }
        .task(id: "\(id)|\(state.sessionTypesVersion)") {
            let reloaded = await Loaded.run {
                try await state.engine.send("profile.get", ["id": .string(id)], as: SessionTypeDetail.self)
            }

            if case .ready(let newDetail) = reloaded {
                sessionType = SessionType(json: newDetail.profile)
            }

            detail = reloaded
        }
    }

    private func save(_ changed: SessionType, while action: String) {
        let previous = sessionType
        sessionType = changed

        Task {
            let saved = await state.attempt(action) {
                try await state.engine.send("profile.save", ["profile": changed.asJSON], as: SavedSessionType.self)
            }

            if let saved {
                sessionType = SessionType(json: saved.profile)
                state.sessionTypesChanged()
            } else {
                sessionType = previous
            }
        }
    }
}

/// Which characters a session takes, in which order, and what is practised about them.
struct CharactersPage: View {
    let editing: SessionTypeEditing

    var body: some View {
        let sessionType = editing.sessionType
        let choices = editing.detail.choices

        Form {
            FormSection(title: "") {
                NamedPicker(title: "Take them from", choices: choices.source, value: editing.binding(\.source, while: "Changing where characters come from"))

                if sessionType.source == "custom" {
                    CommittedTextField(title: "Kanji", prompt: "Type or paste kanji", text: sessionType.customSymbols) { symbols in
                        var changed = sessionType
                        changed.customSymbols = symbols
                        editing.save(changed, "Changing your list of kanji")
                    }
                }

                NamedPicker(title: "Order of new ones", choices: choices.order, value: editing.binding(\.order, while: "Changing the order"))

                Stepper(value: editing.binding(\.maximumStrokes, while: "Changing the most strokes"), in: 0...24) {
                    LabeledContent("Most strokes", value: sessionType.maximumStrokes == 0 ? "No limit" : String(sessionType.maximumStrokes))
                }

                Toggle("Skip mastered ones", isOn: editing.binding(\.skipsMastered, while: "Changing which characters come"))
                    .akaruiSwitch()
            }

            FormSection(title: "Skills", footer: "What is practised about each character. At least one stays on.") {
                ChipChoices(
                    choices: editing.detail.skills.map { Choice(value: .string($0.value), label: $0.label) },
                    chosen: sessionType.enabledSkills.map(JSONValue.string),
                    mustKeepOne: true
                ) { chosen in
                    var changed = sessionType
                    changed.enabledSkills = chosen.map(\.text)
                    editing.save(changed, "Changing the skills")
                }
            }
        }
        .akaruiForm()
        .navigationTitle("Characters")
    }
}

/// Every exercise of the session type, by kind: a switch each, and its few options behind a button
/// beside it, so that the list is one line per exercise.
struct ExerciseListPage: View {
    let editing: SessionTypeEditing
    let loaded: ExercisesState

    var body: some View {
        Form {
            ForEach(editing.detail.categories, id: \.value) { category in
                let exercises = loaded.exercises(in: category.value)

                if !exercises.isEmpty {
                    let isLeftOut = editing.sessionType.share(of: category.value) == 0

                    FormSection(title: category.label, footer: isLeftOut ? "\(category.label) is at 0 in the mix, so these are not asked." : "") {
                        ForEach(exercises, id: \.id) { exercise in
                            ExerciseRow(exercise: exercise, editing: editing)
                        }
                    }
                }
            }
        }
        .akaruiForm()
        .navigationTitle("Exercises")
    }
}

/// One exercise: whether this session type uses it, and, behind a button, how often and how many
/// times at least. What differs from the usual shows under its name.
private struct ExerciseRow: View {
    let exercise: ExerciseInfo
    let editing: SessionTypeEditing
    @State private var isShowingOptions = false

    private var sessionType: SessionType { editing.sessionType }
    private var isOn: Bool { sessionType.isEnabled(exercise: exercise.id) && exercise.canBeHeard }

    var body: some View {
        // Name and description on the left, the controls always beside them on the right, also
        // when the description is long: one line of controls per exercise.
        HStack(alignment: .center, spacing: 12) {
            RowLabel(title: exercise.name, detail: detail)
                .frame(maxWidth: .infinity, alignment: .leading)

            HStack(spacing: 12) {
                if isOn {
                    Button {
                        isShowingOptions = true
                    } label: {
                        Image(systemName: "slider.horizontal.3")
                    }
                    .buttonStyle(.borderless)
                    .help("How often")
                    .accessibilityLabel("Options: \(exercise.name)")
                    .popover(isPresented: $isShowingOptions) {
                        ExerciseOptions(exercise: exercise, editing: editing)
                            .presentationCompactAdaptation(.popover)
                    }
                }

                Toggle(exercise.name, isOn: Binding(get: { isOn }, set: setOn))
                    .labelsHidden()
                    .akaruiSwitch()
                    .disabled(!exercise.canBeHeard)
            }
            .fixedSize()
        }
    }

    /// What it trains, or why it cannot be used, and its options where they are not the usual ones.
    private var detail: String {
        guard exercise.canBeHeard else {
            return "Needs a Japanese voice on this device"
        }

        var parts = [exercise.trains]

        if isOn {
            let frequency = sessionType.frequency(of: exercise.id)

            if frequency != "normal", let label = editing.detail.choices.frequency.first(where: { $0.value == frequency })?.label {
                parts.append(label)
            }

            let count = sessionType.exactCount(of: exercise.id)

            if count > 0 {
                parts.append("always \(count)×")
            }
        }

        return parts.filter { !$0.isEmpty }.joined(separator: " · ")
    }

    private func setOn(_ isOn: Bool) {
        var changed = sessionType
        changed.setEnabled(isOn, exercise: exercise.id)
        editing.save(changed, isOn ? "Turning on “\(exercise.name)”" : "Turning off “\(exercise.name)”")
    }
}

/// How often an exercise comes, and how many times a session includes it at least.
private struct ExerciseOptions: View {
    let exercise: ExerciseInfo
    let editing: SessionTypeEditing

    var body: some View {
        let sessionType = editing.sessionType
        let count = sessionType.exactCount(of: exercise.id)

        Form {
            Section {
                NamedPicker(title: "How often", choices: editing.detail.choices.frequency, value: Binding(get: { sessionType.frequency(of: exercise.id) }, set: { frequency in
                    var changed = sessionType
                    changed.setFrequency(frequency, of: exercise.id)
                    editing.save(changed, "Changing how often “\(exercise.name)” comes")
                }))

                Stepper(value: Binding(get: { count }, set: { newCount in
                    var changed = sessionType
                    changed.setExactCount(newCount, of: exercise.id)
                    editing.save(changed, "Changing how often “\(exercise.name)” comes")
                }), in: 0...50) {
                    LabeledContent("Always include", value: count == 0 ? "No" : "\(count) times")
                }
            } header: {
                Text(exercise.name)
            } footer: {
                Text("Every session asks it at least that many times, whatever the mix.")
            }
        }
        .formStyle(.grouped)
        .frame(minWidth: 320, minHeight: 200)
    }
}

/// A pop-up menu of labelled engine choices.
struct NamedPicker: View {
    let title: String
    let choices: [NamedChoice]
    @Binding var value: String

    var body: some View {
        Picker(title, selection: $value) {
            ForEach(choices, id: \.value) { choice in
                Text(choice.label).tag(choice.value)
            }
        }
        .pickerStyle(.menu)
    }
}

/// A slider that saves when it is let go, with its value beside it.
struct PercentSlider: View {
    let title: String
    let detail: String
    let value: Int
    let recommended: Int?
    let range: ClosedRange<Int>
    let step: Int
    let format: (Int) -> String
    let commit: (Int) -> Void
    @State private var shownValue: Double?

    var body: some View {
        let current = Int((shownValue ?? Double(value)).rounded())

        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline, spacing: 12) {
                RowLabel(title: title, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)
                Text(format(current))
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
                    .fixedSize()
            }

            Slider(
                value: Binding(get: { shownValue ?? Double(value) }, set: { shownValue = $0 }),
                in: Double(range.lowerBound)...Double(range.upperBound),
                step: Double(step)
            ) { isEditing in
                if !isEditing, let shownValue {
                    commit(Int(shownValue.rounded()))
                    self.shownValue = nil
                }
            }
            .accessibilityLabel(title)
            .accessibilityValue(format(current))

            if let recommended {
                // The reference is a share of the original mix, not of the edited total.
                RecommendedValue(value: "\(recommended)%") {
                    shownValue = nil
                    commit(recommended)
                }
            }
        }
    }
}

/// A text field that saves when the learner presses Return or leaves it, not on every key.
struct CommittedTextField: View {
    let title: String
    var prompt = ""
    let text: String
    let commit: (String) -> Void
    @State private var draft: String?
    @FocusState private var isFocused: Bool

    var body: some View {
        LabeledContent(title) {
            TextField(title, text: Binding(get: { draft ?? text }, set: { draft = $0 }), prompt: prompt.isEmpty ? nil : Text(prompt))
                .labelsHidden()
                .multilineTextAlignment(.trailing)
                .focused($isFocused)
                .submitLabel(.done)
                .onSubmit(finish)
                .onChange(of: isFocused) { _, isFocused in
                    if !isFocused {
                        finish()
                    }
                }
        }
    }

    private func finish() {
        guard let draft, draft != text else {
            draft = nil
            return
        }

        let trimmed = draft.trimmingCharacters(in: .whitespacesAndNewlines)
        self.draft = nil

        if !trimmed.isEmpty {
            commit(trimmed)
        }
    }
}
