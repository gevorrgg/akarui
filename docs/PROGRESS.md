# Progress

What exists, what has been checked, and what is still open. Update this file with every change that
moves a platform forward.

## Akarui 3.5.1 — recorded voices on phones and tablets (28 December 2026)

iPhone, iPad and Android ship the same two offline voices as desktop. Choose **Natural, female**,
**Natural, male** or an installed Japanese voice in **Settings → Sound → Voice**. Missing clips
use Japanese system speech without replacing the saved choice. The existing `voices-1` recordings,
voice identifiers, learning settings and progress format are unchanged.

Both indexes contain 12,276 clips. The engine's pronunciation keys for all 208 kana cards and
the primary readings of 11,026 of the 11,036 word entries have recordings. The other ten,
including 日本 (にほん), need an installed Japanese system voice. These counts are coverage
of the current catalogue, not a guarantee for every alternate reading or sentence.

Checked on isolated [iPhone](screenshots/iphone-voices.png) and [iPad](screenshots/ipad-voices.png)
simulators: playback completion for both voices, Japanese system synthesis for missing text and
an explicit device voice, menu selection and relaunch. On an Android 17 emulator in
[phone](screenshots/android-voices.png) and [tablet](screenshots/android-tablet-voices.png) layouts,
both recordings advanced the playback head even without a Japanese system voice. After installing
one, all eight checks passed in both layouts, including non-silent synthesized audio for an
unrecorded sentence. The signed APK also updated 3.4.0 in place and opened Learn.
Physical devices and listening quality were not evaluated.

## Akarui 3.5.0 — My Path and words alongside the three scripts (28 December 2026)

Lessons opens on **My Path**, ahead of Kanji, Hiragana, Katakana and Words.
Its eight collapsible stages are Hiragana, Katakana, JLPT N5 through N1 and
Advanced. Static topic headings group nearby lessons without changing character
order or adding a filter. Stage totals count signs only. Marking a partially
studied alphabet known fills in missing progress without erasing actual practice.
See the [stage and vocabulary checks](checks/stages/README.md) and
[navigation checks](checks/navigation/README.md).

A single ring in the leading toolbar counts completed built-in lessons across
all five views. The local bar below the selector stays separate. Word lessons
use the same row as character lessons with one intact spelling and dictionary
glosses. Hold a lesson for multiple word–translation pairs; release to dismiss.
The ring is derived from the existing achievements, not from a second progress file.

Apple tabs use system template tint during a drag. The editor opens with Learn's four
tiles and uses a native dropdown on the pressed tile. Keyboard focus follows the same
outline as the tile, including after a replacement. Only Done commits the draft.
A held word, character or lesson previews in place. Release immediately starts a
non-interactive fade of the card, its shadow and backdrop; reduced motion skips it. Card Deck places the arrows halfway
up each side and separates on and kun readings for kanji.

Cards retains four categories. The books toggle narrows the current Cards
query to Saved instead of opening Collections. Hold a word for an in-place preview,
tap it for details or use the two spaced mark buttons independently. The word
catalogue pages through 11,036 offline entries; spelling coverage is a course and
statistics measure, not a filter. Learn, Lessons and Cards come first on every shell.

Smart sessions interleave vocabulary with new rows and reviews. Complete word
lessons follow their final spelling prerequisites. Learn can offer a smaller
group sooner: the current path row opens just those words, while Words still
opens the full lesson. The [stage regressions](../tests/unit/courseStages.test.ts)
cover placement, scoped practice, restart and sync. A single-kanji dictionary word
remains available for reading practice without a second automatic character lesson.
The 1,156 shared lessons under 118 topic headings and ordered custom lessons use
the same dictionary entries, independent skill memories and marks. Word
exams use the complete filter and leave FSRS untouched. A manual difficulty flag
can retire after spaced, stable practice; a bookmark never does. Historic kana
practice remains in backups without granting knowledge of a replacement kanji.

See [vocabulary](WORDS.md), the [implementation checklist](WORDS-CHECKLIST.md)
and [before/after checks](checks/words/README.md) for the migration, measurements,
observed trade-offs, native screenshots and platform limitations.

## Akarui 3.4.0 — flags and bookmarks in practice (27 December 2026)

The session header, character and word details, and matching Reading entries now have two
independent actions. Saved is just a bookmark. Difficult preserves the old character flags and
adds a separate word flag, with at least 95% target retention on that word's skills. Neither
action records an answer. Boards expose one set of controls per target after grading; exam
questions reveal no marks in advance. Older backups still open, and sync merges edits and
removals independently for each mark.

Cards → Collections and Exercises → Difficult Cards separate words from characters. Search and
practise a collection, put any of the four collections in a Quick Practice slot or choose one
in Card Deck. The widget exports readings and meanings only for the words it needs.

[Native checks and screenshots](checks/marks/README.md) cover a word through app relaunch,
typing, marks during guided drawing, exam matching, a narrow GTK window and two independent
Android widgets. The checks caught a caret reset in Android search and a clipped word gloss
at large text sizes; both were fixed and retested.

Checked TypeScript and regenerated vectors (514 tests), .NET (88 tests), Linux (build and
16 GTK interactions), Android (debug build, 38 unit and 12 device tests), macOS (41 unit tests
and a drawing UI test), and iOS (device build without signing and an iPhone simulator UI test).
WinUI C# compiled separately, but the full build requires the Windows XAML compiler, which
cannot execute in the Linux build environment. Physical devices, live WidgetKit word decks
and cross-device cloud delivery remain unverified.

## Akarui 3.3.0 — Learn, handwriting and speech (27 December 2026)

The full calendar is now in Progress, not on Learn. The mobile streak button opens Study Days.
The first lesson and today's goal fit together on the tested phone screens. Large type and
short windows can still scroll. Typing has a gap above Check. The freehand pad keeps its
square shape and neutral grid without showing the answer; Hint is opt-in and absent in exams.

The session counter advances from the first card, without recording introduction steps as
reviews. With autoplay on, a new character speaks at first sight and after successful independent
writing, not during tracing, choice or matching. Alternative readings such as よん for 四 are
shown and spoken together. Known kanji are no longer filler for automatic drills. Compounds
and words with kana endings take priority, with independent word memories.

Mobile builds use Japanese system speech instead of recorded packs. Desktop builds retain
the recordings. Android Back follows the navigation trail; iOS uses native back gestures
for pushed cards and Quick Practice replacements.

Checked with 504 engine tests, regenerated vectors, 85 shared .NET tests, the Linux build,
37 Android unit tests and 37 Mac unit tests. A Mac UI test measured both writing pads and
checked the counter on feedback and Continue. An isolated Android emulator passed the dashboard,
writing, system Back with a saved search, typing gap, pack exclusion and delayed speech checks.
Two optional decoder checks require recordings and were not exercised. On an iPhone 17e simulator, four UI
tests covered all five vowels through matching, the calendar shortcut, swiping back to an
unsaved practice draft and the device voice menu. The screenshots use isolated progress.
Device speakers and the sound of individual installed voices were not verified by ear.

## System Card Deck widget (27 December 2026)

The [Card Deck widget](WIDGETS.md) uses one card at a time. The shared engine exports
personal lessons, Difficult Cards, My List, Often Confused and Recently Learned without
writing progress. The generated offline catalogue holds 5,208 short answers and 42 fixed
sources. WidgetKit uses App Intent buttons; Android adds vertical StackView paging.
Each selection has a local bookmark. See [actual system checks](checks/widget/README.md).

Checked in SpringBoard on a fresh iPhone simulator and Pixel Launcher on a disposable
Android emulator. Mac builds embed the signed extension; shared personal decks on a Mac
still require a development team. No personal desktop was modified. iPad and physical
devices, a signed Mac desktop, Android 8–11 and real-time alarm delivery remain unverified.
Windows and Linux have no shell provider in this build.

Type checking, 492 TypeScript tests, vector generation, 85 shared .NET tests and the
Linux build passed. Android passed 34 local tests, two widget instrumentation tests
and the debug APK build. XcodeGen, 37 Mac unit tests (nine widget tests), the Mac build,
the iOS simulator build and an unsigned iPhone/iPad device build passed. The full WinUI
build requires Windows: the Linux SDK could not execute the Windows XAML compiler.
A separate C# compilation excluding the XAML entry point passed; it is not a Windows build.

## Compact Mac windows (27 December 2026)

The native sidebar hides when the window opens or shrinks below 800 pt. It returns
at 832 pt only if the app hid it. The 32 pt gap prevents repeated toggles near the
boundary. Reopening it by hand keeps it visible until the next wide-to-narrow
crossing. Temporary collapses do not replace AppKit's saved choice. A study session
defers layout changes until the learner returns to the pages.

All 11 targeted Mac UI checks passed, including a narrow relaunch, manual hiding
across restarts, navigation, study, search focus, scroll position and an open card.
The largest title offset in 27 measurements was 0.75 pt. At 720 pt, compare
[automatic hiding with search open](checks/sidebar/full-column-cards.png) and
[the same window after manual reveal](checks/sidebar/manual-cards.png).

## Four practice slots and centred library headers (26 December 2026)

The [interface verification notes](INTERFACE-POLISH.md) supersede the split button and
unlimited pin editor shown in earlier screenshots. Learn uses the saved session directly;
Exercise Settings chooses it. The sidebar now puts Exercises before Reading. Cards shows each
kana row with its short name above it. Search shares the title bar without reserving an
expanded field while closed. The four-slot projection leaves older progress and backups intact.

The Mac title offset was under 1 pt across all six main pages in the minimum window.
Resizing did not reload the library; moving search below the toolbar preserved keyboard input.
The engine (482), .NET (85), Android (26) and Mac (28) unit tests passed. Native checks
covered macOS, iPhone, iPad, Android and GTK. The Windows C# check passed, but the full
WinUI build and visual inspection still require a Windows host.

## Earlier library navigation and course controls (26 December 2026)

The sidebar starts with Learn, Lessons and Cards. Desktop page shortcuts follow those positions;
compact phone tabs retain their original order. Learn's split action starts the course or opens
the saved profile picker, with the alphabet confirmation centred below. Lessons centres the
visible selectors together and wraps them when needed. Cards places Start Exam opposite search
and keeps the current count and last result below the filters. A pending filter cannot launch
the previous selection. A global search still shows all matches, but the engine checks which
belong to the exam category before the launcher becomes available.

These are native presentation changes, with no changes to scheduling, stored progress or backups.
Current Mac captures (isolated test progress): [Learn](checks/headers/learn.png),
[Lessons](checks/headers/lessons.png), [Cards](checks/headers/cards.png) and
[narrow search](checks/headers/search.png). The [earlier screenshots](LEARNING-SCREENS.md)
document the dashboard before this follow-up.

Navigation checks clicked each sidebar row and compared selection with the destination on
Mac, Android tablet and GTK. iPhone and iPad simulator checks covered the first three
destinations and the expanded search field. Mac checks also covered the two library shortcuts,
normal and reduced motion, a long saved profile, changing exam scope and an empty selection.
The app builds passed for macOS, iOS, Android and Linux. The engine (475), shared .NET (84),
Mac (28) and Android (26) unit tests passed. Windows C# compiled separately; the WinUI XAML
compiler could not run on this host, so the Windows build and UI remain unverified.

The Mac cross-library UI script took 18.80 s in the earlier run and 26.18–30.27 s in the
last three runs. This is not a frame or input-latency measurement: the last run spent
4.21 s launching and 6.19 s synthesizing events versus 0.54 s and 3.86 s previously.
Screenshots and assertion waits are also included. The layout checks passed, but these
results do not establish unchanged interactive performance.

## Learning, practice and exams (26 December 2026)

Learn now previews the active course and separates it from editable, untimed Quick Practice
shortcuts. Words have independent evidence for meaning, reading, listening and writing.
Lessons show progress and review state. Compare and the offline post-session reader use
real history. Cards owns scoped exams, last scores and retakes; Progress shows trends.
The earlier four-part introduction, script-specific lessons, backups and manual study choices
are preserved. A reading or dictation of a word no longer reschedules isolated kana recall.

See the [delivery report](LEARNING-DELIVERY.md), [screens](LEARNING-SCREENS.md),
[paired simulations](LEARNING-COMPARISON.md) and [checklist](IMPLEMENTATION-CHECKLIST.md).
These measurements are for the working tree, not a release. Dashboard verification: 475 engine
tests, 83 shared .NET tests, GTK under Xvfb, 26 Android unit tests and device scenarios on
separate emulator profiles, Apple Debug builds and 28 Mac unit tests plus native UI runs.
The current Windows C# sources were type-checked separately. **The Windows XAML build
and running this version on Windows are unverified**; the historical Windows result below
does not apply to this revision.

## Earlier platform baseline (before the dashboard and exams)

| Part | Written | Built | Run and looked at | Automated tests |
| --- | --- | --- | --- | --- |
| Engine (`engine/interface`) | yes | yes | through every app below | 420 tests pass, including the built bundle |
| Windows | yes | yes | yes: every page, a session, the title bar, the cards | `Akarui.Shared.Tests`: 72 pass |
| Linux | yes | yes (WSL, Ubuntu 24.04) | yes: every page, a session, settings, a second launch | same shared tests |
| Android | yes | yes: debug and release (R8) | yes, on an emulator (phone, and a tablet-sized display) | 20 unit tests; device coverage includes matching layout, Quick Reading, lesson navigation and the shared engine vectors |
| iPhone, iPad | yes | yes: debug and release | yes, in simulators: iPhone 18 Pro, iPhone 17e, iPad Pro 13", iPhone Duo (folded) | 5 UI tests pass on iPhone 18 Pro and iPad Pro 13" |
| Mac | yes | yes: debug and release | yes: main window, sidebar, dark appearance, Settings, kana lessons and a full session | 28 unit tests pass, including the shared vectors, library invalidation and multiline matching layout; UI tests for Settings and study |

## Beginner course and slider recommendations (December 2026)

Fresh installations start in hiragana, then advance to katakana and kanji. The saved study
script and the course flag are independent of the library shelf. Tests cover a first session,
finishing the last row through graded practice in each script, group filters, manual selection,
manual selection with and without prior reviews, relaunch, old settings, erase, backup
restore and sync. Confirming the current alphabet as known moves to the next stage, even
on a manual plan. Selecting Kanji directly grants no credit. There is no extra skip button.

In a deterministic check with two ordinary sessions per day, correct answers, all groups and
10 new characters a day, the old word-first ordering reached katakana on day 48 and kanji on
day 101 with sound (47 and 102 without). Giving the next available row priority over **new**
words in the course reached the same stages on days 24 and 43 (26 and 53 without sound).
All 104 signs of each alphabet had learning dates at the respective transition. This is a
route check with perfect answers, not an estimate of how quickly a person will learn.

Mac UI tests distinguish manual selection from marking each alphabet known, verify the first
card and the saved selection, and move recall to 80% while “Recommended: 50%” stays visible.
GTK checks cover all ten sliders in an edited Handwriting profile and settings. Windows
shares the protocol and presentation tests. The native XAML build and WinUI checks require Windows.

## Custom lessons in every script (December 2026)

The plus button beside Search creates a lesson for the current script. Search, editor text,
tiles and practice all use that same script. A combined kana sound is never split. Old lessons
without a script remain kanji. Tests cover create, edit, delete, filtered search, backups,
sync and resuming practice. The clients reuse ordinary library pages across switches.
On Mac, the list no longer waits for a debounce timer, recreates a grouped form, or hides the
whole page for a second sidebar transition. Large catalogue replies are decoded directly on
the engine queue; the header and the last complete list stay visible during a switch.

- Mac: seven UI tests for the course, recommendations, both editors, reopening edited
  lessons, launching きゃ and キャ, switching tabs and stable controls with and without animation.
  In a same-engine comparison of Debug views on this Mac, median time from selection to
  mounting the new list went from 128 to 51 ms (seven script changes); Cards ↔ Lessons
  went from 88 to 71 ms (four tab changes). These are local measurements, not animation
  durations. A separate recording with rapid clicks about 65 ms apart showed the correct
  final script. Changes during a cross-fade now replace the list without another fade.
- iPhone 17e: created a hiragana lesson with mixed pasted text, launched it, checked library
  navigation and confirmed each alphabet from Learn.
- Android: seven device tests on an isolated phone emulator, including both lesson editors,
  relaunching a manual plan, both confirmations and three edited sliders.
- Linux: 22 GTK actions under Xvfb, including create, edit, search and launch in all three
  scripts. Both manual and automatic learners advanced on confirmation. Windows C# compiled
  separately; the Windows SDK's native XAML compiler does not run on this ARM Linux host.

## Kana rows and character introductions (December 2026)

Both Cards and Lessons have a script selector and share their browsing choice without changing
Learn. Hiragana and katakana each have 26 named rows on Cards and 17 independently startable
lesson families. The two alphabets never share a lesson or its progress. A lesson can contain
up to 15 signs in distinct rows. Starting it again continues at the first unseen sign, with
at most one new row and the remaining daily allowance. Ordinary study finishes the current enabled row before starting
another; look-alikes within it are deliberate. Each new kana or kanji has a card, guided strokes,
writing on a blank pad and a four-way choice. A matching board precedes scheduled practice. All
single-answer choices now have four options. The [90-day comparison](LEARNING.md#rows-handwriting-and-four-way-choices)
includes the time spent on these steps, even though the progress counter and FSRS do not count them.
The [family comparison](LEARNING.md#families-and-shorter-practice-for-marked-rows) includes shorter
graded practice on marked rows and scheduled writing for combined sounds. Results vary by profile.
Lessons keeps the previous list until its replacement is ready. The script selector and title
stay in place with or without animation.

- Mac: ran the five hiragana vowels through both pads, sound choices, matching and the session
  summary with isolated progress. The UI test uses straight drags and skips unfinished curves;
  the engine vectors submit the actual curved paths. In the combined katakana lesson, walked
  キャ, キュ and キョ through both pads and checks, saw their board and resumed at ギャ.
  Checked tile frames row by row and measured a wrapped meaning at a width of 280 points.
  Verified all three script selectors and the title by frame, with animation on and off;
  inspected a screen recording of rapid switching and the three rows of Ha + Ba + Pa.
- iOS: built for the simulator. On iPhone 17e, checked that the two pads and four choices appeared
  for each of the five vowels and that both tiles in each matching row had equal widths and edges.
  Verified Cards → Lessons and that the katakana Ka + Ga family fits in two aligned rows of five.
- Android: built the debug app and test APK. A Compose device test measures both columns, top and
  bottom edges, row spacing and text overflow with a long, wrapped meaning. The library test
  switches scripts, checks the header and searches for a combined family.
- Linux: built the GTK app and measured 16 boards under Xvfb at 320–632 pixels, including shuffled
  and completed rows, long meanings, unannotated kana and words with readings. Nine GTK script
  switches including rapid clicks and disabled transitions kept the same header coordinates.
- Windows: the C# views compiled, including the equal-width columns and auto-sized rows. The full
  XAML build and visual check need Windows; the SDK's XamlCompiler.exe cannot run on Linux ARM64.

## Progress and sync checks (December 2026)

Tests cover restoring older backups, rejecting damaged progress without losing a running session,
recovering from SQLite failures, and merging offline edits and removals in custom lessons and My list.
The statistics tests include answers that produce several skill records or none, and forecasts across
midnight and daylight-saving changes. The latest check built macOS, iOS, Android and Linux. The
Windows C# views compiled separately; the full WinUI/XAML build still needs a Windows host.

## The learning plan (December 2026)

Sessions follow the plan in [LEARNING.md](LEARNING.md): the engine remembers words, shows everything
before it asks it, and keeps a session to three kinds of exercise. Every app gained word cards, "Write
it in Japanese", "Repeat more often" with the page of difficult cards, "I already know hiragana /
katakana", and a task screen with nothing on it but the task.

| App | Checked after the change |
| --- | --- |
| Windows | run with a separate data folder: each new feature, a whole session, also in a narrow window |
| Android | run on an emulator: a whole session, word cards, writing a word, difficult cards, a known alphabet and Quick Reading with the bundled library (`npm run packs`) |
| Linux | compiled only |
| iPhone, iPad, Mac | built on a Mac (December 2026): the Mac unit tests pass, the shared engine vectors among them, and the iOS app builds. See the kana checks above for the Mac session |

The everyday kana words came later and live in the engine only. They were looked at in the
Windows app: the word card, recalling a word, a miss and the summary. Linux and Android were built, and later the Apple apps too. The two
recorded voices (female and male, December 2026) have every kana, reading and word, these words among
them: 12,276 phrases each.

## Voices before 3.3.0

Two recorded voices, female (VOICEVOX:四国めたん) and male (VOICEVOX:青山龍星), chosen in Settings ›
Sound › Voice; the engine names them (`RECORDED_VOICES`) and each app lists those its build has, then
the device's voices. Verified in December 2026: the menu on iPhone, Android and Linux (screenshots),
both voices decoding with sound on Android (device test) and in the .NET shared tests, the Mac and
iOS builds with both packs inside, and the Windows app compiled. Not listened to by a person yet.

## Settings and Exercises

The native apps split what the engine describes by each section's
`scope`. Settings (on the Mac, the Settings window with Appearance, Sound and Data tabs) holds the
app's own settings, the learner's data and the version. A separate Exercises page holds the session
type that Start Learning uses (length, difficulty, recall, mix, characters, and each exercise: on or
off, how often, how many times at least) and, under "All sessions", the learning settings that apply
to every session. Both edit the engine's one configuration, saved in the progress database, so it is
the same on every platform and survives a restart. Each slider shows a separate recommendation
from the engine's original defaults, not a value inferred from the current controls.

There is no notifications, language, keyboard-shortcut or update setting, because the app has none of
these features. Trying an exercise on its own and the per-exercise statistics existed only in the web
app, which was removed in December 2026: it had fallen behind the native apps (no Reading, no Decks).

## Reading

Reading is implemented on iPhone, iPad, Mac, Android, Windows and Linux. The offline library has
3,201 texts (3,111 from Aozora Bunko and 90 Akarui originals), with furigana, word and kanji
details and Add to My List. Quick Reading uses the engine's `reading.profile` and keeps the chosen
filters while even one matching suggestion remains. It never changes the requested script.

Read badges and recommendations use the entire reading history, not just recent texts. The history
and resume positions stay local to each device, separate from Akarui's progress backups and sync.
Apple, Android and .NET have regression tests for filter fallback and history beyond 200 texts.
These tests work without the full pack; the iOS and Android UI checks that open the reader require it.
See [READING.md](READING.md) for the pack, selection rules, tests and limitations.

## Not verified yet

- **Nothing has run on a physical phone, tablet or Mac other than the development Mac.** Android was
  checked on a software-rendered emulator, the Apple apps in simulators.
- **iPhone Duo opened.** The simulator's fold and poses can only be changed from Xcode's Device Hub
  window, which cannot be scripted, so the side-by-side layouts (`ArrangementView`) for the opened
  device were built from the documentation and are covered only by unit tests of their geometry.
  The folded (outer) display was looked at. The UI tests cannot drive the Duo simulator: XCTest's
  taps never reach the app on it (Xcode 27.2), so they fail there for that reason only.
- **Android foldables** were checked with a simulated hinge on a phone-sized emulator (device tests),
  not on a foldable emulator or device.
- **The Mac Study menu commands** (⌘↩, ⌘., ⌘1…) have not been pressed in a check. The Settings
  window has: ⌘,, Akarui > Settings…, each pane, search, Back and Forward, ⌘W, the pane it reopens on, and settings kept after a
  relaunch are driven by `AkaruiMacUITests`.
- **Pronunciation has not been heard on any platform.** The speaker buttons appear when a Japanese
  voice exists (they do on the Android emulator and the iOS simulator), but the speech was not listened to.
- **Drawing has not been tried by hand** on the native apps. On Windows and Android strokes were sent by
  a script, along the reference lines; the judge itself is covered by the engine tests.
- Desktop transitions (page slides, the cross-fade on theme changes, tile hover) were written after the
  last visual check and have not been watched running.

## Known limitations

- **Mica on Windows.** The brief asks for Mica; the visual direction asks for flat colour without
  glass. Mica is used only behind the title bar and the navigation pane; pages are flat.
- **Packages.** The AppImage needs `appimagetool`, the Flatpak needs `flatpak-builder`; neither was
  available, so only the AppImage folder was built and run. The MSIX script has not been run.
- **Icons.** The Apple icon is now an Icon Composer icon with real dark, tinted and clear variants,
  but every platform's icon still shows 筆 (brush), from the app's first name. New artwork for
  "Akarui" is still to be made.
- **JLPT levels** are community estimates; the source's licence must be confirmed before distribution
  (see the README).
- **Sync** depends on the sync service delivering whole files; a file caught mid-copy is skipped and
  merged on the next sync.

## The rename from Fude

Done everywhere in code, ids and packaging (`app.akarui.Akarui`, `app.akarui.android`). Kept on
purpose for existing progress: restoring backups that say `"app": "fude"`. The desktop apps move a `Fude` data folder to `Akarui` on first start. App ids
changed, so an Android or Apple build installs as a new app; no build had been distributed under the
old ids.
