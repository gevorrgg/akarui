import SwiftUI

@main
struct AkaruiApp: App {
    @State private var state = AppState()
    @State private var navigator = Navigator()

    var body: some Scene {
        #if os(macOS)
        // One window: the engine runs one study session at a time, so a second window could only
        // show the same session twice. Closing it keeps the app open; the Dock icon brings it back.
        Window("Akarui", id: "main") {
            RootView()
                .modifier(OpensSettingsForChecks())
                .environment(state)
                .environment(navigator)
                .frame(minWidth: 720, minHeight: 560)
        }
        .defaultSize(width: 1100, height: 780)
        .windowResizability(.contentMinSize)
        .commands {
            StudyCommands(navigator: navigator, isReady: state.startup == .ready)
            SidebarCommands()
            InspectorCommands()
        }

        // Settings live where every Mac app keeps them: Akarui > Settings… (⌘,).
        SwiftUI.Settings {
            SettingsWindow()
                .environment(state)
                .environment(navigator)
        }
        // As System Settings: a fixed width, a height the learner may change.
        .windowResizability(.contentSize)
        #else
        WindowGroup {
            RootView()
                .environment(state)
                .environment(navigator)
        }
        #endif
    }
}

#if os(macOS)
/// The menu bar: Start Learning and the pages, with the shortcuts a Mac user expects.
struct StudyCommands: Commands {
    let navigator: Navigator
    let isReady: Bool

    var body: some Commands {
        CommandMenu("Study") {
            Button("Start Learning") { navigator.startSession() }
                .keyboardShortcut(.return, modifiers: .command)
                .disabled(!isReady || navigator.study != nil)

            Button("End Session") { navigator.askToEndSession() }
                .keyboardShortcut(".", modifiers: .command)
                .disabled(navigator.study == nil)

            Divider()

            ForEach(Array(AppPage.shownPages.enumerated()), id: \.element) { position, page in
                Button(page.title) { navigator.page = page }
                    .keyboardShortcut(KeyEquivalent(Character(String(position + 1))), modifiers: .command)
                    .disabled(!isReady)
            }
        }
    }
}

/// In Debug builds, the launch argument `-AkaruiOpenSettings` opens the Settings window, so that it can
/// be looked at without pressing ⌘,.
private struct OpensSettingsForChecks: ViewModifier {
    @Environment(\.openSettings) private var openSettings
    @Environment(AppState.self) private var state

    func body(content: Content) -> some View {
        #if DEBUG
        content.task {
            let process = ProcessInfo.processInfo
            if process.arguments.contains("-AkaruiFreshProgress"),
               let value = process.environment["AKARUI_GALLERY_WIDTH"], let width = Double(value),
               let window = NSApp.windows.first(where: { $0.identifier?.rawValue == "main" }) {
                var frame = window.frame
                frame.size.width = max(720, width)
                window.setFrame(frame, display: true)
            }
            if ProcessInfo.processInfo.arguments.contains("-AkaruiOpenSettings") {
                // Opening Settings before the full-screen transition leaves it
                // behind on a different Space, outside the window being checked.
                if UserDefaults.standard.bool(forKey: "AkaruiFullScreen"),
                   let main = NSApp.windows.first(where: { $0.identifier?.rawValue == "main" }),
                   !main.styleMask.contains(.fullScreen) {
                    for await _ in NotificationCenter.default.notifications(named: NSWindow.didEnterFullScreenNotification, object: main) {
                        break
                    }
                    guard !Task.isCancelled else { return }
                }
                openSettings()
            }
            // Changes between light and dark every few seconds, to look at the change.
            if ProcessInfo.processInfo.arguments.contains("-AkaruiToggleTheme") {
                while state.startup != .ready {
                    try? await Task.sleep(for: .milliseconds(200))
                }
                var isDark = state.appearance?.colorScheme == .dark
                while !Task.isCancelled {
                    try? await Task.sleep(for: .seconds(4))
                    isDark.toggle()
                    _ = try? await state.changeSetting(group: "appearance", key: "colorMode", value: .string(isDark ? "dark" : "light"))
                }
            }
        }
        #else
        content
        #endif
    }
}

/// The Settings window, in the learner's palette like the main window.
private struct SettingsWindow: View {
    @Environment(AppState.self) private var state

    var body: some View {
        Group {
            if let appearance = state.appearance {
                SettingsPage()
                    .environment(\.akarui, appearance)
                    .preferredColorScheme(appearance.colorScheme)
                    .tint(appearance.colors.controlTint)
            } else {
                Text("Getting ready…").foregroundStyle(.secondary).padding(40)
            }
        }
        .frame(width: 715)
        .frame(minHeight: 480, idealHeight: 620, maxHeight: .infinity)
    }
}
#endif
