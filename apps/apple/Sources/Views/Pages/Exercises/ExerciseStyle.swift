import SwiftUI

/// Keep launchable rows flat like lesson rows. Separators belong between real rows,
/// never below the heading or after a one-row section.
struct ExerciseSection<Content: View>: View {
    let title: String
    var footer = ""
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if !title.isEmpty {
                Heading(title).accessibilityAddTraits(.isHeader).padding(.bottom, 6)
            }
            VStack(alignment: .leading, spacing: 0) {
                Group(subviews: content) { rows in
                    ForEach(rows) { row in
                        if row.id != rows.first?.id { Divider().padding(.leading, 46) }
                        row.padding(.vertical, 6)
                    }
                }
            }
            #if os(iOS)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 16)
            .padding(.vertical, 4)
            .mobileContentCard()
            #endif
            if !footer.isEmpty {
                Text(footer).font(.footnote).foregroundStyle(.secondary).padding(.top, 6)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// NavigationLink retains the native push, Back command and swipe gesture.
struct ExerciseLink<Label: View>: View {
    let route: ExercisesRoute
    @ViewBuilder let label: Label

    var body: some View {
        NavigationLink(value: PageRoute.practice(route)) {
            HStack(spacing: 10) {
                label
                Image(systemName: "chevron.right")
                    .font(.footnote.weight(.medium))
                    .foregroundStyle(.tertiary)
                    .accessibilityHidden(true)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(HoverRowStyle())
    }
}

/// Quick Practice reuses the symbol on its own tile; only list rows add a circle.
struct ExerciseIcon: View {
    @Environment(\.akarui) private var appearance
    @ScaledMetric(relativeTo: .body) private var side: CGFloat = 36
    let symbol: String

    var body: some View {
        Image(systemName: symbol)
            .symbolVariant(.none)
            .font(.system(size: side / 2, weight: .regular))
            .foregroundStyle(appearance.colors.controlTint)
            .frame(width: side, height: side)
            .background(appearance.colors.controlTint.opacity(0.09), in: Circle())
            .accessibilityHidden(true)
    }

    static var difficultCards: Self { Self(symbol: ExerciseSymbol.name(for: "difficult")) }

    static func forSessionType(_ id: String) -> Self { Self(symbol: ExerciseSymbol.name(for: id)) }

    static func forCategory(_ category: String) -> Self { Self(symbol: ExerciseSymbol.name(for: category)) }

    static func forExercise(_ exercise: ExerciseInfo) -> Self { Self(symbol: ExerciseSymbol.name(for: exercise.id)) }
}
