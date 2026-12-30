import SwiftUI

/// The window's content, from start to finish:
/// - the system launch artwork on mobile, or a status message on Mac, until the first page is ready;
/// - then the pages under the system's tab bar or sidebar (Liquid Glass where the system has it;
///   the pages themselves stay flat);
/// - and a study session sliding over everything while one runs.
///
/// It also starts the app, follows the device's light or dark setting, and syncs progress when the
/// app goes to the background.
struct RootView: View {
    @Environment(AppState.self) private var state
    #if os(iOS)
    @Environment(Navigator.self) private var navigator
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #endif
    /// Not the environment's colour scheme: that follows the theme the app chose, so after Light or
    /// Dark, Like my device kept the app in it until something else changed.
    @State private var device = DeviceColorScheme()
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        Group {
            #if os(iOS)
            ZStack {
                if case .failed = state.startup {
                    OpeningMessage(startup: state.startup)
                } else if state.startup == .ready, let appearance = state.appearance {
                    application(appearance)
                        .transition(.identity)
                }
                if state.startup == .opening {
                    MobileLaunchScreen(colorMode: state.preferences.launchColorMode)
                        .ignoresSafeArea()
                        .accessibilityHidden(true)
                        .transition(.opacity)
                        .zIndex(1)
                }
            }
            .animation(reduceMotion ? nil : state.appearance?.animation(.easeOut(duration: 0.16)), value: state.startup)
            #else
            if let appearance = state.appearance {
                application(appearance)
            } else {
                OpeningMessage(startup: state.startup)
            }
            #endif
        }
        .task {
            device.startFollowing()
            #if os(iOS)
            await state.start(deviceColorScheme: device.colorScheme, initialPage: navigator.page)
            guard state.startup == .ready else { return }
            #else
            await state.start(deviceColorScheme: device.colorScheme)
            #endif
            await state.syncInBackground()
        }
        .onChange(of: device.colorScheme) { _, colorScheme in
            state.useDeviceColorScheme(colorScheme)
        }
        .onChange(of: scenePhase) { _, phase in
            if phase == .active && state.startup == .ready {
                state.refreshStudyDay()
                state.engine.refreshWidgetDecks()
            }
            syncWhenGoingToBackground(phase)
        }
        .onReceive(NotificationCenter.default.publisher(for: .NSCalendarDayChanged)) { _ in
            state.refreshStudyDay()
        }
    }

    private func application(_ appearance: AkaruiAppearance) -> some View {
        #if os(iOS)
        let theme = MobileThemeCrossfade(
            appearance: appearance, followsDevice: state.settings?.appearance.colorMode == "device",
            reduceMotion: reduceMotion
        )
        #endif
        return AppShell()
            .environment(\.akarui, appearance)
            #if os(iOS)
            .preferredColorScheme(theme.preferredColorScheme)
            .background(theme)
            #else
            .preferredColorScheme(appearance.colorScheme)
            #endif
            .tint(appearance.colors.controlTint)
            .animation(appearance.animation(.easeInOut(duration: 0.32)), value: appearance)
            #if os(iOS)
            // Keep layout animations, but never interpolate controls under the window fade.
            .transaction(value: appearance.colors) { transaction in
                transaction.animation = nil
                transaction.disablesAnimations = true
            }
            #endif
    }

    /// Progress is written to the sync folder when the app goes to the background.
    private func syncWhenGoingToBackground(_ phase: ScenePhase) {
        guard phase == .background, state.startup == .ready else {
            return
        }
        Task { await state.syncInBackground() }
    }
}

/// The pages, with a study session over them while one runs, a character sheet when one is opened
/// from anywhere, and an alert when something did not work.
private struct AppShell: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator

    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    private var isStudying: Bool { navigator.study != nil }

    var body: some View {
        @Bindable var navigator = navigator

        ZStack {
            // While a session runs it is the whole screen, also for VoiceOver and the keyboard.
            PagesTabView(state: state)
                .accessibilityHidden(isStudying)
                .disabled(isStudying)
                .environment(\.isCoveredBySession, isStudying)

            if let study = navigator.study {
                SessionScreen(request: study)
                    .transition(reduceMotion ? .opacity : .move(edge: .trailing).combined(with: .opacity))
                    .zIndex(1)
                    .accessibilityAddTraits(.isModal)
            }
        }
        .animation(state.appearance?.animation(.easeOut(duration: reduceMotion ? 0.12 : 0.28)), value: navigator.study)
        .onChange(of: isStudying) { _, isStudying in
            if !isStudying {
                Task {
                    // A successful review can retire a difficult flag without a manual tap.
                    await state.marks.finishWriting()
                    state.marks.invalidate()
                    await state.attempt("Refreshing the study plan") { try await state.reloadAfterProgressChange() }
                }
            }
        }
        .sheet(item: $navigator.openCharacter.asIdentifiable) { character in
            CharacterSheet(symbol: character.value)
        }
        .problemAlert()
    }
}

private extension View {
    /// Shows "… did not work" with the reason whenever the app records a problem.
    func problemAlert() -> some View {
        modifier(ProblemAlert())
    }
}

private struct ProblemAlert: ViewModifier {
    @Environment(AppState.self) private var state

    private var title: String {
        state.problem.map { "\($0.action) did not work" } ?? ""
    }

    private var isShown: Binding<Bool> {
        Binding(get: { state.problem != nil }, set: { isShown in if !isShown { state.problem = nil } })
    }

    func body(content: Content) -> some View {
        content.alert(title, isPresented: isShown, presenting: state.problem) { _ in
            Button("OK", role: .cancel) {}
        } message: { problem in
            Text(problem.reason)
        }
    }
}

/// Before the theme is known: a plain, calm page saying how the opening goes.
private struct OpeningMessage: View {
    let startup: StartupState

    private var message: String {
        if case .failed(let reason) = startup {
            return "Akarui could not start: \(reason)"
        }
        return "Getting ready…"
    }

    var body: some View {
        Text(message)
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
            .padding(32)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

/// A plain value made identifiable, for sheets driven by an optional value.
struct IdentifiableValue<Value: Hashable>: Identifiable {
    let value: Value
    var id: Value { value }
}

extension Binding where Value == String? {
    /// The optional string as an optional identifiable value, as `.sheet(item:)` needs it.
    var asIdentifiable: Binding<IdentifiableValue<String>?> {
        Binding<IdentifiableValue<String>?>(
            get: { wrappedValue.map { IdentifiableValue(value: $0) } },
            set: { wrappedValue = $0?.value }
        )
    }
}
