import SwiftUI

/// A magnifying glass that grows into a search field when clicked or tapped (or with ⌘F), and
/// shrinks back when the learner clicks or taps anywhere else, or presses Esc. A search still typed
/// in keeps filtering while the field is closed, and the magnifying glass is then tinted to show it.
struct ExpandingSearchField: View {
    static let openWidth: CGFloat = 240
    /// As wide as it is tall, so that closed it is a circle.
    static let closedWidth: CGFloat = 38
    private static let growAndShrinkAnimation = Animation.spring(duration: 0.42, bounce: 0.08)

    @Environment(\.akarui) private var akarui
    @Binding var text: String
    let prompt: String
    /// Grows by one with each tap elsewhere on the page (iPad), which closes the search.
    var closeRequests = 0
    @State private var isOpen = false
    #if os(macOS)
    @State private var clicksOutside = ClicksOutsideWatcher()
    #endif
    @FocusState private var isFocused: Bool

    var body: some View {
        // The same views open and closed: only the width and the field's opacity change, in one
        // animation, so the capsule grows smoothly instead of being rebuilt.
        HStack(spacing: 0) {
            magnifyingGlass
            textField
            clearButton
        }
        .frame(maxWidth: isOpen ? Self.openWidth : Self.closedWidth, minHeight: Self.closedWidth, maxHeight: Self.closedWidth, alignment: .leading)
        .clipShape(Capsule())
        .glassBackground(in: Capsule())
        #if os(macOS)
        .background(ViewLocationReader(location: clicksOutside.fieldLocation))
        #endif
        .onTapGesture {
            if !isOpen {
                open()
            }
        }
        .help(tooltip)
        .accessibilityElement(children: isOpen ? .contain : .ignore)
        .accessibilityLabel(isOpen ? "" : "Search")
        .accessibilityAddTraits(isOpen ? [] : .isButton)
        .accessibilityAction { open() }
        .background { CommandFShortcut(action: open) }
        .onDisappear(perform: stopWatchingClicksOutside)
        #if os(iOS)
        .onChange(of: closeRequests) {
            if isOpen { close() }
        }
        // The keyboard put away (Search, or the key that hides it) closes the field as a tap elsewhere does.
        .onChange(of: isFocused) { _, isFocused in
            if !isFocused && isOpen { close() }
        }
        #endif
    }

    // MARK: - Parts

    private var magnifyingGlass: some View {
        Image(systemName: "magnifyingglass")
            .foregroundStyle(magnifyingGlassStyle)
            .frame(width: Self.closedWidth, height: Self.closedWidth)
    }

    /// Tinted while closed with a search still typed in.
    private var magnifyingGlassStyle: AnyShapeStyle {
        if isOpen {
            return AnyShapeStyle(.secondary)
        }
        return text.isEmpty ? AnyShapeStyle(.primary) : AnyShapeStyle(akarui.colors.accent)
    }

    private var textField: some View {
        TextField(prompt, text: $text)
            .textFieldStyle(.plain)
            .autocorrectionDisabled()
            .focused($isFocused)
            #if os(macOS)
            .onExitCommand(perform: clearAndClose)
            #else
            .submitLabel(.search)
            #endif
            .opacity(isOpen ? 1 : 0)
            .disabled(!isOpen)
            .accessibilityHidden(!isOpen)
    }

    private var isClearButtonShown: Bool { isOpen && !text.isEmpty }

    private var clearButton: some View {
        Button(action: clearAndClose) {
            Image(systemName: "xmark.circle.fill").foregroundStyle(.secondary)
        }
        .buttonStyle(.plain)
        .padding(.trailing, 10)
        .opacity(isClearButtonShown ? 1 : 0)
        .allowsHitTesting(isClearButtonShown)
        .help("Clear")
        .accessibilityLabel("Clear the search")
        .accessibilityHidden(!isClearButtonShown)
    }

    private var tooltip: String {
        if isOpen {
            return ""
        }
        return text.isEmpty ? "Search (⌘F)" : "Searching “\(text)”"
    }

    // MARK: - Opening and closing

    private func open() {
        guard !isOpen else {
            isFocused = true
            return
        }

        withAnimation(Self.growAndShrinkAnimation) { isOpen = true }
        startWatchingClicksOutside()

        // Focus once the field has mostly grown, so the text cursor does not jump in while it moves.
        Task {
            try? await Task.sleep(for: .milliseconds(180))
            isFocused = true
        }
    }

    private func clearAndClose() {
        text = ""
        close()
    }

    private func close() {
        isFocused = false
        stopWatchingClicksOutside()
        withAnimation(Self.growAndShrinkAnimation) { isOpen = false }
    }

    /// On the Mac a click anywhere in the window outside the field closes it. On iPad the page's
    /// own tap does (`closeRequests`).
    private func startWatchingClicksOutside() {
        #if os(macOS)
        clicksOutside.start(whenClickedOutside: close)
        #endif
    }

    private func stopWatchingClicksOutside() {
        #if os(macOS)
        clicksOutside.stop()
        #endif
    }
}

/// An invisible button that gives ⌘F to the search, from anywhere on the page.
private struct CommandFShortcut: View {
    let action: () -> Void

    var body: some View {
        Button("Search", action: action)
            .keyboardShortcut("f")
            .hidden()
    }
}

#if os(macOS)
/// Watches the window's mouse clicks while the search is open, and tells when one lands outside it.
@MainActor
private final class ClicksOutsideWatcher {
    let fieldLocation = ViewLocation()
    private var eventMonitor: Any?

    func start(whenClickedOutside close: @escaping () -> Void) {
        guard eventMonitor == nil else {
            return
        }

        let fieldLocation = fieldLocation
        eventMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { event in
            MainActor.assumeIsolated {
                if !fieldLocation.contains(event) {
                    close()
                }
            }
            return event
        }
    }

    func stop() {
        if let eventMonitor {
            NSEvent.removeMonitor(eventMonitor)
        }
        eventMonitor = nil
    }
}

/// Where a SwiftUI view sits in its window, so a click can be told to be inside or outside it.
@MainActor
private final class ViewLocation {
    weak var view: NSView?

    func contains(_ event: NSEvent) -> Bool {
        guard let view, let window = view.window, event.window === window else {
            return false
        }
        return view.convert(view.bounds, to: nil).contains(event.locationInWindow)
    }
}

/// An empty AppKit view placed behind the SwiftUI view, to learn where that view is.
private struct ViewLocationReader: NSViewRepresentable {
    let location: ViewLocation

    func makeNSView(context: Context) -> NSView {
        let view = NSView()
        location.view = view
        return view
    }

    func updateNSView(_ view: NSView, context: Context) {
        location.view = view
    }
}
#endif
