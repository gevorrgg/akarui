import SwiftUI

/// The row of the Exercises list that opens the difficult cards, with the number of marked ones.
struct DifficultCardsSection: View {
    let repeats: RepeatsState

    var body: some View {
        FormSection(title: "") {
            NavigationLink(value: ExercisesRoute.difficultCards) {
                HStack(spacing: 10) {
                    ExerciseIcon.difficultCards
                    RowLabel(title: "Difficult cards", detail: "Repeated more often, and often missed")
                        .frame(maxWidth: .infinity, alignment: .leading)
                    Text("\(repeats.marked.count)")
                        .monospacedDigit()
                        .foregroundStyle(.secondary)
                }
            }
        }
    }
}

/// The difficult cards: those marked "Repeat more often", to practise now or to unmark, and those the
/// learner often misses, which the app suggests but never marks by itself.
struct DifficultCardsPage: View {
    @Environment(AppState.self) private var state
    let repeats: RepeatsState

    var body: some View {
        Form {
            MarkedCardsSection(cards: repeats.marked) { card in repeatMoreOften(card, false) }
            OftenMissedCardsSection(cards: repeats.suggested) { card in repeatMoreOften(card, true) }
        }
        .akaruiForm()
        .toolbarHaze()
        .pageTitle("Difficult cards")
    }

    private func repeatMoreOften(_ card: DifficultCard, _ isRepeated: Bool) {
        let request: [String: JSONValue] = ["symbol": .string(card.symbol), "isRepeated": .bool(isRepeated)]

        Task {
            await state.attempt("Changing how often \(card.symbol) is repeated") {
                _ = try await state.engine.send("character.repeat-often", request)
                try await state.reloadAfterProgressChange()
            }
        }
    }
}

private struct MarkedCardsSection: View {
    @Environment(Navigator.self) private var navigator
    let cards: [DifficultCard]
    let unmark: (DifficultCard) -> Void

    var body: some View {
        if cards.isEmpty {
            FormSection(title: "Repeat more often") {
                Text("No cards yet. Open a character you have met and switch on “Repeat more often”.")
                    .foregroundStyle(.secondary)
            }
        } else {
            FormSection(title: "Repeat more often", footer: "These cards come back about twice as often.") {
                LaunchRow(icon: .difficultCards, title: "Practise these now", detail: "A session of only these cards", badge: nil) {
                    navigator.startSession(onlySymbols: cards.map(\.symbol))
                }

                ForEach(cards) { card in
                    DifficultCardRow(card: card, buttonLabel: "Remove") { unmark(card) }
                }
            }
        }
    }
}

private struct OftenMissedCardsSection: View {
    let cards: [DifficultCard]
    let mark: (DifficultCard) -> Void

    var body: some View {
        FormSection(title: "You often miss these") {
            if cards.isEmpty {
                Text("Nothing here right now.")
                    .foregroundStyle(.secondary)
            }

            ForEach(cards) { card in
                DifficultCardRow(card: card, buttonLabel: "Repeat more often") { mark(card) }
            }
        }
    }
}

/// One card: pressed, it opens; the button at its end marks or unmarks it.
private struct DifficultCardRow: View {
    @Environment(Navigator.self) private var navigator
    let card: DifficultCard
    let buttonLabel: String
    let changeMark: () -> Void

    var body: some View {
        HStack(spacing: 10) {
            Button {
                navigator.open(character: card.symbol)
            } label: {
                HStack(spacing: 12) {
                    JapaneseText(card.symbol, size: 30)
                    RowLabel(title: card.meaning, detail: card.missText)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(HoverRowStyle())
            .accessibilityHint("Opens the card")

            Button(buttonLabel, action: changeMark)
                .buttonStyle(.borderless)
                .fixedSize()
                .accessibilityLabel("\(buttonLabel): \(card.symbol)")
        }
    }
}
