import SwiftUI

/// One transaction per sheet. Even a restored default set is local until the engine accepts it.
struct PracticeDraft {
    let menu: PracticeMenu
    private(set) var pins: [PracticePin]

    init(_ menu: PracticeMenu) {
        self.menu = menu
        pins = menu.pinned
    }

    func choices(for pin: PracticePin) -> [PracticePin] {
        menu.choices.filter { $0.id == pin.id || ($0.available && !pins.contains($0)) }
    }

    mutating func replace(_ pin: PracticePin, with choice: PracticePin) {
        guard let index = pins.firstIndex(of: pin), choices(for: pin).contains(choice) else { return }
        pins[index] = choice
    }

    mutating func move(_ id: String, to target: Int) {
        guard let source = pins.firstIndex(where: { $0.id == id }), pins.indices.contains(target),
              target != source else { return }
        let pin = pins.remove(at: source)
        pins.insert(pin, at: target)
    }

    mutating func reset() { pins = menu.defaults }
}

/// Learn already received the complete menu. The first presented frame has all four cards.
struct QuickPracticeEditor: View {
    @Environment(AppState.self) private var state
    @Environment(\.dismiss) private var dismiss
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.dynamicTypeSize) private var typeSize
    @State private var draft: PracticeDraft
    @FocusState private var focusedTile: String?
    @State private var saving = false
    @State private var target: String?
    @State private var dragScope = UUID().uuidString
    let didSave: (PracticeMenu) -> Void

    init(menu: PracticeMenu, didSave: @escaping (PracticeMenu) -> Void) {
        _draft = State(initialValue: PracticeDraft(menu))
        self.didSave = didSave
    }

    var body: some View {
        Group {
            #if os(macOS)
            VStack(spacing: 16) {
                VStack(spacing: 5) {
                    Text("Quick Practice").font(.title2.bold())
                    hint
                }
                grid
                HStack {
                    restore
                    Spacer()
                    cancel
                    done
                }
            }
            .padding(22)
            .frame(width: 560)
            .fixedSize(horizontal: false, vertical: true)
            #else
            NavigationStack {
                ScrollView {
                    VStack(spacing: 16) {
                        hint
                        grid
                        restore
                    }
                    .padding()
                }
                .background(akarui.colors.page)
                .navigationTitle("Quick Practice")
                .navigationBarTitleDisplayMode(.inline)
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) { cancel }
                    ToolbarItem(placement: .confirmationAction) { done }
                }
            }
            #endif
        }
        .disabled(saving)
        .interactiveDismissDisabled(saving)
    }

    private var hint: some View {
        Text("Choose an exercise or drag to reorder.")
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
    }

    private var restore: some View {
        Button("Restore Defaults") { withAnimation(motion) { draft.reset() } }
            .disabled(draft.pins == draft.menu.defaults)
    }

    private var cancel: some View {
        Button("Cancel") { dismiss() }
        .keyboardShortcut(.cancelAction)
    }

    private var done: some View {
        Button("Done") { Task { await save() } }
            .keyboardShortcut(.defaultAction)
    }

    private var motion: Animation? {
        reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.16))
    }

    private var grid: some View {
        PracticeGridLayout(columns: typeSize.isAccessibilitySize ? 1 : 2) {
            ForEach(draft.pins) { pin in
                slot(pin)
                    .transition(.opacity)
            }
        }
        .mobileGlassGroup()
    }

    private func slot(_ pin: PracticePin) -> some View {
        let current = draft.pins.firstIndex(of: pin) ?? 0
        let highlighted = (target ?? focusedTile) == pin.id
        return PracticeReplacement(pin: pin, choices: draft.choices(for: pin), highlighted: highlighted) { choice in
            withAnimation(motion) { draft.replace(pin, with: choice) }
            focusedTile = choice.id
        }
        .buttonStyle(PracticePress())
        .accessibilityLabel("Replace \(pin.name)")
        .accessibilityValue("Position \(current + 1) of \(draft.pins.count)")
        .focusable()
        .focusEffectDisabled()
        .focused($focusedTile, equals: pin.id)
        .help("Choose an exercise, or use Option and an arrow key to move this tile.")
        .onKeyPress(keys: [.upArrow, .downArrow, .leftArrow, .rightArrow]) { press in
            // AppKit also marks the hardware arrow keys as numeric-pad events.
            let modifiers = press.modifiers.intersection([.option, .command, .control, .shift])
            guard modifiers == .option else { return .ignored }
            let columns = typeSize.isAccessibilitySize ? 1 : 2
            let offset: Int
            switch press.key {
            case .upArrow: offset = -columns
            case .downArrow: offset = columns
            case .leftArrow: offset = -1
            default: offset = 1
            }
            move(pin.id, to: current + offset)
            return .handled
        }
        .accessibilityActions {
            ForEach(draft.pins.indices, id: \.self) { index in
                if index != current {
                    Button("Move to position \(index + 1)") { move(pin.id, to: index) }
                }
            }
        }
        .draggable(dragScope + pin.id)
        .dropDestination(for: String.self) { values, _ in
            guard let value = values.first, value.hasPrefix(dragScope) else { return false }
            move(String(value.dropFirst(dragScope.count)), to: current)
            return true
        } isTargeted: { hovering in
            if hovering { target = pin.id }
            else if target == pin.id { target = nil }
        }
    }

    private func move(_ id: String, to index: Int) {
        withAnimation(motion) { draft.move(id, to: index) }
    }

    private func save() async {
        guard !saving else { return }
        guard draft.pins != draft.menu.pinned else { dismiss(); return }
        saving = true
        defer { saving = false }
        await state.attempt("Saving shortcuts") {
            let saved = try await state.engine.send("quick.save", ["ids": JSONValue(draft.pins.map(\.id))], as: PracticeMenu.self)
            didSave(saved)
            dismiss()
        }
    }
}
