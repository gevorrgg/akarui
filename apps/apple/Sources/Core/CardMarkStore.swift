import Foundation
import Observation

/// A shared view of optimistic edits. Never replace a session step or a drawing to refresh its marks.
/// The queue belongs to the app, so navigating away from a question cannot cancel its last edit.
@MainActor @Observable
final class CardMarkStore {
    struct Edit: Sendable {
        let id: String
        let field: CardMark.Field
        let value: Bool
    }

    private var confirmed: [String: CardMark] = [:]
    @ObservationIgnored private var lastEditByTarget: [String: Int] = [:]
    private var pending: [Edit] = []
    @ObservationIgnored private var writer: Task<Void, Never>?
    private(set) var revision = 0
    private(set) var externalRevision = 0
    private(set) var difficultyRevision = 0

    /// Replay pending fields separately: if saving one fails, a later bookmark must not
    /// accidentally restore the failed flag, even when the two taps were milliseconds apart.
    func current(_ initial: CardMark) -> CardMark {
        var mark = confirmed[initial.id] ?? initial
        for edit in pending where edit.id == mark.id {
            mark[edit.field] = edit.value
        }
        return mark
    }

    func toggle(_ field: CardMark.Field, on initial: CardMark,
                save: @escaping @MainActor (Edit) async throws -> CardMark,
                report: @escaping @MainActor (Error) -> Void) {
        let value = !current(initial)[field]
        pending.append(Edit(id: initial.id, field: field, value: value))
        guard writer == nil else { return }

        writer = Task {
            while let edit = pending.first {
                do {
                    confirmed[edit.id] = try await save(edit)
                    revision += 1
                    if edit.field == .difficult { difficultyRevision += 1 }
                    lastEditByTarget[edit.id] = revision
                } catch {
                    report(error)
                }
                pending.removeFirst()
            }
            writer = nil
        }
    }

    /// A newly launched collection practice or sync must include all preceding taps.
    func finishWriting() async {
        await writer?.value
    }

    /// A real review may retire a flag. Prefer the new engine snapshot over any older
    /// confirmed tap, but never over a tap the learner made while the answer was judged.
    func acceptReview(_ mark: CardMark?, since revisionBeforeReview: Int) {
        // Match can retire several flags at once. A tap on another result in the
        // same set must not discard the rest of this review's confirmations.
        guard let mark, (lastEditByTarget[mark.id] ?? 0) <= revisionBeforeReview,
              confirmed[mark.id] != mark else { return }
        confirmed[mark.id] = mark
    }

    /// A sync, restore or erase can change the state of an already open card. Only visible
    /// mark controls need to resolve their stale snapshots; never materialize the dictionary.
    func invalidate() {
        confirmed.removeAll()
        lastEditByTarget.removeAll()
        externalRevision += 1
    }

    func refreshIfNeeded(_ initial: CardMark, using engine: EngineConnection) async throws {
        guard externalRevision > 0, confirmed[initial.id] == nil else { return }
        let lookup = try await engine.send("marks.get", ["id": .string(initial.id)], as: MarkLookup.self)
        guard !Task.isCancelled, let mark = lookup.mark, confirmed[initial.id] == nil else { return }
        confirmed[initial.id] = mark
    }
}

extension AppState {
    /// Persist just this field. The command returns only after the native SQLite transaction.
    func toggleMark(_ field: CardMark.Field, on mark: CardMark) {
        marks.toggle(field, on: mark) { edit in
            let request: [String: JSONValue] = [
                "id": .string(edit.id), "field": .string(edit.field.rawValue), "value": .bool(edit.value)
            ]
            return try await self.engine.send("marks.set", request, as: CardMark.self)
        } report: { error in
            self.report(error, while: "Saving a card mark")
        }
    }
}
