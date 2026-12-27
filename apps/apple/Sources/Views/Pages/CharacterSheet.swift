import SwiftUI

/// Everything about one character, from the cards, the progress page or a summary.
struct CharacterSheet: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.dismiss) private var dismiss
    let symbol: String
    /// Beside the cards rather than over everything: no fixed window size of its own.
    var isInInspector = false
    /// A page pushed onto the page it was opened from, with Back instead of Close.
    var isPage = false
    @State private var detail: CharacterDetail?

    var body: some View {
        Group {
            if isPage {
                content
                    .softWindowTop()
                    .navigationTitle(symbol)
                    // Replacing the native back button disables iOS edge-swipe navigation.
                    #if os(macOS)
                    .navigationBarBackButtonHidden(true)
                    .toolbar {
                        ToolbarItem(placement: .navigation) {
                            Button {
                                dismiss()
                            } label: {
                                Label("Back", systemImage: "chevron.left")
                            }
                            .keyboardShortcut("[", modifiers: .command)
                            .help("Back (⌘[)")
                        }
                    }
                    #endif
            } else {
                NavigationStack {
                    content
                        .toolbar {
                            ToolbarItem(placement: .cancellationAction) {
                                CloseButton { dismiss() }
                            }
                        }
                }
                #if os(macOS)
                .frame(minWidth: isInInspector ? nil : 520, idealWidth: isInInspector ? nil : 620, minHeight: isInInspector ? nil : 640)
                #endif
            }
        }
        .environment(\.akarui, akarui)
        .task(id: symbol) {
            detail = await state.attempt("Opening \(symbol)") { try await state.engine.send("character", ["symbol": .string(symbol)], as: CharacterDetail.self) }
        }
    }

    private var content: some View {
        Group {
            if let detail {
                CharacterDetailContent(detail: detail, studiesFromToolbar: isPage) { changed in self.detail = changed }
            } else {
                CenteredMessage(text: "Getting ready…")
            }
        }
        .background(akarui.colors.page)
    }
}

private struct CharacterDetailContent: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let detail: CharacterDetail
    /// On a page of its own the button sits in the window's toolbar, as a Mac app puts its main action.
    var studiesFromToolbar = false
    let changed: (CharacterDetail) -> Void

    var body: some View {
        Page {
            if !studiesFromToolbar {
                HStack {
                    Spacer()
                    Button("Study it now", action: study)
                        .buttonStyle(.primary)
                }
            }

            CharacterCard(card: cardWithoutWords, speak: speakIfPossible)

            if let mastery = detail.mastery {
                MasteryStarsWithDescription(mastery: mastery)
            }

            if detail.card.isKanji {
                StrokeOrderView(strokes: detail.strokes).frame(maxWidth: .infinity)
            }

            ReadingChoices(title: "On'yomi to show", kind: "on", detail: detail, choices: detail.onReadingChoices, changed: changed)
            ReadingChoices(title: "Kun'yomi to show", kind: "kun", detail: detail, choices: detail.kunReadingChoices, changed: changed)

            if detail.isIntroduced {
                RepeatSwitch(detail: detail, changed: changed)
            }

            if !detail.words.isEmpty {
                Heading("Words")

                ForEach(detail.words, id: \.self) { word in
                    WordRow(word: word, speak: speakIfPossible)
                }
            }

            Heading("Practise writing")
            PracticePad(symbol: detail.card.symbol).frame(maxWidth: .infinity)

            if !detail.skills.isEmpty {
                Heading("Memory")

                ForEach(detail.skills, id: \.skill) { skill in
                    HStack {
                        Text(skill.name).foregroundStyle(akarui.colors.ink)
                        Spacer()
                        MutedText("\(Int(skill.strength * 100))% · \(skill.nextReview)", size: 13)
                    }
                }
            }

            NoteField(detail: detail)
        }
        .toolbar {
            if studiesFromToolbar {
                ToolbarItem(placement: .primaryAction) {
                    StudyNowButton(action: study)
                }
            }
        }
    }

    private func study() {
        navigator.startSession(onlySymbols: [detail.card.symbol])
    }

    /// The words are listed further down, with more room.
    private var cardWithoutWords: CardPresentation {
        var card = detail.card
        card.words = []
        return card
    }

    private var speakIfPossible: ((String) -> Void)? { state.speakIfAvailable }
}

/// "Repeat more often", for a character that has been met: only those are repeated at all.
private struct RepeatSwitch: View {
    @Environment(AppState.self) private var state
    let detail: CharacterDetail
    let changed: (CharacterDetail) -> Void

    var body: some View {
        Toggle(isOn: Binding(get: { detail.isRepeatedOften }, set: repeatMoreOften)) {
            RowLabel(title: "Repeat more often", detail: "For a difficult card: it comes back about twice as often")
                .frame(maxWidth: .infinity, alignment: .leading)
        }
        .akaruiSwitch()
    }

    private func repeatMoreOften(_ isRepeated: Bool) {
        let request: [String: JSONValue] = ["symbol": .string(detail.card.symbol), "isRepeated": .bool(isRepeated)]

        Task {
            let changedDetail = await state.attempt("Changing how often it is repeated") {
                let changedDetail = try await state.engine.send("character.repeat-often", request, as: CharacterDetail.self)
                try await state.reloadAfterProgressChange()
                return changedDetail
            }

            if let changedDetail {
                changed(changedDetail)
            }
        }
    }
}

/// The strokes drawn one after another, with their numbers; played again on request.
struct StrokeOrderView: View {
    @Environment(\.akarui) private var akarui
    let strokes: StrokePresentation
    var size: CGFloat = 180
    @State private var animation = StrokeOrderAnimation()
    @State private var paths: StrokePaths

    init(strokes: StrokePresentation, size: CGFloat = 180) {
        self.strokes = strokes
        self.size = size
        _paths = State(initialValue: StrokePaths(strokes.paths))
    }

    var body: some View {
        VStack(spacing: 4) {
            StrokeCanvas(paths: paths, scene: scene, size: size)
            Button("Stroke order") { animation.play(paths, animates: akarui.usesAnimations) }
                .buttonStyle(.textAction)
        }
        .onAppear { animation.play(paths, animates: akarui.usesAnimations) }
        .onDisappear { animation.stop() }
    }

    private var scene: StrokeScene {
        let modelStrokes = animation.progress.enumerated().map { index, share in
            ModelStroke(index: index, color: akarui.colors.ink, progress: share)
        }

        let numbers = strokes.numberPositions.enumerated().map { index, position in
            StrokeNumber(position: position, label: String(index + 1))
        }

        return StrokeScene(strokes: modelStrokes, numbers: numbers, numberColor: akarui.colors.accent)
    }
}

private struct ReadingChoices: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let title: String
    let kind: String
    let detail: CharacterDetail
    let choices: [ReadingChoice]
    let changed: (CharacterDetail) -> Void

    var body: some View {
        if choices.count >= 2 {
            VStack(alignment: .leading, spacing: 6) {
                MutedText(title)

                WrappingRow(spacing: 8, lineSpacing: 8) {
                    ForEach(choices, id: \.storedForm) { choice in
                        chip(choice)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }

    private func chip(_ choice: ReadingChoice) -> some View {
        Button {
            Task { await prefer(choice) }
        } label: {
            Text(choice.reading.stem + choice.reading.okurigana)
                .font(akarui.characterFont(size: 17))
                .foregroundStyle(akarui.colors.ink)
                .padding(.horizontal, 14)
                .padding(.vertical, 7)
                .hoverHighlight(radius: Radius.control, isChosen: choice.isChosen)
                .overlay(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(choice.isChosen ? .isSelected : [])
    }

    private func prefer(_ choice: ReadingChoice) async {
        let request: [String: JSONValue] = ["symbol": .string(detail.card.symbol), "kind": .string(kind), "reading": .string(choice.storedForm)]

        if let changedDetail = await state.attempt("Choosing the reading", { try await state.engine.send("character.prefer-reading", request, as: CharacterDetail.self) }) {
            changed(changedDetail)
        }
    }
}

/// A pad for practice: the engine guides it, and nothing here changes the learner's progress.
struct PracticePad: View {
    @Environment(AppState.self) private var state
    let symbol: String
    @State private var drawing: DrawingState?

    var body: some View {
        VStack {
            if let drawing {
                DrawingPad(drawing: drawing)
            }
        }
        .task(id: symbol) {
            drawing = await state.attempt("Opening the writing pad") { try await state.engine.send("drawing.start", ["symbol": .string(symbol)], as: DrawingState.self) }
        }
    }
}

/// A note of the learner's own, saved a moment after typing stops.
private struct NoteField: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let detail: CharacterDetail
    @State private var note: String

    init(detail: CharacterDetail) {
        self.detail = detail
        _note = State(initialValue: detail.note)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            MutedText("Your note")
            TextEditor(text: $note)
                .scaledFont(15)
                .scrollContentBackground(.hidden)
                .frame(minHeight: 64)
                .padding(8)
                .background(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).fill(akarui.colors.surface))
                .overlay(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        }
        .task(id: note) {
            await saveWhenTypingStops()
        }
    }

    private func saveWhenTypingStops() async {
        let isUnchanged = note == detail.note

        if isUnchanged {
            return
        }

        try? await Task.sleep(for: .milliseconds(600))

        guard !Task.isCancelled else {
            return
        }

        await state.attempt("Saving your note") { _ = try await state.engine.send("character.note", ["symbol": .string(detail.card.symbol), "text": .string(note)]) }
    }
}

/// The toolbar's main action: the system's prominent glass button where there is one.
private struct StudyNowButton: View {
    let action: () -> Void

    var body: some View {
        if #available(macOS 26, iOS 26, *) {
            Button(action: action) {
                Label("Study it now", systemImage: "play.fill")
                    .labelStyle(.titleAndIcon)
            }
            .buttonStyle(.glassProminent)
            .help("Start a session with this character")
        } else {
            Button(action: action) {
                Label("Study it now", systemImage: "play.fill")
                    .labelStyle(.titleAndIcon)
            }
            .buttonStyle(.borderedProminent)
            .help("Start a session with this character")
        }
    }
}
