import SwiftUI

/// A magnifying glass that grows into a search field when clicked or tapped (or with ⌘F), and
/// shrinks back when the learner clicks or taps anywhere else, or presses Esc. A search still typed
/// in keeps filtering while the field is closed, and the magnifying glass is then tinted to show it.
struct ExpandingSearchField: View {
    static let openWidth: CGFloat = 240
    /// As wide as it is tall, so that closed it is a circle.
    static let closedWidth: CGFloat = 38
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    @Environment(\.akarui) private var akarui
    @Binding var text: String
    let prompt: String
    @Binding var isOpen: Bool
    let expandedWidth: CGFloat
    /// Grows by one with each tap elsewhere on the page (iPad), which closes the search.
    var closeRequests = 0
    @ScaledMetric(relativeTo: .body) private var scaledHeight: CGFloat = 38
    private var fieldHeight: CGFloat {
        #if os(iOS)
        isOpen ? max(Self.closedWidth, scaledHeight) : Self.closedWidth
        #else
        Self.closedWidth
        #endif
    }

    /// A short visible prompt in narrow title bars. Keep the full explanation for VoiceOver.
    private var usesShortPrompt: Bool {
        #if os(iOS)
        // At larger text sizes the full prompt can be wider even than an iPad field.
        let font = UIFont.preferredFont(forTextStyle: .body)
        let textWidth = (prompt as NSString).size(withAttributes: [.font: font]).width
        return textWidth + Self.closedWidth + 16 > expandedWidth
        #else
        return expandedWidth < Self.openWidth
        #endif
    }
    private var fieldMotion: Animation? { reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.18)) }
    #if os(macOS)
    @State private var clicksOutside = ClicksOutsideWatcher()
    @State private var focusRequest = 0
    #else
    @FocusState private var isFocused: Bool
    #endif

    var body: some View {
        // The same views open and closed: only the width and the field's opacity change, in one
        // animation, so the capsule grows smoothly instead of being rebuilt.
        HStack(spacing: 0) {
            magnifyingGlass
            textField.padding(.trailing, isClearButtonShown ? 0 : 12)
            if isClearButtonShown { clearButton }
        }
        .frame(width: isOpen ? expandedWidth : Self.closedWidth, height: fieldHeight, alignment: .leading)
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
        .onAppear {
            if isOpen {
                startWatchingClicksOutside()
                #if os(iOS)
                isFocused = true
                #endif
            }
        }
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
        #if os(macOS)
        ToolbarSearchEditor(text: $text, prompt: prompt, placeholder: usesShortPrompt ? "Search" : prompt,
                            isOpen: isOpen, focusRequest: focusRequest, cancel: clearAndClose)
            .opacity(isOpen ? 1 : 0)
            .accessibilityHidden(!isOpen)
        #else
        TextField(prompt, text: $text, prompt: usesShortPrompt ? Text("Search") : nil)
            .accessibilityLabel(prompt)
            .textFieldStyle(.plain)
            .autocorrectionDisabled()
            .focused($isFocused)
            .submitLabel(.search)
            .opacity(isOpen ? 1 : 0)
            .disabled(!isOpen)
            .accessibilityHidden(!isOpen)
        #endif
    }

    private var isClearButtonShown: Bool { isOpen && !text.isEmpty }

    private var clearButton: some View {
        Button(action: clearAndClose) {
            Image(systemName: "xmark.circle.fill").foregroundStyle(.secondary)
        }
        .buttonStyle(.plain)
        .padding(.trailing, 10)
        .help("Clear")
        .accessibilityLabel("Clear the search")
    }

    private var tooltip: String {
        if isOpen {
            return ""
        }
        return text.isEmpty ? "Search (⌘F)" : "Searching “\(text)”"
    }

    // MARK: - Opening and closing

    private func open() {
        #if os(macOS)
        focusRequest += 1
        withAnimation(fieldMotion) { isOpen = true }
        startWatchingClicksOutside()
        #else
        withAnimation(fieldMotion) { isOpen = true }
        isFocused = true
        #endif
    }

    private func clearAndClose() {
        text = ""
        close()
    }

    private func close() {
        #if os(iOS)
        isFocused = false
        #endif
        stopWatchingClicksOutside()
        withAnimation(fieldMotion) { isOpen = false }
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
                if !fieldLocation.contains(event) && !fieldLocation.isResizing(event) {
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

    /// A window edge or a split-view divider is not a click on the page.
    func isResizing(_ event: NSEvent) -> Bool {
        guard let window = view?.window, event.window === window, let content = window.contentView else { return false }
        let point = content.convert(event.locationInWindow, from: nil)
        if !content.bounds.insetBy(dx: 6, dy: 6).contains(point) { return true }
        return content.hitTest(point) is NSSplitView
    }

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
