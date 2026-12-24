import SwiftUI

/// A choice as macOS shows one in a filter bar: a bordered pull-down button naming what is chosen,
/// whose menu opens below it with the chosen item ticked. The first option (any, all, automatic)
/// is set apart from the others by a line.
struct FilterMenu<Value: Hashable>: View {
    let title: String
    @Binding var selection: Value
    let options: [(value: Value, name: String)]
    /// The button's text for a value, when it should differ from the menu's (without counts).
    var buttonText: ((Value) -> String)?

    private var shownText: String {
        buttonText?(selection) ?? options.first { $0.value == selection }?.name ?? ""
    }

    var body: some View {
        Menu {
            Picker(title, selection: $selection) {
                ForEach(Array(options.enumerated()), id: \.offset) { index, option in
                    Text(option.name).tag(option.value)
                    let isFirstOfSeveral = index == 0 && options.count > 1
                    if isFirstOfSeveral {
                        Divider()
                    }
                }
            }
            .pickerStyle(.inline)
            .labelsHidden()
        } label: {
            Text(shownText)
        }
        .menuStyle(.button)
        .buttonStyle(.bordered)
        .fixedSize()
        .accessibilityLabel(title)
    }
}

/// A setting's name before its menu, on the menu's baseline.
struct LabeledMenu<Content: View>: View {
    let label: String
    @ViewBuilder let content: Content

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            Text(label)
                .foregroundStyle(.secondary)
            content
        }
    }
}

/// A text's estimated level, such as "N4", in a small accent-coloured capsule.
struct LevelBadge: View {
    @Environment(\.akarui) private var akarui
    let level: ReadingLevel

    var body: some View {
        Text(level.name)
            .font(.caption.weight(.semibold))
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(Capsule().fill(akarui.colors.accentSoft))
            .foregroundStyle(akarui.colors.accent)
            .help("AKARUI's estimate of this text's level")
    }
}
