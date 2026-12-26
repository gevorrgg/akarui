# How Akarui is built

## One engine, native interfaces

```
                ┌─────────────────────── engine/ (TypeScript) ──────────────────────┐
                │ core/       memory model (FSRS-5), settings, statistics, strokes  │
                │ exercises/  questions/  training/   exercises, judging, sessions   │
                │ interface/  one JSON command interface over all of it             │
                └───────────────┬───────────────────────────────────────────────────┘
                                │ npm run engine
                    engine-dist/akarui-engine.js
              ┌─────────────┬───┴──────────┬──────────────┐
           Jint          Jint          QuickJS      JavaScriptCore
         Windows        Linux         Android        iOS, macOS
         WinUI 3     GTK 4/Adw       Compose          SwiftUI
```

The learning logic exists once. Every app loads the same bundle into its platform's JavaScript engine
and talks to it through one function: `handle(requestJson)` returns `responseJson`. The engine never
reads the clock, touches files or opens a database:

- every request carries the time as `now`, so the engine is deterministic and testable;
- it reads content through the host (`readContent(fileName)`), one JLPT level at a time;
- it reports every change to progress in the response (`changes`), and the app saves them in one
  transaction before it shows the result. A failed request reports no changes, so nothing half-done
  is ever saved.

The commands are listed in [spec/ENGINE-PROTOCOL.md](../spec/ENGINE-PROTOCOL.md). `spec/vectors/`
holds a recorded study scenario that every platform's tests replay, so a difference between the
JavaScript engines would show up as a failing test.

### Inside the engine

`engine/interface/Engine.ts` only parses requests and dispatches them. The commands live in
`engine/interface/commands/`, one file per group: `home`, `session` (with `sessionPresentation`),
`drawing`, `characters`, `repeats`, `statistics`, `settings`, `data` (backups, erase, sync) and `text`. What
they share (the content library, the learner, the running session and drawing) is the
`EngineContext`.

What to teach, and when, is `engine/training/`; the plan itself is described in [LEARNING.md](LEARNING.md):

| File | Decides |
| --- | --- |
| `learningPlan.ts` | the thresholds, and which exercises are core |
| `StudyAgenda.ts` | what could be practised now: the stage and urgency of every memory |
| `NewMaterial.ts` | which new characters and words a session brings |
| `SessionPlan.ts` | the kinds of exercise, their blocks and sizes |
| `QuestionPicker.ts` | the next question of one kind |
| `Session.ts` | the flow: cards, blocks, asking again |
| `answerReviews.ts` | the rating of an answer and which memories it counts for |

`tools/simulation/` studies 90 simulated days with the engine to find piled-up reviews.

## Progress and content are separate

Content is generated from open dictionaries by `tools/` into `public/content/` and can be rebuilt or
updated without touching anyone's progress. Progress is stored by each platform in the same four
tables:

| Table | Holds |
| --- | --- |
| `characters` | one row per character: the memory of each skill, readings chosen, notes |
| `words` | one row per word that was shown: when, how well it is read or, for everyday kana words, understood |
| `general` | settings, session types, daily activity, characters marked "Repeat more often" |
| `reviews` | every answer ever given, for statistics, backups and sync |

Data versions are migrated by the engine
(`DATA_VERSION` in `engine/core/learnerData.ts`); each platform's database has its own schema version.

The reading library is content too, but too large to pass through the engine: `tools/reading/`
builds it into one SQLite pack that the Mac app opens read-only, and the engine only says what the
learner knows (`reading.profile`). See [READING.md](READING.md).

## Sync without an account

Each device writes one file, `<device>.akarui-sync.json`, to a folder chosen by the learner and shared
by any sync service (iCloud Drive, OneDrive, Google Drive, Syncthing, Nextcloud…). On sync, the app
reads the other devices' files, the engine merges them (`sync.merge`), and the app writes its own file
back. The merge gives the same result on every device and merging twice changes nothing.

## Interfaces

Each app follows its platform's conventions and the same design tokens (`spec/design-tokens.json`):
palettes, typography sizes, drawing canvas sizes and corner radii. Calm, flat surfaces; the system's
own materials only where the platform provides them (Mica on Windows, Liquid Glass bars on Apple).

| Concern | Windows | Linux | Android | Apple |
| --- | --- | --- | --- | --- |
| Engine host | `Akarui.Shared/EngineConnection.cs` | same | `engine/EngineConnection.kt` | `Core/EngineConnection.swift` |
| Progress | SQLite (`ProgressDatabase.cs`) | same | Room | SQLite |
| Recorded voices | `Akarui.Shared/Speech/RecordedVoices.cs` | same | `audio/RecordedSpeech.kt` | `Core/RecordedSpeech.swift` |
| Other speech | Windows voices | Open JTalk | Android text-to-speech | AVSpeechSynthesizer |
| Session flow | `StudySession.cs` | same | `SessionController.kt` | `SessionController.swift` |

## The former name

The app was first called Fude. Backups written as Fude (`"app": "fude"`) can still be restored, also
backups from the former web app. The desktop apps move a `Fude` data folder to `Akarui` on their first start.
