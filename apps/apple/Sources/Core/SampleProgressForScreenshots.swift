#if DEBUG
import Foundation

/// In Debug builds, the launch argument `-AkaruiFreshProgress` with the environment variable
/// `AKARUI_SAMPLE_BACKUP=<path>` restores that backup when the app starts, into the scratch progress of
/// the run, so that screenshots show a learner with some history: 80 simulated days of N5 and N4
/// (`node tests/makeSampleBackup.ts <path>`). The learner's own progress is never touched: without a
/// scratch progress the variable is ignored. The path is not a launch argument because the Mac takes a
/// path among the arguments for a document to open, and then opens no main window.
enum SampleProgressForScreenshots {
    static func restoreIfAsked(into engine: EngineConnection) async throws {
        let usesScratchProgress = ProcessInfo.processInfo.arguments.contains("-AkaruiFreshProgress")
        guard usesScratchProgress, let backupPath = ProcessInfo.processInfo.environment["AKARUI_SAMPLE_BACKUP"] else {
            return
        }

        let backupText = try String(contentsOfFile: backupPath, encoding: .utf8)
        _ = try await engine.send("backup.import", ["text": .string(backupText)])
    }
}
#endif
