import SwiftUI

/// The window: the opening message until the engine is ready, then the pages under the system tab
/// bar (Liquid Glass where the system has it; the content itself stays flat), with a study session
/// sliding over everything when one is running.
struct RootView: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.colorScheme) private var deviceColorScheme
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        Group {
            if let appearance = state.appearance {
                shell
                    .environment(\.akarui, appearance)
                    .preferredColorScheme(appearance.colorScheme)
                    .tint(appearance.colors.accent)
                    .animation(appearance.animation(.easeInOut(duration: 0.32)), value: appearance)
            } else {
                OpeningView(startup: state.startup)
            }
        }
        .task {
            await state.start(deviceColorScheme: deviceColorScheme)
            try? await state.syncIfConfigured()
        }
        .onChange(of: deviceColorScheme) { _, colorScheme in
            state.useDeviceColorScheme(colorScheme)
        }
        .onChange(of: scenePhase) { _, phase in
            syncWhenLeaving(phase)
        }
    }

    private var shell: some View {
        @Bindable var navigator = navigator

        return ZStack {
            PagesView()

            if let study = navigator.study {
                SessionScreen(request: study)
                    .transition(.move(edge: .trailing).combined(with: .opacity))
                    .zIndex(1)
            }
        }
        .animation(state.appearance?.animation(.easeOut(duration: 0.28)), value: navigator.study)
        .sheet(item: $navigator.openCharacter.asIdentifiable) { item in
            CharacterSheet(symbol: item.value)
        }
    }

    /// Progress is written to the sync folder when the app goes to the background.
    private func syncWhenLeaving(_ phase: ScenePhase) {
        guard phase == .background, state.startup == .ready else {
            return
        }

        Task { try? await state.syncIfConfigured() }
    }
}

private struct PagesView: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui

    var body: some View {
        @Bindable var navigator = navigator

        TabView(selection: $navigator.page) {
            ForEach(AppPage.allCases) { page in
                Tab(value: page) {
                    pageContent(page)
                        .slidesInWhenShown(page)
                        .background(akarui.colors.page)
                } label: {
                    PageLabel(page: page)
                }
            }
        }
        .tabViewStyle(.sidebarAdaptable)
    }

    @ViewBuilder
    private func pageContent(_ page: AppPage) -> some View {
        switch page {
        case .learn: LearnPage()
        case .cards: CardsPage()
        case .progress: ProgressPage()
        case .settings: SettingsPage()
        }
    }
}

/// The cards page has 字, "character", for its icon: clearer than any abstract symbol.
private struct PageLabel: View {
    let page: AppPage

    var body: some View {
        if let systemImage = page.systemImage {
            Label(page.title, systemImage: systemImage)
        } else {
            Label {
                Text(page.title)
            } icon: {
                Text("字")
            }
        }
    }
}

/// Before the theme is known: a plain, calm page with the state of the opening.
private struct OpeningView: View {
    let startup: StartupState

    var body: some View {
        Text(message)
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
            .padding(32)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var message: String {
        if case .failed(let reason) = startup {
            return "Akarui could not start: \(reason)"
        }

        return "Getting ready…"
    }
}

/// A plain value made identifiable, for sheets driven by an optional string.
struct IdentifiableValue<Value: Hashable>: Identifiable {
    let value: Value
    var id: Value { value }
}

extension Binding where Value == String? {
    var asIdentifiable: Binding<IdentifiableValue<String>?> {
        Binding<IdentifiableValue<String>?>(
            get: { wrappedValue.map { IdentifiableValue(value: $0) } },
            set: { wrappedValue = $0?.value }
        )
    }
}
