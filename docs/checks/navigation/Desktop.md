# GTK and WinUI navigation checks

## Test boundaries

These are the native GTK application and its own Jint/SQLite services on Linux arm64
(.NET 10 debug, X11, Xvfb, Cairo renderer), not browser mockups. An external test
driver started the application window in a new process and isolated data directory for
each scenario. It activated controls through GTK and used XTest for physical pointer,
hold, release, drag and keyboard sequences. The captures below are GTK window
snapshots, except where noted. The comparison used archived native assemblies with
the matching pre-change engine and content, followed by the new build. This is not a
GPU benchmark or a measurement on Windows, macOS or a touch device.

## Lessons

| Library | Earlier build | Current build |
| --- | --- | --- |
| My Path | [Level sections](linux-before-path.png) | [Course sections](linux-path.png) |
| Kanji | [Level picker](linux-before-kanji.png) | [Expandable levels](linux-kanji.png) |
| Hiragana | [Group picker](linux-before-hiragana.png) | [Expandable groups](linux-hiragana.png) |
| Katakana | [Group picker](linux-before-katakana.png) | [Expandable groups](linux-katakana.png) |
| Words | [Earlier library](linux-before-words.png) | [Thematic library](linux-words.png) |

- On an isolated profile with both alphabets and 50 kanji marked known, Learn offered
  **Words · People and places**. [The initial path position](linux-advanced.png)
  showed that same lesson in People & Family. Its top was 161 px below the start
  of the 483 px viewport. The underlying adjustment was 0 on the first mapped frame
  of the stack transition, then 284 px by the following frame; it stayed there
  through the sampled transition. The [first frame](linux-advanced-frame-1.png)
  still showed Learn; the [incoming list](linux-advanced-frame-3.png) was already
  positioned at People & Family. After widening, the row moved by 6 px.
- The [personal lesson](linux-course-words.png) and Learn agreed on **First words**
  after the first five vowels. An independent user lesson containing ありがとう was
  created through the plus menu, found under Words and absent from My Path.
- [Pointing at a section](linux-heading-hover.png) left its background clear.
  At [360 × 620](linux-narrow-dark.png) the five choices became one menu. During
  the large resize an Adwaita diagnostic reported 268 px temporarily available to
  a header requesting 321 px. The resulting compact header fit the final viewport.
- After partial study and visits to both My Path and Hiragana, confirming
  **I already know** through Learn gave 104/104 for each alphabet, with 71/71 basic
  and 33/33 combined. See the [Hiragana library](linux-known-library-hiragana.png)
  and [path after Katakana](linux-known-path-katakana.png). The next stage was
  JLPT N5 at 0%; no tentative word was marked learned.
- Ten warmed calls to the same path reused the same .NET object. A cold first fetch
  of 1,841 lesson summaries took 223.57 ms on the new profile (0.015 ms average
  warmed) and 53.42 ms after preparing the advanced learner (0.015 ms warmed).
  These are engine connection timings, not tab transition durations.

The 39-action GTK library pass included rapid category changes, a closed-section
search, opening a future lesson, Back, separate queries in Words and My Path, clearing
search and returning through a third tab. It uncovered an intermediate clear when
restoring one nonempty query over another. Guarding programmatic restoration and
ignoring unmapped list items preserved the first visible row. The rerun restored
**346 px** in My Path and **540 px** in Words with zero failed assertions.

## Navigation measurements

Each run used the same sidebar sequence twice at 1,200 × 820, then five rapid
switches and an active-page reselect. A GDK frame-clock observer sampled the
selected row, current stack page, allocation and transition after paint. Times
start before a 20 ms XTest button hold. “Mapped” means a child of the destination
host was mapped with a positive height, **not** the end of a transition or proof
of a visible pixel. These are individual observations, not percentiles. A test-only
wrapper counted actual Jint protocol commands on its worker; no application logging
or sampling loop runs in production.

| Page | First mapped, ms (old → new) | Repeat mapped, ms (old → new) | New selection feedback, ms (first / repeat) | Commands first / repeat (both builds) |
| --- | ---: | ---: | ---: | ---: |
| Lessons | 198.7 → 307.0 | 58.7 → 71.2 | 44.9 / 71.2 | 1 / 0 |
| Cards | 75.5 → 74.8 | 76.1 → 87.0 | 36.4 / 41.2 | 1 / 0 |
| Exercises | 62.7 → 67.2 | 86.6 → 73.5 | 67.2 / 73.5 | 4 / 4 |
| Reading | 51.4 → 129.2 | 48.4 → 110.6 | 37.3 / 43.7 | 1 / 1 |
| Progress | 172.0 → 247.9 | 61.7 → 56.8 | 40.6 / 56.8 | 1 / 1 |
| Settings | 63.3 → 64.4 | 79.5 → 87.6 | 64.4 / 39.4 | 1 / 1 |
| Return to Learn | 48.0 → 55.0 | 57.8 → 60.8 | 29.8 / 39.1 | 0 / 0 |

Both builds retained a mapped page child on every sampled frame and ended on Learn.
The existing GTK transition took approximately 250–267 ms from mapped destination
to settled stack in the new run. The largest interval between sampled frames was
64.0 → 80.3 ms, not a measured main-thread stall or count of dropped frames.
Process RSS grew from 246 to 320 MiB before and from 245 to 343 MiB after.
Cold Lessons with the much larger catalogue and Reading were slower; the latter
exceeded the repeat target. GTK did not reproduce a multi-second Settings delay.
These samples do not establish a leak or sustained frame rate.

## Quick Practice

[Old list](linux-before-quick.png) · [New editor](linux-quick.png) ·
[Native menu](linux-quick-anchored.png) · [Reordered draft](linux-quick-reordered.png) ·
[Saved Learn page](linux-quick-saved.png) · [Narrow dark editor](linux-quick-dark.png)

The editor mapped Restore Defaults after 55.3 / 37.3 ms in the archived build
and 66.5 / 71.0 ms in the current one (first / repeat, including the pointer hold).
Opening previously sent one `quick.list` each time. The current editor sent none.
The new native dialog was not faster than the old inline page here; neither
reproduced the reported Mac delay. A separate interaction run measured 56.9 ms
first and 44.2–56.4 ms on three subsequent opens.

All four replacement menus showed the current option and excluded the other slots
and movement commands. X11 capture with a compositor includes the menu's own
surface and the grey virtual desktop below the window. A non-composited Xvfb run
had rendered transparent margins black; the composited capture did not.
Selecting Saved Words, dragging Characters diagonally to position four, cancelling,
using Ctrl+Right, restoring defaults, saving and cancelling a second reset all
matched the expected slot order read back through the engine. Escape closed each
menu without cancelling the draft.

## Hold-to-preview

The old [word dialog](linux-before-peek-word-released.png) was still open after
release. The current GTK tests held for 850 ms and sampled again 68 ms and
approximately 328 ms after release. The pointer moved beyond the application window
while held for the outside-release checks.

| Target | Held | During exit |
| --- | --- | --- |
| Lesson row | [Preview](linux-peek-lesson.png) | [Fade](linux-peek-lesson-exit.png) |
| Word inside a lesson | [Preview](linux-peek-lesson-word.png) | [Fade](linux-peek-lesson-word-exit.png) |
| Word in Cards | [Preview](linux-peek-cards-word.png) | [Fade](linux-peek-cards-word-exit.png) |

The card, soft shadow and dimmer faded together, with no rectangular cutoff at the
card bounds. Both inside and outside releases closed the overlay without opening
details. A [character](linux-peek-kana.png) used the same layer. The overlay was
[gone at the final sample](linux-peek-released.png); with GTK animations disabled
it was gone at the first post-release sample. Another hold, [independent mark
buttons](linux-peek-marks.png) and a [normal click](linux-peek-full.png) worked.
The check did not emulate a touchscreen, pointer cancellation by a window manager,
or assistive technology.

## Build coverage

- The shared `.NET` suite passed **102/102**, no skips. It covers engine state,
  read-only browsing, marked kana, disclosure, independent anchors for search
  results, category switches, catalogue and checkpoint compatibility, shortcut
  choices, reordering, restore, cancellation and persistence.
- The GTK application compiled without warnings or errors. The project copied the
  semantic-category licence notice into its content directory; the shipped file
  was compared byte-for-byte with the source.
- The full Windows build stopped in Microsoft's Windows-only `XamlCompiler.exe`
  (Exec format error on Linux arm64). A separate compile-only check against the
  actual WinUI SDK references succeeded with XAML generation, generated startup
  and packaging excluded. Its copied content also included the matching notice.
  This does **not** validate Windows XAML, input capture, rendering, Narrator or
  packaging. No Windows desktop was available in this environment.

## Whole-course header and lesson vocabulary

The final GTK run covered light and dark at 1200×820 and 360×620.
The title centre differed from the centre of its content by at most 0.5 px.
The ring was 0% on an empty learner, then 0.92% (17 of 1,841) after confirming
hiragana, unchanged by searches and all five shelves. The collapsed search layer
had intercepted a click; removing its hit region restored first-click access.
[Open explanation](linux-overall-popup.png) · [Search](linux-overall-search.png).

Word and kanji rows had the same 50 px base height. Wrapped captions used
60 px on the narrow layout. The native app showed all five translations in
[In the classroom](linux-classroom-peek.png) and [dark mode](linux-classroom-dark.png).
The card was still visible [68 ms after release](linux-classroom-exit.png)
and was removed on completion, including on a release outside the target.
These measurements are for GTK, not WinUI.
