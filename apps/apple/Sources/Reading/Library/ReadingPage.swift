import SwiftUI

/// A window keeps its last library query and viewport even when a reader
/// occupies the stack. ReadingState retains only that reader's active edition.
@MainActor @Observable
final class ReadingBrowser {
    let reading = ReadingState()
    var listing = ReadingLibraryList.Listing()
    var typedSearch = ""
    let viewport = PageViewport()
    #if os(iOS)
    let suggestionsViewport = PageViewport()
    #endif
    #if DEBUG
    @ObservationIgnored fileprivate var checkedLaunchText = false
    #endif
}

/// Quick Reading and Continue Reading share the library's search and filters.
struct ReadingPage: View {
    @Environment(Navigator.self) private var navigator
    @Bindable var browser: ReadingBrowser

    var body: some View {
        #if os(macOS)
        // Rebuilding hundreds of furigana and word gestures on every visit is
        // much slower than keeping the one open text with the other page roots.
        if case let .text(uid, hiraganaOnly) = navigator.readingPath.first {
            Reader(uid: uid, hiraganaOnly: hiraganaOnly, inLibrary: true) { [navigator] in
                navigator.push(.character($0), in: .reading)
            }
            .environment(browser.reading)
            .id(PageRoute.text(uid, hiraganaOnly: hiraganaOnly))
        } else {
            library
        }
        #else
        library
        #endif
    }

    private var library: some View {
        ReadingLibraryList(browser: browser) { uid, hiraganaOnly in
            navigator.push(.text(uid, hiraganaOnly: hiraganaOnly), in: .reading)
        }
        .environment(browser.reading)
        #if os(iOS)
        .pageTitle("Reading")
        #endif
        .pageHeader(title: "Reading", search: $browser.typedSearch, prompt: "Titles, authors, words, kanji")
    }
}

extension View {
    /// Keep the reader's knowledge up to date even when returning directly
    /// to an open document without presenting the library first.
    func readingLibrary(browser: ReadingBrowser, active: Bool) -> some View {
        modifier(ReadingLibraryLoader(browser: browser, active: active))
    }
}

private struct ReadingLibraryLoader: ViewModifier {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let browser: ReadingBrowser
    let active: Bool

    func body(content: Content) -> some View {
        content
            .onChange(of: navigator.readingPath.first) { previous, _ in
                if case .text = previous { browser.reading.closeDocument() }
            }
            .task(id: active) {
                guard active else { return }
                await browser.reading.open()
                #if DEBUG
                if !Task.isCancelled { openTextForChecks() }
                #endif
            }
            .task(id: active ? state.progressVersion : nil) {
                guard active else { return }
                await browser.reading.reloadProfile(from: state)
            }
    }

    #if DEBUG
    /// Launch into the requested document once, not every time the tab is revisited.
    private func openTextForChecks() {
        guard !browser.checkedLaunchText else { return }
        browser.checkedLaunchText = true
        if let uid = UserDefaults.standard.string(forKey: "AkaruiOpenReadingText"), navigator.readingPath.isEmpty {
            let hiraganaOnly = UserDefaults.standard.bool(forKey: "AkaruiHiraganaOnly")
            navigator.push(.text(uid, hiraganaOnly: hiraganaOnly), in: .reading)
        }
    }
    #endif
}

/// The sizes the Reading page's sections share.
enum ReadingPageLayout {
    static var usesMobileControls: Bool {
        #if os(iOS)
        true
        #else
        false
        #endif
    }

    /// The space between the page's sections (Quick Reading, Continue Reading, the library), less
    /// the list's own spacing where they sit in it.
    #if os(macOS)
    static let sectionSpacing: CGFloat = 32
    static let sectionFont = Font.librarySection
    static let pageMargin: CGFloat = 24
    #else
    static let sectionSpacing: CGFloat = 24
    static let sectionFont = Font.title3.bold()
    static let pageMargin: CGFloat = 16
    #endif
}
