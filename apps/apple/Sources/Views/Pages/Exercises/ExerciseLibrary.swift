import SwiftUI

/// One kind of exercise: a row that starts a session of all of them, then the exercises of the
/// learning plan and the extra ones, liked ones first.
struct ExerciseCategoryPage: View {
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

            exerciseSection("Main exercises", footer: "Your sessions are made of these. A heart brings one up more often, a thumbs-down less often.", exercises.filter(\.isCore))
            exerciseSection("Extra exercises", footer: "\(Self.pressWord) one to practise only it. A heart brings it into your sessions too.", exercises.filter { !$0.isCore })
        }
        .akaruiForm()
        .toolbarHaze()
        .pageTitle(category.label)
    }

    /// Exercises under a heading, each started with a press. Nothing when there are none.
    @ViewBuilder
    private func exerciseSection(_ title: String, footer: String, _ exercises: [ExerciseInfo]) -> some View {
        if !exercises.isEmpty {
            FormSection(title: title, footer: footer) {
                ForEach(exercises, id: \.id) { exercise in
                    ExerciseLaunchRow(exercise: exercise, sessionType: sessionType, prefer: prefer)
                }
            }
        }
    }
}

/// A row that starts something when clicked, lit up under the pointer like a list row: an icon,
/// a title and detail, an optional badge, and a small play mark.
struct LaunchRow: View {
    let icon: ExerciseIcon
    let title: String
    let detail: String
    /// A short note in a grey capsule, such as "Start Learning"; nil for none.
    let badge: String?
    let start: () -> Void

    var body: some View {
        Button(action: start) {
            HStack(spacing: 10) {
                icon
                RowLabel(title: title, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)
                if let badge {
                    Badge(text: badge)
                }
                PlayMark()
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(HoverRowStyle())
        .accessibilityLabel("Start \(title)")
        .accessibilityHint(detail)
    }
}

/// A short note in a grey capsule.
private struct Badge: View {
    let text: String

    var body: some View {
        Text(text)
            .font(.caption)
            .foregroundStyle(.secondary)
            .padding(.horizontal, 6)
            .padding(.vertical, 2)
            .background(.quaternary, in: Capsule())
    }
}

/// The small play triangle at the end of a row that starts a session.
private struct PlayMark: View {
    var body: some View {
        Image(systemName: "play.fill")
            .font(.caption)
            .foregroundStyle(.tertiary)
    }
}

/// One exercise: clicked, it starts a session of only that exercise; beside it, the heart and the
/// thumbs-down.
struct ExerciseLaunchRow: View {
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

            LikeDislikeButtons(exercise: exercise, prefer: prefer)
        }
    }

    /// What the exercise trains, and whether the session type leaves it out; or, when the device
    /// has no Japanese voice for a listening exercise, that it needs one.
    private var detail: String {
        guard exercise.canBeHeard else {
            return "Needs a Japanese voice on this device"
        }

        let whatItTrains = exercise.description.isEmpty ? exercise.trains : exercise.description
        let isOffInMixedSessions = !sessionType.isEnabled(exercise: exercise.id)
        return [whatItTrains, isOffInMixedSessions ? "Off in mixed sessions" : ""]
            .filter { !$0.isEmpty }
            .joined(separator: " · ")
    }
}

/// Like, dislike, or neither: choosing the one already chosen goes back to neither.
private struct LikeDislikeButtons: View {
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
            preferenceButton("like", symbol: "heart", color: .pink, label: "Like")
            preferenceButton("dislike", symbol: "hand.thumbsdown", color: .secondary, label: "Dislike")
        }
        .fixedSize()
    }

    private func preferenceButton(_ preference: String, symbol: String, color: Color, label: String) -> some View {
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
struct HoverRowStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        HoverRow(configuration: configuration)
    }

    private struct HoverRow: View {
        @Environment(\.isEnabled) private var isEnabled
        let configuration: ButtonStyleConfiguration
        @State private var isHovered = false

        private var highlightOpacity: Double {
            if configuration.isPressed {
                return 0.1
            }
            return isHovered && isEnabled ? 0.05 : 0
        }

        var body: some View {
            configuration.label
                .foregroundStyle(isEnabled ? .primary : .secondary)
                .padding(.vertical, 3)
                .padding(.horizontal, 6)
                .background {
                    RoundedRectangle(cornerRadius: 6, style: .continuous)
                        .fill(.primary.opacity(highlightOpacity))
                }
                .padding(.horizontal, -6)
                .onHover { isHovered = $0 }
                .animation(.easeOut(duration: 0.12), value: isHovered)
        }
    }
}

/// The small coloured square with a white symbol before a row, as in System Settings and the
/// Settings app.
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

    static var difficultCards: ExerciseIcon { ExerciseIcon(symbol: "arrow.triangle.2.circlepath", color: .blue) }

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
