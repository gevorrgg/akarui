#if os(macOS)
import SwiftUI

/// A read-only shelf does not need a native form and its editable table. Lay out only
/// visible rows while switching scripts, keeping the grouped appearance of the other pages.
struct LessonList: View {
    let custom: [DeckSummary]
    let level: DeckLevel
    let open: (String) -> Void

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                if !custom.isEmpty {
                    LessonGroup(title: "My Lessons", lessons: custom, open: open)
                }
                LessonGroup(title: level.name, lessons: level.decks, open: open)
                if !level.description.isEmpty {
                    Text(level.description)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                        .padding(.horizontal, 10)
                }
            }
            .frame(maxWidth: 700)
            .padding(20)
            .frame(maxWidth: .infinity)
        }
    }
}

private struct LessonGroup: View {
    @Environment(\.akarui) private var akarui
    let title: String
    let lessons: [DeckSummary]
    let open: (String) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(title)
                .font(.headline)
                .padding(.leading, 10)
                .accessibilityAddTraits(.isHeader)
            LazyVStack(spacing: 0) {
                ForEach(lessons) { lesson in
                    DeckRow(deck: lesson, insets: EdgeInsets(top: 9, leading: 12, bottom: 9, trailing: 12), open: open)
                        .overlay(alignment: .bottom) {
                            if lesson.id != lessons.last?.id {
                                Divider().padding(.horizontal, 12)
                            }
                        }
                }
            }
            .background(akarui.colors.surface, in: RoundedRectangle(cornerRadius: 12))
        }
    }
}
#endif
