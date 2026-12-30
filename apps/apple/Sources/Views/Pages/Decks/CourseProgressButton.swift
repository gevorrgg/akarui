import SwiftUI

/// The same whole-course measure remains in the leading wing on every shelf.
/// The engine supplies its precision, lesson counts and accessible summary.
struct CourseProgressButton: View {
    let completion: CourseCompletion
    @Environment(\.akarui) private var akarui
    @State private var showingDetails = false
    private let title = "Overall course progress"

    private var summary: String { "\(completion.label) · \(completion.detail)" }

    var body: some View {
        // Preserve a SwiftUI anchor even when AppKit optimizes a toolbar button
        // into a native toolbar item with no view of its own.
        HStack(spacing: 0) { progressControl }
            .popover(isPresented: $showingDetails) { explanation }
    }

    private var progressControl: some View {
        Button { showingDetails.toggle() } label: {
            HStack(spacing: 6) {
                ring
                Text(verbatim: completion.label)
                    .font(.subheadline.monospacedDigit().weight(.medium))
                    .lineLimit(1)
                    .minimumScaleFactor(0.65)
            }
            .dynamicTypeSize(...DynamicTypeSize.xxxLarge)
            .foregroundStyle(akarui.colors.ink)
            #if os(iOS)
            .fixedSize(horizontal: true, vertical: false)
            .frame(minWidth: 44, minHeight: 44)
            #else
            .frame(minHeight: 28)
            #endif
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("\(title), \(summary)")
        .accessibilityIdentifier("lessons.overall")
        .accessibilityValue(showingDetails ? "Expanded" : "Collapsed")
        .help("\(title)\n\(summary)")
    }

    private var explanation: some View {
        VStack(spacing: 6) {
            Text(title).font(.headline).accessibilityIdentifier("lessons.overall.title")
            Text(verbatim: completion.label).font(.title2.monospacedDigit().bold())
            Text(verbatim: completion.detail)
            Text("Completion of the built-in Akarui course, not Japanese proficiency or JLPT readiness.")
                .foregroundStyle(.secondary)
                .font(.footnote)
        }
        .multilineTextAlignment(.center)
        .fixedSize(horizontal: false, vertical: true)
        .frame(idealWidth: 240, maxWidth: 270)
        .padding()
        .presentationCompactAdaptation(.popover)
    }

    private var ring: some View {
        let stroke = StrokeStyle(lineWidth: 2.5, lineCap: .round)
        return ZStack {
            Circle().stroke(.secondary.opacity(0.30), style: stroke)
            if completion.completed > 0 {
                Circle()
                    .trim(from: 0, to: completion.percent / 100)
                    .stroke(akarui.colors.controlTint, style: stroke)
                    .rotationEffect(.degrees(-90))
            }
        }
        .frame(width: 16, height: 16)
        .padding(2)
        .accessibilityHidden(true)
    }
}

/// A local stage or shelf total, independent of both the course ring and the row bars.
struct LessonProgressLine: View {
    let fraction: Double
    @Environment(\.akarui) private var akarui

    var body: some View {
        Capsule()
            .fill(.secondary.opacity(0.22))
            .overlay(alignment: .leading) {
                GeometryReader { bounds in
                    Capsule()
                        .fill(akarui.colors.controlTint)
                        .frame(width: bounds.size.width * fraction)
                }
            }
            .frame(height: 2.5)
    }
}
