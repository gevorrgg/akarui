import SwiftUI

#if os(iOS)
extension View {
    /// A solid reading surface stays legible as it scrolls behind the glass navigation.
    func readingCard(verticalInset: CGFloat = 16) -> some View {
        padding(.vertical, verticalInset)
            .padding(.horizontal, 16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .mobileContentCard()
    }
}
#endif

#if os(macOS)
extension View {
    /// AppKit leaves the last control focused when a click lands on empty scroll content.
    /// Keep this target behind the controls so menus, words and text selection own their clicks.
    func clearReadingFocusOnBackgroundClick(clearSelection: @escaping () -> Void = {}) -> some View {
        background {
            Color.clear
                .contentShape(Rectangle())
                .onTapGesture {
                    NSApp.currentEvent?.window?.makeFirstResponder(nil)
                    clearSelection()
                }
                .accessibilityHidden(true)
        }
    }
}
#endif

/// The same native picker can open from a filter chip or a whole settings row.
struct FilterMenu<Value: Hashable>: View {
    @Environment(\.akarui) private var akarui
    let title: String
    @Binding var selection: Value
    let options: [(value: Value, name: String)]
    /// The button's text for a value, when it should differ from the menu's (without counts).
    var buttonText: ((Value) -> String)?
    var isSettingRow = false

    private var shownText: String {
        buttonText?(selection) ?? options.first { $0.value == selection }?.name ?? ""
    }

    var body: some View {
        Group {
            if isSettingRow {
                Menu { picker } label: { settingRow }
                    .menuStyle(.button)
                    .buttonStyle(.plain)
            } else if ReadingPageLayout.usesMobileControls {
                CompactGlassMenu(title: shownText) { picker }
            } else {
                Menu { picker } label: {
                    Text(shownText)
                        .lineLimit(1)
                        .truncationMode(.tail)
                }
                    .menuStyle(.button)
                    .buttonStyle(.bordered)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .accessibilityLabel(title)
        .accessibilityValue(options.first { $0.value == selection }?.name ?? shownText)
    }

    private var picker: some View {
        Picker(title, selection: $selection) {
            ForEach(Array(options.enumerated()), id: \.offset) { index, option in
                Text(option.name).tag(option.value)
                if index == 0 && options.count > 1 { Divider() }
            }
        }
        .pickerStyle(.inline)
        .labelsHidden()
    }

    private var settingRow: some View {
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 10) {
                Text(title)
                Spacer(minLength: 0)
                settingValue
            }
            VStack(alignment: .leading, spacing: 3) {
                Text(title)
                settingValue
            }
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, 6)
        }
        .font(.body)
        .foregroundStyle(akarui.colors.ink)
        .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
        .contentShape(Rectangle())
    }

    private var settingValue: some View {
        HStack(spacing: 6) {
            Text(shownText).foregroundStyle(.secondary)
            Image(systemName: "chevron.up.chevron.down")
                .font(.caption2.weight(.semibold))
                .foregroundStyle(akarui.colors.muted)
        }
    }
}

/// A setting's name before its menu, on the menu's baseline.
struct LabeledMenu<Content: View>: View {
    let label: String
    @ViewBuilder let content: Content
    @ScaledMetric private var minimumMenuWidth: CGFloat = 92

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 6) {
            Text(label)
                .foregroundStyle(.secondary)
                .fixedSize()
            content
                .frame(minWidth: minimumMenuWidth, alignment: .leading)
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
