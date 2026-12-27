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

The engine has three entry paths sharing the same step and answer protocol. Ordinary sessions
plan reviews and introductions. Quick Practice supplies a focused profile or a word-only queue;
neither overwrites the saved course. The engine projects saved pins onto four slots; clients
edit their draft against the returned catalogue and defaults, persisting it only on Done.
Cards exams snapshot the visible category and use a finite
assessment plan with separate history. Only learning paths write FSRS reviews. Reading still
owns its offline SQLite pack: it passes selected spellings to the engine, never the entire book.

The content build also creates a lazy character search index and a compact spelling list.
They let Cards search every level and Progress measure coverage without parsing all dictionary
entries or expanding the active study pool. Old content packs fall back to the full scan.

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
`drawing`, `characters`, `marks`, `collections`, `reading`, `repeats`, `statistics`, `settings`, `data` (backups, erase, sync) and `text`. What
they share (the content library, the learner, the running session and drawing) is the
`EngineContext`.

What to teach, and when, is `engine/training/`; the plan itself is described in [LEARNING.md](LEARNING.md):

| File | Decides |
| --- | --- |
| `learningPlan.ts` | the thresholds, and which exercises are core |
| `StudyAgenda.ts` | what could be practised now: the stage and urgency of every memory |
| `studyRoute.ts` | which alphabet a new learner studies, and when to move on without changing any card's memory |
| `NewMaterial.ts` | which new characters and words a session brings |
| `../content/kanaRows.ts` | one chart per alphabet: 26 rows for content and Cards, grouped into 17 families for Lessons and the training plan |
| `IntroductionRound.ts`, `introductionDrawing.ts`, `introductionQuestions.ts` | trace, write from memory and choose for each new card, then match the set, apart from graded reviews |
| `SessionPlan.ts` | the kinds of exercise, their blocks and sizes |
| `QuestionPicker.ts` | the next question of one kind |
| `Session.ts` | the flow: cards, blocks, asking again |
| `answerReviews.ts` | the rating of an answer and which memories it counts for |

`tools/simulation/` studies 90 simulated days with the engine to find piled-up reviews.

The library pages are read-only presentations, not a second study plan. `decks` returns the
editor text and lessons for one script. `engine/interface/commands/customLessons.ts` parses
symbols for creation and editing, including complete combined kana. Native clients send text
to the engine and launch the returned array of symbols rather than splitting strings themselves.
Clients can reuse decoded catalogue pages across tab changes, invalidating them on progress,
settings and lesson changes. Neither a cache hit nor a search selects a study script.

## Progress and content are separate

Content is generated from open dictionaries by `tools/` into `public/content/` and can be rebuilt or
updated without touching anyone's progress. Progress is stored by each platform in the same four
tables:

| Table | Holds |
| --- | --- |
| `characters` | one row per character: introduction and learning dates, and the memory of each skill |
| `words` | one row per word that was shown: when, how well it is read or, for everyday kana words, understood |
| `general` | settings, session types, practice pins, exam preferences and completed attempts, lessons, daily activity, notes, preferred readings, character and word flags, bookmarks and sync edit times |
| `reviews` | skill reviews for statistics, backups and sync; one answer can produce several rows |

Data versions are migrated by the engine
(`DATA_VERSION` in `engine/core/learnerData.ts`); each platform's database has its own schema version.

Personal marks live outside character and word memories, so saving something never creates a
progress row. The engine resolves each target, including the canonical dictionary spelling of
a word. A native tap changes just the controls. The engine connection serializes writes with the
session and applies the general-data change in its normal transaction. If that transaction fails,
it immediately sends `marks.rollback` on the same queue, restoring the previous immutable record
without replacing the running session or drawing. The next command expires this rollback.

The reading library is too large to pass through the engine. Every native app opens the same
read-only SQLite pack built by `tools/reading/`. The engine supplies character strengths through
`reading.profile`; native clients query and rank the pack for Quick Reading. For suggestions
after study they exclude opened texts and batch the kanji profiles. Only a shortlist of excerpts,
their kanji shares and the session terms reach `reading.suggest`. The engine checks script-specific
matches, coverage and word memory. Reading history lives in a separate
local SQLite database. A complete index by text uid supplies both read badges and Quick Reading;
only the Continue Reading list is shortened. History is not part of Akarui's progress backups or
folder sync. See [READING.md](READING.md).

### Card Deck widget

The [system widget](WIDGETS.md) is a read-only consumer, not another engine host for studying.
`npm run decks` projects fixed collections and short answers into `widget-cards.json`. One
`widget.snapshot` from the learner's engine supplies the changing source IDs, titles and ordered
card lists and short answers for just the words in those lists. Native stores reconcile small,
per-widget cursors against this snapshot. Neither the projection nor those cursors are part of progress, sync or a backup. An unavailable widget
store must never roll back a successful progress transaction.

## Sync without an account

Each device writes one file, `<device>.akarui-sync.json`, to a folder chosen by the learner and shared
by any sync service (iCloud Drive, OneDrive, Google Drive, Syncthing, Nextcloud…). On sync, the app
reads the other devices' files, the engine merges them (`sync.merge`), and the app writes its own file
back. Invalid or incomplete files are skipped. Replaying the same file does not duplicate progress.
For custom lessons and session types, the last edit wins, including deletions. My list merges
individual additions and removals so independent offline edits survive. Flags and bookmarks also merge independently per target and
field, retaining dated removals even if the target has no memory. Study settings, built-in
session preferences and the active selection stay local. See the [protocol](../spec/ENGINE-PROTOCOL.md)
for the optional edit metadata in version 4 files.

## Interfaces

Each app follows its platform's conventions and the same design tokens (`spec/design-tokens.json`):
palettes, typography sizes, drawing canvas sizes and corner radii. Calm, flat surfaces; the system's
own materials only where the platform provides them (Mica on Windows, Liquid Glass bars on Apple).

| Concern | Windows | Linux | Android | Apple |
| --- | --- | --- | --- | --- |
| Engine host | `Akarui.Shared/EngineConnection.cs` | same | `engine/EngineConnection.kt` | `Core/EngineConnection.swift` |
| Progress | SQLite (`ProgressDatabase.cs`) | same | Room | SQLite |
| Recorded voices | `Akarui.Shared/Speech/RecordedVoices.cs` | same | Not bundled | Mac only: `Core/RecordedSpeech.swift` |
| Other speech | Windows voices | Open JTalk | Android text-to-speech | AVSpeechSynthesizer |
| Session flow | `StudySession.cs` | same | `SessionController.kt` | `SessionController.swift` |

## The former name

The app was first called Fude. Backups written as Fude (`"app": "fude"`) can still be restored, also
backups from the former web app. The desktop apps move a `Fude` data folder to `Akarui` on their first start.
