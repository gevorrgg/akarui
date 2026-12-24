import SwiftUI

/// What sessions ask and how: the session types, and the settings that apply to every session, in
/// one list. A session type is a short page; its mix, its characters and its exercises each have a
/// page of their own, so that nothing needs a long scroll to find.
struct ExercisesPage: View {
    @Environment(AppState.self) private var state
    @State private var loaded: Loaded<ExercisesState> = .loading

    var body: some View {
        LoadedView(loaded: loaded) { shown in
            #if os(macOS)
            MacExercises(loaded: shown)
            #else
            ExercisesContent(loaded: shown)
            #endif
        }
        .task(id: reloadKey) {
            let reloaded = await Loaded.run { try await ExercisesState.load(from: state.engine) }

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
        let script = state.settings?.study.script ?? ""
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

    static func load(from engine: EngineConnection) async throws -> ExercisesState {
        let profiles = try await engine.send("profiles", as: ProfilesState.self)
        let exercises = try await engine.send("exercises", as: [ExerciseInfo].self)
        let settings = try await engine.send("settings", as: SettingsState.self)
        let active = try await engine.send("profile.get", ["id": .string(profiles.activeProfileId)], as: SessionTypeDetail.self)

        return ExercisesState(profiles: profiles, exercises: exercises, settings: settings, active: active)
    }

    /// The exercises that can be asked with the chosen script, in the engine's order.
    func exercises(in category: String) -> [ExerciseInfo] {
        exercises.filter { exercise in exercise.category == category && exercise.suitsScript }
    }
}

/// The pages a session type opens.
enum SessionTypePage: Hashable {
    case mix(String)
    case characters(String)
    case exercises(String)
}

/// What the Exercises list shows on the right, or opens: a session type, the exercises of one, or a
/// group of the settings every session uses.
enum ExercisesItem: Hashable {
    case sessionType(String)
    case exercises(String)
    case learning(String)

    /// As kept between launches: "type:smart", "exercises:smart", "settings:study".
    var text: String {
        switch self {
        case .sessionType(let id): return "type:\(id)"
        case .exercises(let id): return "exercises:\(id)"
        case .learning(let id): return "settings:\(id)"
        }
    }

    init?(text: String) {
        let parts = text.split(separator: ":", maxSplits: 1).map(String.init)

        guard parts.count == 2 else {
            return nil
        }

        switch parts[0] {
        case "type": self = .sessionType(parts[1])
        case "exercises": self = .exercises(parts[1])
        case "settings": self = .learning(parts[1])
        default: return nil
        }
    }
}

/// One list of everything sessions use, in two groups that say what they apply to: the session types
/// (the checked one is what Start Learning uses) and the settings of every session. On the Mac and
/// iPad the chosen item shows beside the list; on iPhone it opens over it.
private struct ExercisesContent: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    let loaded: ExercisesState
    @SceneStorage("exercises.selection") private var selectionText = ""
    @State private var query = ""
    @State private var values: JSONValue

    init(loaded: ExercisesState) {
        self.loaded = loaded
        _values = State(initialValue: loaded.settings.values)
    }

    private var showsSideBySide: Bool {
        #if os(macOS)
        true
        #else
        sizeClass == .regular
        #endif
    }

    private var learningSections: [SettingsSection] {
        loaded.settings.sections.filter(\.isForLearning)
    }

    /// The chosen item; the session type Start Learning uses when nothing (or nothing that still
    /// exists) was chosen.
    private var selection: ExercisesItem {
        if let item = ExercisesItem(text: selectionText), exists(item) {
            return item
        }

        return .sessionType(loaded.profiles.activeProfileId)
    }

    var body: some View {
        Group {
            if showsSideBySide {
                HStack(spacing: 0) {
                    list
                        .frame(width: 280)

                    Divider()

                    NavigationStack {
                        page(for: selection)
                            .navigationDestination(for: SessionTypePage.self) { page in
                                SessionTypeSubpage(page: page, loaded: loaded)
                            }
                    }
                    .id(selection)
                }
            } else {
                NavigationStack {
                    list
                        .navigationTitle("Exercises")
                        .navigationDestination(for: ExercisesItem.self) { item in
                            page(for: item)
                        }
                        .navigationDestination(for: SessionTypePage.self) { page in
                            SessionTypeSubpage(page: page, loaded: loaded)
                        }
                }
            }
        }
        .onChange(of: loaded.settings.values) { _, newValues in values = newValues }
    }

    // The list

    /// Beside the chosen item the list keeps a selection; over it, a list with a selection (even a
    /// constant one) would take the links' taps for itself and never open them, so it has none.
    @ViewBuilder
    private var choices: some View {
        if showsSideBySide {
            List(selection: Binding<ExercisesItem?>(get: { selection }, set: { item in
                if let item {
                    selectionText = item.text
                }
            })) {
                listContent
            }
        } else {
            List {
                listContent
            }
        }
    }

    @ViewBuilder
    private var listContent: some View {
        if query.trimmingCharacters(in: .whitespaces).isEmpty {
            sessionTypes
            everySession
        } else {
            searchResults
        }
    }

    private var list: some View {
        choices
        #if os(macOS)
        // A column of the page, raised a little from it, in the palette like the rest of the window.
        .listStyle(.sidebar)
        .scrollContentBackground(.hidden)
        .background(akarui.colors.surface)
        #else
        .listStyle(.insetGrouped)
        #endif
        .searchable(text: $query, prompt: "Search exercises and settings")
    }

    private var sessionTypes: some View {
        Section {
            ForEach(loaded.profiles.profiles) { profile in
                row(.sessionType(profile.id)) {
                    SessionTypeRow(profile: profile, isUsed: profile.id == loaded.profiles.activeProfileId)
                }
            }
        } header: {
            Text("Session types")
        } footer: {
            Text("Start Learning uses the checked one. Each keeps its own length, mix and exercises.")
        }
    }

    private var everySession: some View {
        Section {
            ForEach(learningSections) { section in
                row(.learning(section.id)) {
                    Text(section.title)
                }
            }
        } header: {
            Text("Every session")
        } footer: {
            Text("These apply to every session, whichever its type.")
        }
    }

    @ViewBuilder
    private var searchResults: some View {
        let activeId = loaded.profiles.activeProfileId
        let activeName = loaded.profiles.profiles.first { $0.id == activeId }?.name ?? ""
        let exercises = loaded.exercises.filter { exercise in
            exercise.suitsScript && [exercise.name, exercise.trains, exercise.categoryName].contains { $0.localizedStandardContains(query) }
        }
        let settings = learningSections.flatMap { section in
            section.settings.filter { $0.matches(query) }.map { (section: section, setting: $0) }
        }

        if !exercises.isEmpty {
            Section("Exercises in \(activeName)") {
                ForEach(exercises, id: \.id) { exercise in
                    row(.exercises(activeId)) {
                        RowLabel(title: exercise.name, detail: exercise.categoryName)
                    }
                }
            }
        }

        if !settings.isEmpty {
            Section("Every session") {
                ForEach(settings, id: \.setting.id) { found in
                    row(.learning(found.section.id)) {
                        RowLabel(title: found.setting.title, detail: found.section.title)
                    }
                }
            }
        }

        if exercises.isEmpty && settings.isEmpty {
            ContentUnavailableView.search(text: query)
        }
    }

    /// A row that opens its item: chosen in place where the item shows beside the list, a link that
    /// opens it where it shows over the list.
    @ViewBuilder
    private func row<Content: View>(_ item: ExercisesItem, @ViewBuilder content: () -> Content) -> some View {
        if showsSideBySide {
            content().tag(item)
        } else {
            NavigationLink(value: item) { content() }
        }
    }

    // The chosen item

    @ViewBuilder
    private func page(for item: ExercisesItem) -> some View {
        switch item {
        case .sessionType(let id):
            SessionTypeOverview(id: id, loaded: loaded) { newId in
                selectionText = ExercisesItem.sessionType(newId).text
            }
        case .exercises(let id):
            SessionTypeSubpage(page: .exercises(id), loaded: loaded)
        case .learning(let id):
            Form {
                EngineSettingSections(
                    sections: learningSections.filter { $0.id == id },
                    values: values,
                    showsTitles: false,
                    firstFooter: "This applies to every session, whichever its type.",
                    change: changeSetting
                )
            }
            .akaruiForm()
            .navigationTitle(learningSections.first { $0.id == id }?.title ?? "")
        }
    }

    private func exists(_ item: ExercisesItem) -> Bool {
        switch item {
        case .sessionType(let id), .exercises(let id):
            return loaded.profiles.profiles.contains { $0.id == id }
        case .learning(let id):
            return learningSections.contains { $0.id == id }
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
}

/// A session type in the list: its name and what it is for, checked when Start Learning uses it.
private struct SessionTypeRow: View {
    let profile: ProfileSummary
    let isUsed: Bool

    var body: some View {
        HStack(spacing: 10) {
            RowLabel(title: profile.name, detail: profile.description)
                .frame(maxWidth: .infinity, alignment: .leading)

            if isUsed {
                Image(systemName: "checkmark")
                    .fontWeight(.semibold)
                    .foregroundStyle(.tint)
            }
        }
        .accessibilityElement(children: .combine)
        .accessibilityValue(isUsed ? "Used by Start Learning" : "")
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

// The session type page

/// A session type on one short page: its name, whether Start Learning uses it, its length and
/// difficulty, and a row each for its mix, its characters and its exercises.
struct SessionTypeOverview: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    let id: String
    let loaded: ExercisesState
    /// Shows another session type: the copy just made, or the one in use after a delete.
    let show: (String) -> Void
    @State private var isConfirmingDelete = false

    var body: some View {
        WithSessionType(id: id) { editing in
            form(editing)
        }
    }

    private func form(_ editing: SessionTypeEditing) -> some View {
        let sessionType = editing.sessionType
        let choices = editing.detail.choices
        let isUsed = loaded.profiles.activeProfileId == id

        return Form {
            FormSection(title: "", footer: sessionType.description) {
                if isUsed {
                    Label("Start Learning uses this type", systemImage: "checkmark.circle.fill")
                        .foregroundStyle(.secondary)
                } else {
                    Button("Use for Start Learning") { activate(id) }
                }

                CommittedTextField(title: "Name", text: sessionType.name) { name in
                    var changed = sessionType
                    changed.name = name
                    editing.save(changed, "Renaming the session type")
                }
            }

            FormSection(title: "Length and difficulty") {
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
            }

            FormSection(title: "What it asks") {
                NavigationLink(value: SessionTypePage.mix(id)) {
                    LabeledContent {
                        Text(mixSummary(editing))
                    } label: {
                        RowLabel(title: "Mix", detail: "How much of each kind of exercise")
                    }
                }
                .accessibilityIdentifier("sessionType.mix")

                NavigationLink(value: SessionTypePage.characters(id)) {
                    LabeledContent {
                        Text(choices.source.first { $0.value == sessionType.source }?.label ?? "")
                    } label: {
                        RowLabel(title: "Characters", detail: "Which ones, in which order, and what about them")
                    }
                }
                .accessibilityIdentifier("sessionType.characters")

                NavigationLink(value: SessionTypePage.exercises(id)) {
                    LabeledContent {
                        Text(exercisesSummary(sessionType))
                    } label: {
                        RowLabel(title: "Exercises", detail: "Each exercise on or off, and how often it comes")
                    }
                }
                .accessibilityIdentifier("sessionType.exercises")
            }

            FormSection(title: "") {
                Button("Make a Copy") { Task { await copy() } }

                if !editing.detail.isBuiltIn {
                    Button("Delete This Session Type…", role: .destructive) { isConfirmingDelete = true }
                        .confirmationDialog("Delete “\(sessionType.name)”?", isPresented: $isConfirmingDelete) {
                            Button("Delete", role: .destructive) { Task { await delete() } }
                        } message: {
                            Text("Start Learning then uses Smart session. Your progress is not affected.")
                        }
                }
            }
        }
        .akaruiForm()
        .navigationTitle(sessionType.name)
    }

    /// The largest shares, as a learner reads a mix at a glance: "Writing 40% · Reading 30% · …".
    private func mixSummary(_ editing: SessionTypeEditing) -> String {
        let sessionType = editing.sessionType
        let total = max(sessionType.totalShare, 1)
        let largest = editing.detail.categories
            .map { category in (label: category.label, share: sessionType.share(of: category.value)) }
            .filter { $0.share > 0 }
            .sorted { $0.share > $1.share }
        let shown = largest.prefix(2).map { "\($0.label) \(Int((Double($0.share) / Double(total) * 100).rounded()))%" }

        return (shown + (largest.count > 2 ? ["…"] : [])).joined(separator: " · ")
    }

    private func exercisesSummary(_ sessionType: SessionType) -> String {
        let available = loaded.exercises.filter { $0.suitsScript && $0.canBeHeard }
        let used = available.filter { sessionType.isEnabled(exercise: $0.id) }

        return "\(used.count) of \(available.count) on"
    }

    private func activate(_ newId: String) {
        Task {
            await state.attempt("Choosing the session type") {
                _ = try await state.engine.send("profile.activate", ["id": .string(newId)])
                state.sessionTypesChanged()
            }
        }
    }

    private func copy() async {
        await state.attempt("Copying the session type") {
            let copied = try await state.engine.send("profile.copy", ["id": .string(id)], as: CopiedSessionType.self)
            state.sessionTypesChanged()
            show(SessionType(json: copied.profile).id)
        }
    }

    private func delete() async {
        let profiles = await state.attempt("Deleting the session type") {
            try await state.engine.send("profile.delete", ["id": .string(id)], as: ProfilesState.self)
        }

        // Where the type was opened over the list, the list comes back.
        if let profiles {
            state.sessionTypesChanged()
            show(profiles.activeProfileId)
            dismiss()
        }
    }
}

/// The page a session type opens: its mix, its characters, or its exercises.
struct SessionTypeSubpage: View {
    let page: SessionTypePage
    let loaded: ExercisesState

    var body: some View {
        switch page {
        case .mix(let id):
            WithSessionType(id: id) { editing in MixPage(editing: editing) }
        case .characters(let id):
            WithSessionType(id: id) { editing in CharactersPage(editing: editing) }
        case .exercises(let id):
            WithSessionType(id: id) { editing in ExerciseListPage(editing: editing, loaded: loaded) }
        }
    }
}

/// How much of a session each kind of exercise takes.
struct MixPage: View {
    let editing: SessionTypeEditing

    var body: some View {
        let sessionType = editing.sessionType

        Form {
            FormSection(title: "", footer: "The shares are relative: the percentage beside each is how much of a session it takes. A kind at 0 is left out.") {
                ForEach(editing.detail.categories, id: \.value) { category in
                    PercentSlider(
                        title: category.label,
                        detail: category.description,
                        value: sessionType.share(of: category.value),
                        range: 0...100,
                        step: 5,
                        format: { share in describeShare(share, of: category.value) }
                    ) { share in
                        var changed = sessionType
                        changed.setShare(share, of: category.value)
                        editing.save(changed, "Changing the mix")
                    }
                }
            }

            FormSection(title: "") {
                Toggle(isOn: editing.binding(\.adaptsToWeakSkills, while: "Changing the mix")) {
                    RowLabel(title: "Lean toward weak skills", detail: "Moves the mix toward what you forget")
                }
                .akaruiSwitch()
            }
        }
        .akaruiForm()
        .navigationTitle("Mix")
    }

    private func describeShare(_ share: Int, of category: String) -> String {
        let sessionType = editing.sessionType
        let total = sessionType.totalShare - sessionType.share(of: category) + share

        return total > 0 ? "\(Int((Double(share) / Double(total) * 100).rounded()))%" : "0%"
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
