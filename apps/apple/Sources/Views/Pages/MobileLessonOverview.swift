#if os(iOS)
import SwiftUI

/// The same lesson preview sits above its details in portrait and beside them on short screens.
struct MobileLessonOverview: View {
    let home: HomeState
    let width: CGFloat
    let compact: Bool
    let inline: Bool

    var body: some View {
        if inline && !home.nextSymbol.isEmpty {
            HStack(spacing: 8) {
                lessonSymbol(width: width * 0.46)
                    .frame(width: width * 0.4)
                lessonDetails
                    .frame(maxWidth: .infinity)
            }
        } else {
            if !home.nextSymbol.isEmpty {
                lessonSymbol(width: width)
            }
            lessonDetails
        }
    }

    /// Use a Japanese face explicitly, including when the device language is Chinese.
    private func lessonSymbol(width: CGFloat) -> some View {
        let spacious = UIDevice.current.userInterfaceIdiom == .pad && !compact && width >= 350
        let height = spacious ? min(width * 0.46, 205) : min(max(width * 0.33, 82), compact ? 100 : 162)
        let wordSize = width * 0.82 / CGFloat(max(1, home.nextSymbol.count))
        let size = max(20, min(wordSize, height * 0.70, spacious ? 138 : 98))
        return Text(home.nextSymbol)
            .font(.custom("HiraginoSans-W3", fixedSize: size))
            .foregroundStyle(.primary)
            .lineLimit(1)
            .minimumScaleFactor(0.4)
            .frame(height: height)
            .contentTransition(.opacity)
    }

    private var lessonDetails: some View {
        VStack(spacing: 0) {
            Text(home.lessonName.isEmpty ? home.workText : home.lessonName)
                .scaledFont(compact ? 20 : 25, weight: .semibold)
                .foregroundStyle(.primary)
            if !home.lessonPreview.isEmpty && home.lessonPreview != home.nextSymbol {
                Text(home.lessonPreview)
                    .font(.custom("HiraginoSans-W3", size: compact ? 18 : 22, relativeTo: .title2))
                    .foregroundStyle(.secondary)
                    .padding(.top, compact ? 2 : 6)
            }
            if !home.lessonName.isEmpty && home.lessonProgress > 0 {
                LessonProgressLine(fraction: home.lessonProgress)
                    .frame(maxWidth: 136)
                    .padding(.top, 8)
                    .accessibilityElement()
                    .accessibilityLabel("Lesson progress")
                    .accessibilityValue(home.lessonProgress.formatted(.percent))
            }
            Text(home.sessionText)
                .font(.footnote)
                .foregroundStyle(.secondary)
                .monospacedDigit()
                .padding(.top, compact ? 3 : 8)
            if home.hasReachedLimit { Text(home.limitText).font(.footnote).foregroundStyle(.secondary) }
        }
        .multilineTextAlignment(.center)
    }
}

/// Keep the detailed history in Progress, with a direct way to reach it from Learn.
struct StudyStreakButton: View {
    @Environment(Navigator.self) private var navigator
    let activity: ActivitySquares

    var body: some View {
        Button(action: navigator.showStudyDays) {
            HStack(spacing: 4) {
                Image(systemName: "flame.fill")
                    .foregroundStyle(activity.streakDays == 0 ? Color.secondary : Color.orange)
                Text(activity.streakDays.formatted())
                    .foregroundStyle(.primary)
                    .monospacedDigit()
            }
            .font(.subheadline.weight(.semibold))
            .lineLimit(1)
            .minimumScaleFactor(0.75)
            .padding(.horizontal, 12)
            .padding(.vertical, 7)
            .background((activity.streakDays == 0 ? Color.secondary : Color.orange).opacity(0.12), in: Capsule())
            .frame(minWidth: 44, minHeight: 44)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityIdentifier("Study streak")
        .accessibilityLabel(activity.streakText)
        .accessibilityHint("Show the study calendar in Profile")
    }
}

/// Let the system button supply its own highlights, contrast and pressed state.
struct LearningActionStyle: ViewModifier {
    func body(content: Content) -> some View {
        Group {
            if #available(iOS 26, *) {
                content.buttonStyle(.glassProminent)
            } else {
                content.buttonStyle(.borderedProminent)
            }
        }
        .controlSize(.large)
        .buttonBorderShape(.capsule)
        .tint(.accentColor)
        .frame(minHeight: 52)
    }
}
#endif
