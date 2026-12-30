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
`drawing`, `characters`, `marks`, `collections`, `reading`, `repeats`, `statistics`, `identity`, `settings`, `data` (backups, erase, sync) and `text`. What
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

The Lessons-only `decks {script:"path"}` request joins the
[shared Learn preview](../engine/interface/commands/homePreview.ts) to the same lesson
IDs used by the four libraries. The [stage index](../engine/interface/commands/courseChapters.ts)
keeps the character order of Hiragana, Katakana, JLPT N5 through N1 and Advanced.
It inserts vocabulary after its spelling prerequisites. A row's optional `topicHeading`
is a static caption, not another stage, filter or navigation destination.

The [path projection](../engine/interface/commands/myPath.ts) returns all eight stages
in one response. When Learn offers only part of a topic, the current row keeps the
topic's ID and supplies a separate `pathTurnId` for Peek, detail and practice. This
replaces the full row for that turn; it never changes the complete lesson under Words.
The engine caches the index per context and the summaries per learner, course revision,
audio availability and minute. A bookmark alone does not invalidate the course.
Clients own disclosure and scroll state. Search covers closed sections without loading
individual lessons. See the [protocol](../spec/ENGINE-PROTOCOL.md#my-path-and-the-four-lesson-libraries)
and the [path performance benchmark](../tools/simulation/pathPerformance.ts).

GTK and WinUI keep the flat, virtualized lesson list. While a section opens or closes,
its heading temporarily reveals at most a viewport-sized prefix of the same rows. The
[shared list projection](../apps/dotnet/Akarui.Shared/LessonListRow.cs) records disclosure
intent at the click and reconciles rows idempotently, so a reversal cannot duplicate
lessons. Disabling animation bypasses the temporary prefix.

In SwiftUI, a committed page selection owns the transition, not the tab icon,
a size change or the arrival of an asynchronous reply. System template icons (including
字) and labels let the tab bar tint the entire selection while dragging. The serial
engine queue produces typed page snapshots. Reusable responses have a short lifetime,
are keyed by request and invalidated by writes. Learn seeds its editor from the same
response rather than fetching a second list. A held Peek uses a transient, non-interactive
presentation at the host level so that bounds and masks on list rows cannot crop it.
On Mac there is one dim layer above the complete tab window. The measured detail
width centres the preview without cutting the backdrop at the sidebar or toolbar.
The shadow has its own transparent drawing margin before scale and opacity are applied.

### Apple window and navigation ownership

[Navigator](../apps/apple/Sources/App/Navigator.swift) retains a typed route history
per section. The [page host](../apps/apple/Sources/App/PageNavigation.swift) registers
destinations once per stack: one detail stack on Mac, one stack per native mobile tab.
Restoring a nonempty history assigns a new selection context to the Mac sidebar list
so a split-view selection cannot implicitly pop the incoming workspace. An outgoing
stack cannot write another section's history. No delayed replay is needed.

Each window keeps browser models with the query, last matching response, disclosures
and resting scroll position. Mac mounts each root on its first visit and reuses it
during browsing. Inactive roots do not receive input, publish shortcuts or refresh
their queries. Only loaders and commands observe selection, not every card. Backgrounding,
starting a session or changing progress releases inactive roots. Reading
retains only the current document, keyed by UID and edition. On Mac the first text
route selects the Reading root's content, keeping the live word layout and scroll
position across sidebar changes. Only deeper routes go on the native detail stack.
The window owns the title; the visible reader supplies Back and its text controls.
Mobile tabs keep the complete native stack. Switching sections is not a second
opening of the document. Going back to the library releases that copy.
The reader resolves its practice action in parallel with text decoding and publishes
the header counts with the first paragraph. Opening a book no longer inserts rows
above the restored position. Exercise settings reuse the active profile already
present in the catalogue rather than fetching it again on each stack change.
Scrolling and deceleration suppress word hover without invalidating every word.
The Mac word popover measures the loaded entry at its wrapping width, including
both insets, and scrolls only when the entry exceeds the height limit.
The window's Peek host cancels a hold when another section or a session takes over.

The [Mac window bridge](../apps/apple/Sources/App/MacWindow/MacWindowBridge.swift)
is mounted outside the stack so pushing a destination cannot detach it. It resolves
the native split controller on attachment. The window owns resize policy and session
toolbar visibility. The sidebar list adjusts its own content inset, never a system
layout constraint.

On Mac the detail column dissolves between committed locations (section and complete
visible history, including the reader). A push, Back or a sidebar change replaces
the same interruptible transition, without moving the toolbar or animating list layout.
A cold destination can reveal its first result separately; a refresh of a visible
page is not navigation. Settings and the exam dictionary sheet observe their own
histories. On iOS and iPadOS the native stack owns push, pop and interactive Back.
On Android the word card animates over the retained library in both directions.
Only the current surface accepts input or exposes controls to accessibility.

Appearance transitions still use a whole-window capture including real system glass.
The [toolbar geometry](../apps/apple/Sources/App/MacWindow/MacToolbarGeometry.swift)
distinguishes buttons from the detached full-screen sidebar cap. Both participate
in the appearance cache; only buttons need symbol contrast and shadow continuation.
The cover must not cancel a page transition or remain visible after capture fails.
Check both directions of a theme change with a pushed destination, in a window and
in full screen. An end-state screenshot cannot reveal a late glass colour change.

Mobile startup is presentation state, not another study request. Android 12+
mirrors the engine's theme choice to the system's per-app night mode so the next
splash uses it before the process starts. Android 8–11 draws the native launch
artwork in the activity instead of showing a system-only preview. iOS owns its
pre-process snapshot; the app then reuses the same storyboard. Both app-drawn
surfaces use a local copy of the last theme choice while the database opens,
not a cached light/dark result for device mode. The engine remains authoritative.
The first usable destination or an error replaces the artwork without a minimum
display time or replay on resume.

`engine/interface/commands/customLessons.ts` parses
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
| `words` | one row per shown spelling, with independent meaning, reading, listening, recall and writing memories |
| `general` | settings, session types, practice pins, exam preferences and completed attempts, lessons, daily activity, notes, preferred readings, character and word flags, bookmarks and sync edit times |
| `reviews` | skill reviews for statistics, backups and sync; one answer can produce several rows |

[Vocabulary](WORDS.md) is a Cards/Lessons category, not a fourth study script.
The [whole-course measure](../engine/interface/commands/overallProgress.ts) is a
read-only, learner-versioned projection. The indexed kanji sequence plus generated
`kanjiLessonSizes` reconstructs its lesson boundaries without opening the detailed
library on a kana shelf. Older indexes fall back to the original lesson file.
Topic row spellings and short glosses are generated offline alongside the topic
references. Only a request for specific lesson details needs its full word records.

`npm run decks` writes the compact course index to `word-index.json`. In the
`npm run data` pipeline, `npm run data:dictionary` then builds `dictionary.json`
from additional common JMdict spellings, excluding those already in the course.
Hosts bundle both with the other content files. The optional `dictionaryFile`
in `index.json` lets the engine use older, course-only content packs too.

Cards and the custom lesson picker request a page of results from the engine,
not the dictionary itself. A search ranks both sources together before paging;
exams use the entire matching scope. The automatic planner still uses the
course's inverted per-sign lists, not the reference dictionary. Course cohorts are immutable
ordered references in `general.wordCourse`. At admission, not on browse, the engine
stores the last spelling prerequisite as `afterSymbol`. The optional `topicId`
links an eligible subset to a shared lesson from the [offline catalogue](WORD-TOPICS.md).
Neither its display position nor the learner's scroll position is a scheduling rule.
An explicit character confirmation carries optional provenance in the existing
versioned records; older records without it are not relabelled. Custom word lessons use the same ID and
deletion clocks as character lessons. Neither stores a second word memory.

Data versions are migrated by the engine
(`DATA_VERSION` in `engine/core/learnerData.ts`); each platform's database has its own schema version.

Personal marks live outside character and word memories, so saving something never creates a
progress row. The engine resolves each target, including the canonical dictionary spelling of
a word. A native tap changes just the controls. The engine connection serializes writes with the
session and applies the general-data change in its normal transaction. If that transaction fails,
it immediately sends `marks.rollback` on the same queue, restoring the previous immutable record
without replacing the running session or drawing. The next command expires this rollback.

The reading library is too large to pass through the engine. Every native app opens the same
read-only SQLite pack built by `tools/reading/`. The builder stores inline hiragana replacements
and local translations separately from the original body. All clients use the original UTF-16
span for selection and vocabulary links, even when the displayed word is longer.
The engine supplies character strengths through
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

Learn is the launch destination. The five top-level destinations, in tab order, are
**Learn, Lessons, Reading, Cards, Profile**. A wide Apple sidebar puts the personal row
above the four study destinations; GTK and WinUI pin it below them. Android keeps it
last in both layouts. The sidebar row and the Profile header share one local identity.
Switching presentation does not create another Profile stack.

Profile embeds the existing statistics, then data management, then a link to Exercises.
The streak shortcut targets the activity calendar. Exercise settings live in the
Exercises stack; general settings open from Profile except on macOS, which keeps the
application menu and Command–comma. Neither navigating nor editing the personal profile
activates a training profile. Exam results remain available to Cards and comparison
logic without an exam history list on Profile.

The [identity rules](../engine/core/identity.ts) generate a name and one of 20 local
illustrations once. The engine resolves the stored key only on identity requests.
Clients cache the prepared image, use a system picker to read just the chosen photo,
and crop and downsample it locally. Neither the source image nor its path is stored.
Undoing a failed identity write does not invalidate statistics, the active exercise
session or its memory. See the [identity protocol](../spec/ENGINE-PROTOCOL.md#learner-identity).

Each app follows its platform's conventions and the same design tokens (`spec/design-tokens.json`):
palettes, typography sizes, drawing canvas sizes and corner radii. Calm, flat surfaces; the system's
own materials only where the platform provides them (Mica on Windows, Liquid Glass bars on Apple).

Android uses [filter capsules](../apps/android/app/src/main/java/app/akarui/android/ui/components/FilterCapsules.kt)
for short choices in Cards, Lessons, Reading and Progress. Each row scrolls horizontally
when needed; long lists such as reading topics use an anchored Material menu.
The [filter panel](../apps/android/app/src/main/java/app/akarui/android/ui/components/FilterPanel.kt)
observes vertical list movement without consuming it. Portrait keeps the controls visible.
In landscape, scrolling down hides them; a deliberate upward reversal starts one 500 ms
wait, cancelled by downward motion, a new selection, rotation or leaving the page. This
also applies to Reading once its controls pin above the texts. Search and exam controls
stay in the page header; hiding the filters does not change the query or reload results.

[Lesson sections](../apps/android/app/src/main/java/app/akarui/android/ui/decks/PathSections.kt)
begin expanding or folding immediately. The moving edge clips measured, independently keyed
rows, including their topic labels and spacing. Only a viewport-sized prefix participates
in a transition so a folded chapter never measures hundreds of zero-height rows.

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
