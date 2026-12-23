import SwiftUI

@main
struct AkaruiApp: App {
    @State private var state = AppState()
    @State private var navigator = Navigator()

    var body: some Scene {
        WindowGroup {
            RootView()
                .environment(state)
                .environment(navigator)
        }
        #if os(macOS)
        .defaultSize(width: 1100, height: 780)
        .commands { StudyCommands(navigator: navigator) }
        #endif
    }
}

#if os(macOS)
/// The menu bar: Start Learning and the pages, with the shortcuts a Mac user expects.
struct StudyCommands: Commands {
    let navigator: Navigator

    var body: some Commands {
        CommandMenu("Study") {
            Button("Start Learning") { navigator.startSession() }
                .keyboardShortcut(.return, modifiers: .command)

            Divider()

            ForEach(AppPage.allCases) { page in
                Button(page.title) { navigator.page = page }
                    .keyboardShortcut(KeyEquivalent(Character(String(page.rawValue + 1))), modifiers: .command)
            }
        }
    }
}
#endif
