import SwiftUI

/// Use the navigation bar's own glass where available, never a second capsule inside it.
struct ExamLauncher: View {
    let open: () -> Void

    var body: some View {
        #if os(iOS)
        if #available(iOS 26, *) {
            // A toolbar may collapse Label to its glyph even with titleAndIcon.
            // Keep the action readable without relying on the checklist symbol.
            Button("Start Exam", action: open)
        } else {
            compactButton
        }
        #else
        compactButton
        #endif
    }

    private var compactButton: some View {
        Button(action: open) {
            ViewThatFits(in: .horizontal) {
                Label("Start Exam", systemImage: "checklist.checked")
                    .labelStyle(.titleAndIcon)
                    .lineLimit(1)
                    .fixedSize()
                    .padding(.horizontal, 14)
                #if os(iOS)
                Text("Exam")
                    .font(.subheadline.weight(.medium))
                    .padding(.horizontal, 8)
                #else
                Image(systemName: "checklist.checked")
                    .frame(width: ExpandingSearchField.closedWidth)
                #endif
            }
            .frame(height: ExpandingSearchField.closedWidth)
            .glassBackground(in: Capsule())
            .contentShape(Capsule())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("Start Exam")
        .help("Start Exam")
    }
}

/// A sheet holds the exact selection that was visible when the button was pressed.
struct ExamSelection: Identifiable {
    let id = UUID()
    let scope: [String: JSONValue]
    let searchOptions: ExamOptions?
}

struct ExamSetup: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.dismiss) private var dismiss
    let selection: ExamSelection
    @State private var options: ExamOptions?
    @State private var mode = "mixed"
    @State private var count = 20
    @State private var custom = ""

    private var questionCount: Int { count == -1 ? Int(custom) ?? -1 : count }
    private var canStart: Bool {
        options?.modes.isEmpty == false && (count == 0 || (1...10000).contains(questionCount))
    }

    private func eligibilityLabel(for count: Int) -> String {
        if selection.scope["script"]?.text == "words" {
            return count == 1 ? "1 eligible word" : "\(count) eligible words"
        }
        return count == 1 ? "1 eligible character" : "\(count) eligible characters"
    }

    var body: some View {
        NavigationStack {
            Form {
                if let options {
                    Section {
                        Text(options.category).font(.headline)
                        let eligible = options.modes.first { $0.value == mode }?.count ?? 0
                        Text(eligibilityLabel(for: eligible))
                            .foregroundStyle(.secondary)
                    }
                    Section {
                        Picker("Mode", selection: $mode) {
                            ForEach(options.modes, id: \.value) { mode in
                                Text(mode.label).tag(mode.value)
                            }
                        }
                        .pickerStyle(.menu)
                        .accessibilityIdentifier("exam.mode")
                    }
                    Section("Questions") {
                        Picker("Questions", selection: $count) {
                            ForEach([10, 20, 50], id: \.self) { Text(String($0)).tag($0) }
                            Text("All").tag(0)
                            Text("Custom").tag(-1)
                        }
                        .labelsHidden()
                        .pickerStyle(.segmented)
                        if count == -1 {
                            TextField("1–10,000 questions", text: $custom)
                                #if os(iOS)
                                .keyboardType(.numberPad)
                                .submitLabel(.go)
                                .onSubmit { if canStart { start() } }
                                #endif
                        }
                    }
                } else { ProgressView() }
            }
            .formStyle(.grouped)
            .navigationTitle("Start Exam")
            #if os(iOS)
            .navigationBarTitleDisplayMode(.inline)
            #endif
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancel") { dismiss() }.keyboardShortcut(.cancelAction) }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Start Exam", action: start)
                        .accessibilityIdentifier("Confirm exam")
                        .disabled(!canStart)
                }
            }
        }
        #if os(macOS)
        .frame(minWidth: 340, idealWidth: 450, maxWidth: 520, minHeight: 300, idealHeight: 420, maxHeight: 480)
        #else
        .presentationDetents([.height(450), .large])
        #endif
        .task {
            var loaded = selection.searchOptions
            if loaded == nil {
                loaded = await state.attempt("Loading exam modes") {
                    try await state.engine.send("exam.options", selection.scope, as: ExamOptions.self)
                }
            }
            guard let loaded, !loaded.modes.isEmpty else { dismiss(); return }
            mode = loaded.mode
            count = [0, 10, 20, 50].contains(loaded.questionCount) ? loaded.questionCount : -1
            custom = count == -1 ? String(loaded.questionCount) : ""
            options = loaded
        }
    }

    private func start() {
        var exam = selection.scope
        exam["mode"] = .string(mode)
        exam["questionCount"] = JSONValue(questionCount)
        dismiss()
        navigator.startSession(focus: SessionFocus(exam: exam))
    }
}
