import Foundation
import Observation

/// One study session, step by step, as on every other Akarui: the engine decides what comes next; this
/// keeps the step on screen, times the answer and plays what should be heard.
@MainActor
@Observable
final class SessionController {
    private(set) var step: SessionStep?
    private(set) var feedback: Feedback?
    private(set) var isBusy = false
    private(set) var failure: String?

    @ObservationIgnored private let state: AppState
    @ObservationIgnored private var questionShownAt = Date()
    @ObservationIgnored private var pendingIntroduction: SessionStep?

    /// Start from the visible card, not the engine reply. A departing view can
    /// remain mounted while another card is entering the session.
    func introductionAppeared(_ card: SessionStep) async {
        guard let delay = card.speakAfterMs, let text = card.speakNow, pendingIntroduction == card else { return }
        do {
            try await Task.sleep(for: .milliseconds(delay))
        } catch { return }
        guard !Task.isCancelled, pendingIntroduction == card, let sound = state.settings?.sound else { return }
        pendingIntroduction = nil
        state.speech.speak(text, speed: sound.speed, repetitions: 1, voiceName: sound.voiceName)
    }

    var replayIntroduction: ((String) -> Void)? {
        guard state.speech.isAvailable else { return nil }
        return { [weak self] text in
            guard let self, !isBusy else { return }
            pendingIntroduction = nil
            state.speak(text)
        }
    }

    init(state: AppState) {
        self.state = state
    }

    func start(onlySymbols: [String]?, focus: SessionFocus? = nil) async {
        let symbols = onlySymbols.map { JSONValue($0) } ?? .null
        let request = (focus?.request ?? [:]).merging(["symbols": symbols]) { _, symbols in symbols }
        await show { try await self.state.engine.send("session.start", request, as: SessionStep.self) }
    }

    /// Goes on after a new card or an answer.
    ///
    /// - Parameter wasRight: The learner says that a typed answer judged wrong was right after all.
    func goOn(wasRight: Bool = false) async {
        let request: [String: JSONValue] = wasRight ? ["wasRight": true] : [:]
        await show { try await self.state.engine.send("session.continue", request, as: SessionStep.self) }
    }

    func markAsKnown(_ visibleStep: SessionStep) async {
        guard step == visibleStep, feedback == nil else { return }
        await show { try await self.state.engine.send("session.mark-known", as: SessionStep.self) }
    }

    /// A timer or writing pad can finish while its question is sliding out after a skip.
    func answer(_ answer: JSONValue, for visibleStep: SessionStep) async {
        guard step == visibleStep else { return }
        await judge(answer, hasGivenUp: false)
    }

    func giveUp(_ visibleStep: SessionStep) async {
        guard step == visibleStep else { return }
        await judge(.null, hasGivenUp: true)
    }

    /// Ends the session early; the engine answers with a summary when there is something to sum up.
    func close() async -> SessionStep? {
        stop()
        await state.marks.finishWriting()
        let closingStep = try? await state.engine.send("session.close", as: SessionStep.self)

        guard let closingStep, closingStep.isSummary else {
            return nil
        }

        step = closingStep
        feedback = nil

        return closingStep
    }

    func stop() {
        pendingIntroduction = nil
        state.speech.stop()
    }

    private func judge(_ answer: JSONValue, hasGivenUp: Bool) async {
        let isAlreadyJudged = feedback != nil

        if isBusy || isAlreadyJudged {
            return
        }

        isBusy = true
        defer { isBusy = false }

        let milliseconds = Date().timeIntervalSince(questionShownAt) * 1000
        let request: [String: JSONValue] = ["answer": answer, "hasGivenUp": .bool(hasGivenUp), "milliseconds": .number(milliseconds.rounded())]

        do {
            // Capture response time first, but honour a flag tapped just before the answer.
            await state.marks.finishWriting()
            let revision = state.marks.revision
            let judged = try await state.engine.send("session.answer", request, as: Feedback.self)
            state.marks.acceptReview(judged.mark, since: revision)
            for target in judged.markedTargets {
                state.marks.acceptReview(target.mark, since: revision)
            }
            feedback = judged
            state.playEffect(judged.soundEffect)
            if let speech = judged.speakNow { state.speak(speech) }
        } catch {
            failure = error.localizedDescription
        }
    }

    private func show(_ next: @escaping () async throws -> SessionStep) async {
        guard !isBusy else { return }
        stop()
        isBusy = true
        defer { isBusy = false }

        do {
            await state.marks.finishWriting()
            let nextStep = try await next()
            pendingIntroduction = nextStep.speakAfterMs == nil ? nil : nextStep
            feedback = nil
            failure = nil
            step = nextStep
            questionShownAt = Date()
            // Only the engine chooses what to pronounce. A listening prompt is required
            // even with autoplay off; rebuilding a question view must never replay it.
            if nextStep.speakAfterMs == nil, let speech = nextStep.speakNow { state.speak(speech) }
        } catch {
            failure = error.localizedDescription
        }
    }
}
