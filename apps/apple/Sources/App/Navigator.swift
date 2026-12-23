import Observation
import SwiftUI

/// The four pages, in the order of the tab bar. A later page slides in from the trailing side.
enum AppPage: Int, CaseIterable, Identifiable, Hashable {
    case learn
    case cards
    case progress
    case settings

    var id: Int { rawValue }

    var title: String {
        switch self {
        case .learn: return "Learn"
        case .cards: return "Cards"
        case .progress: return "Progress"
        case .settings: return "Settings"
        }
    }

    var systemImage: String? {
        switch self {
        case .learn: return "graduationcap"
        case .cards: return nil
        case .progress: return "chart.line.uptrend.xyaxis"
        case .settings: return "gearshape"
        }
    }
}

/// A study session over everything, optionally of chosen characters only.
struct StudyRequest: Identifiable, Equatable {
    let id = UUID()
    let onlySymbols: [String]?
}

/// What views may ask of the app shell, the same on every platform (see INavigator on the desktop).
@MainActor
@Observable
final class Navigator {
    var page: AppPage = .learn {
        didSet { remember(movingFrom: oldValue) }
    }

    var study: StudyRequest?
    var openCharacter: String?

    /// Which way the last page change went, so the new page slides in from that side.
    private(set) var movedForward = true

    func showLearn() {
        study = nil
        page = .learn
    }

    func startSession(onlySymbols: [String]? = nil) {
        openCharacter = nil
        study = StudyRequest(onlySymbols: onlySymbols)
    }

    func closeSession() {
        study = nil
    }

    func open(character symbol: String) {
        openCharacter = symbol
    }

    private func remember(movingFrom previousPage: AppPage) {
        movedForward = page.rawValue >= previousPage.rawValue
    }
}

/// Slides a page in from the side the learner moved towards whenever it becomes the shown page.
struct SlidesInWhenShown: ViewModifier {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let page: AppPage
    @State private var offset: CGFloat = 0
    @State private var opacity: Double = 1

    func body(content: Content) -> some View {
        content
            .offset(x: offset)
            .opacity(opacity)
            .onChange(of: navigator.page) { _, shownPage in
                if shownPage == page {
                    slideIn()
                }
            }
    }

    private func slideIn() {
        guard akarui.usesAnimations else {
            return
        }

        offset = navigator.movedForward ? 48 : -48
        opacity = 0

        withAnimation(.easeOut(duration: 0.24)) {
            offset = 0
            opacity = 1
        }
    }
}

extension View {
    func slidesInWhenShown(_ page: AppPage) -> some View {
        modifier(SlidesInWhenShown(page: page))
    }
}
