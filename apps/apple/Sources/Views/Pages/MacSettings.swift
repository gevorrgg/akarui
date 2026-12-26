#if os(macOS)
import AppKit
import SwiftUI

/// One pane of the Mac Settings window, as System Settings shows its panes: in the sidebar with a
/// coloured icon, and at the top of the pane with a larger icon, its name and what it holds.
struct MacSettingsPane: Identifiable, Hashable {
    let id: String
    let title: String
    let symbol: String
    let color: Color
    let summary: String

    static let data = MacSettingsPane(
        id: "data",
        title: "Data",
        symbol: "externaldrive.fill",
        color: .gray,
        summary: "Back up your progress, restore it, sync it with your other devices, or start again."
    )

    /// The pane of an engine section; its name is the engine's, so it is the same on every platform.
    static func of(_ section: SettingsSection) -> MacSettingsPane {
        switch section.id {
        case "appearance":
            return MacSettingsPane(id: section.id, title: section.title, symbol: "paintpalette.fill", color: .indigo,
                                   summary: "Colours, light or dark, the Japanese typeface, and how large and close together things are.")
        case "sound":
            return MacSettingsPane(id: section.id, title: section.title, symbol: "speaker.wave.2.fill", color: .red,
                                   summary: "How readings are spoken, and the tone after each answer.")
        default:
            return MacSettingsPane(id: section.id, title: section.title, symbol: "gearshape.fill", color: .gray,
                                   summary: section.explanation)
        }
    }
}

/// The Mac Settings window, laid out as System Settings: a sidebar of panes with a search field, and
/// the chosen pane in grouped rows on the system's own backgrounds. It reopens on the pane last used,
/// and Back and Forward (⌘[ and ⌘]) go through the panes visited, as in System Settings.
struct MacSettingsWindow: View {
    let sections: [SettingsSection]
    let values: JSONValue
    let change: (SettingDescription, JSONValue) -> Void

    @AppStorage("settings.pane") private var paneId = "appearance"
    @State private var query = ""
    @State private var history: [String] = []
    @State private var historyPosition = 0
    @State private var isMovingThroughHistory = false

    private var panes: [MacSettingsPane] {
        sections.map(MacSettingsPane.of) + [.data]
    }

    private var pane: MacSettingsPane {
        panes.first { $0.id == paneId } ?? panes[0]
    }

    /// Japanese input methods may leave Latin text at full width. Use the same normalized
    /// query in the sidebar, settings rows and data actions.
    private var searchText: String {
        query.trimmingCharacters(in: .whitespaces).folding(options: .widthInsensitive, locale: .current)
    }

    /// The panes that have something the search finds; all of them when there is no search.
    private var shownPanes: [MacSettingsPane] {
        panes.filter { pane in paneMatches(pane) }
    }

    var body: some View {
        NavigationSplitView {
            // No sidebar button: as in System Settings, the sidebar is always there.
            sidebar
                .navigationSplitViewColumnWidth(215)
                .toolbar(removing: .sidebarToggle)
        } detail: {
            detail
        }
        .navigationSplitViewStyle(.balanced)
        .searchable(text: $query, placement: .sidebar, prompt: "Search")
        .toolbar {
            ToolbarItemGroup(placement: .navigation) {
                ControlGroup {
                    Button {
                        move(by: -1)
                    } label: {
                        Label("Back", systemImage: "chevron.left")
                    }
                    .keyboardShortcut("[", modifiers: .command)
                    .disabled(historyPosition == 0)

                    Button {
                        move(by: 1)
                    } label: {
                        Label("Forward", systemImage: "chevron.right")
                    }
                    .keyboardShortcut("]", modifiers: .command)
                    .disabled(historyPosition >= history.count - 1)
                }
                .controlGroupStyle(.navigation)
            }
        }
        .background(UnifiedToolbarWindow())
        .onAppear {
            if !panes.contains(where: { $0.id == paneId }) {
                paneId = panes[0].id
            }

            history = [paneId]
            historyPosition = 0
        }
        .onChange(of: paneId) { _, newPaneId in
            remember(newPaneId)
        }
        .onChange(of: query) { _, _ in
            // A search that hides the chosen pane moves to the first one it finds something in.
            if let firstFound = shownPanes.first, !shownPanes.contains(pane) {
                paneId = firstFound.id
            }
        }
    }

    // Sidebar

    private var sidebar: some View {
        List(selection: Binding<String?>(get: { paneId }, set: { newId in
            if let newId {
                paneId = newId
            }
        })) {
            AppIdentity()
                .selectionDisabled()

            Section {
                ForEach(shownPanes) { pane in
                    Label {
                        Text(pane.title)
                    } icon: {
                        PaneIcon(pane: pane, size: 20)
                    }
                    .tag(pane.id)
                }
            }
        }
        .listStyle(.sidebar)
        .overlay {
            if shownPanes.isEmpty {
                ContentUnavailableView.search(text: query)
            }
        }
    }

    // The chosen pane

    private var detail: some View {
        Form {
            Section {
                PaneHeader(pane: pane)
            }

            if pane.id == MacSettingsPane.data.id {
                DataSection(query: searchText)
            } else {
                EngineSettingSections(
                    sections: sections.filter { $0.id == pane.id },
                    values: values,
                    showsTitles: false,
                    query: searchText,
                    change: change
                )
            }

            if pane.id == "sound" {
                Section {
                } footer: {
                    Text(naturalVoiceCredit)
                }
            }
        }
        .formStyle(.grouped)
        .buttonBorderShape(.capsule)
        .softWindowTop()
        // The panes sit on the system's own window background, so the haze takes its colour.
        .toolbarHaze(color: Color(nsColor: .windowBackgroundColor))
        .navigationTitle(pane.title)
        .toolbar(removing: .title)
    }

    private func paneMatches(_ pane: MacSettingsPane) -> Bool {
        let trimmed = searchText

        guard !trimmed.isEmpty else {
            return true
        }

        if pane.title.localizedStandardContains(trimmed) {
            return true
        }

        if pane.id == MacSettingsPane.data.id {
            return DataSection.rowTitles.contains { $0.localizedStandardContains(trimmed) }
        }

        return sections.first { $0.id == pane.id }?.settings.contains { $0.matches(trimmed) } ?? false
    }

    // Back and Forward

    private func remember(_ newPaneId: String) {
        if isMovingThroughHistory {
            isMovingThroughHistory = false
            return
        }

        history = Array(history.prefix(historyPosition + 1)) + [newPaneId]
        historyPosition = history.count - 1
    }

    private func move(by offset: Int) {
        let newPosition = historyPosition + offset

        guard history.indices.contains(newPosition) else {
            return
        }

        historyPosition = newPosition
        isMovingThroughHistory = true
        paneId = history[newPosition]
    }
}

/// A pane's icon as System Settings draws them: a white symbol on a rounded square of colour.
private struct PaneIcon: View {
    let pane: MacSettingsPane
    let size: CGFloat

    var body: some View {
        RoundedRectangle(cornerRadius: size * 0.24, style: .continuous)
            .fill(pane.color.gradient)
            .frame(width: size, height: size)
            .overlay {
                Image(systemName: pane.symbol)
                    .font(.system(size: size * 0.55, weight: .medium))
                    .foregroundStyle(.white)
            }
            .accessibilityHidden(true)
    }
}

/// The top of a pane: its icon, its name and what it holds, centred, as in System Settings.
private struct PaneHeader: View {
    let pane: MacSettingsPane

    var body: some View {
        VStack(spacing: 8) {
            PaneIcon(pane: pane, size: 56)

            Text(pane.title)
                .font(.title.bold())
                .accessibilityAddTraits(.isHeader)

            Text(pane.summary)
                .font(.callout)
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)
                .fixedSize(horizontal: false, vertical: true)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 12)
    }
}

/// The app at the top of the sidebar, as System Settings shows the account there: its icon, name
/// and version.
private struct AppIdentity: View {
    var body: some View {
        HStack(spacing: 10) {
            Image(nsImage: NSApp.applicationIconImage)
                .resizable()
                .frame(width: 40, height: 40)
                .accessibilityHidden(true)

            VStack(alignment: .leading, spacing: 1) {
                Text("Akarui")
                    .font(.headline)
                Text("Version \(Self.version)")
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
            }
        }
        .padding(.vertical, 6)
        .accessibilityElement(children: .combine)
    }

    private static var version: String {
        let info = Bundle.main.infoDictionary ?? [:]
        let shortVersion = info["CFBundleShortVersionString"] as? String ?? "?"
        let build = info["CFBundleVersion"] as? String ?? "?"

        return "\(shortVersion) (\(build))"
    }
}
/// Gives the Settings window the unified toolbar of the main window. A Settings scene keeps the
/// preferences style, whose window, sidebar and sections macOS 26 rounds much less.
private struct UnifiedToolbarWindow: NSViewRepresentable {
    func makeNSView(context: Context) -> NSView {
        let view = NSView()
        DispatchQueue.main.async {
            view.window?.toolbarStyle = .unified
        }
        return view
    }

    func updateNSView(_ view: NSView, context: Context) {}
}
#endif

