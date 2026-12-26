# Interface polish: verification

## What changed

1. **Learn** starts the saved profile directly. Exercise Settings still changes the
   permanent profile. The known-alphabet action remains below the course button.
2. **Quick Practice** has four equal slots. Replacement, drag reordering and reset are
   draft edits. Cancel discards them and Done saves them. The engine returns the default
   set with the catalogue so the apps do not carry their own copies of the list.
3. **Cards** shares tile geometry within each app. On Mac the base square is 72 points,
   with an 8-point gap. Only the kana chart can shrink to fit five sounds.
4. **Kana** remains one scrolling chart per alphabet under Basic, Voiced and Combined.
   A label sits directly above its first visible tile. Each line centres independently.
5. **Titles** use the first sound of the original row, not the first visible sound.
   The engine joins family names with “ + ”. Custom names and saved IDs are unchanged.
6. **Page headers** align to the content column; a sidebar is outside that column.
7. **Search** only claims its button width when closed. On narrow screens the field
   can move to a separate line rather than displace the title.
8. **Navigation** uses Learn, Lessons, Cards, Exercises, Reading, Progress. Compact
   phone tabs retain their original destinations. Start Exam stays on the left in
   Cards only. Lesson creation and search remain on the right.
9. **Layout** changes are presentation state, not keys for reloading the active
   library. Filters and script changes continue to use the existing request guards.
10. **Compatibility**: the four-slot projection is read-only until the learner saves.
    Earlier backups with shorter or longer pin lists remain importable. No change to
    FSRS, scheduled exercises, course transitions, lesson membership or exam rules.

## Before

Mac captures from the previous build, with separate test progress:
[Learn](checks/polish/before-learn.png) · [editor](checks/polish/before-editor.png) ·
[Cards](checks/polish/before-cards.png) · [minimum-width Lessons](checks/polish/before-lessons.png).

## 11. Platform checks

- **Engine:** type checking, 482 tests and regenerated command vectors. The suite loads
  empty, short, long and retired-ID lists from real backup JSON, checks a second export,
  and reopens a custom kanji profile after character practice. Both kana scripts have
  assertions for all 17 lesson names, unchanged voiced aliases, custom names containing
  “row”, and abbreviated chart labels after filtering.
- **Android:** 26 unit tests, application and test APKs. Six device scenarios across
  phone and tablet runs on a temporary AVD. The first drag check found that two pointer
  events before the next layout could move a shortcut past its intended neighbour.
  Positioning by destination fixed this; the repeated check reopened the database and
  verified the saved order and unchanged preferences. The chart-to-lessons test also
  passed on rerun. The tablet check visited all seven navigation entries and measured
  title centres. The temporary emulator was stopped.
  [Learn](checks/polish/android-learn.png) · [editor](checks/polish/android-editor.png) ·
  [Katakana](checks/polish/android-katakana.png) · [short rows](checks/polish/android-combined.png) ·
  [search](checks/polish/android-search.png) · [tablet sidebar](checks/polish/android-tablet.png).
- **.NET and Linux:** 85 shared tests passed. Linux compiled. The GTK smoke harness
  recorded 37 activations in light mode and 39 in dark mode without failures under
  Xvfb, including a pointer drag, Done and rereading the saved order. On six sidebar
  destinations the maximum title offset was 0.5 px. At 375 px the chart used 56 px
  squares; at 830 px they were 70 px. At 400 px search moved to the second line.
  [Learn](checks/polish/linux-learn.png) · [editor](checks/polish/linux-editor.png) ·
  [Lessons](checks/polish/linux-lessons.png) · [Combined](checks/polish/linux-combined.png) ·
  [search](checks/polish/linux-search.png).
- **Windows:** the WinUI C# sources compiled with XAML compilation disabled. The
  full build stopped at the Windows-only XAML compiler (Exec format error on Linux
  ARM64). This is not a packaged Windows build or a visual check on Windows.
- **Mac:** XcodeGen, the macOS build, 28 unit tests and 15 distinct UI tests passed.
  Native UI tests
  checked drag reordering across launches, cancellation, replacement, restoring
  defaults and starting the saved session after Quick Practice. All three scripts
  used 72 × 72 pt tiles; five- and three-character lines were centred, with the
  row name aligned to the left edge of the first tile.
  [Start](checks/polish/learn.png) · [Continue](checks/polish/continue.png) ·
  [editor](checks/polish/editor.png) · [replacement](checks/polish/replace.png) ·
  [Kanji](checks/polish/kanji.png) · [Hiragana](checks/polish/hiragana.png) ·
  [Katakana](checks/polish/katakana.png) · [three tiles](checks/polish/short-row.png) ·
  [Voiced](checks/polish/voiced.png) · [Combined](checks/polish/combined.png).
  A further eight Mac UI scenarios covered the six sidebar selections, both library
  shortcuts, switching with animations on and off, narrow filters, custom lessons,
  saved shortcuts, and an exam including search and the last result. An empty filter
  or an out-of-category search result left Start Exam disabled.
  [Custom slots](checks/polish/custom-pins.png) · [Kanji lessons](checks/polish/kanji-lessons.png) ·
  [Katakana lessons](checks/polish/katakana-lessons.png) · [Kanji search](checks/polish/kanji-search.png) ·
  [ineligible search](checks/polish/filtered-search.png) · [last exam](checks/polish/last-exam.png).
- **iOS:** the generic iOS build succeeded with code signing disabled. Three iPad
  mini simulator tests passed, covering navigation and selection, centred titles,
  the exam action and inline search alongside the new lesson action.
  [Learn](checks/polish/ipad-learn.png) · [Lessons](checks/polish/ipad-lessons.png) ·
  [Cards](checks/polish/ipad-cards.png) · [compact prompt](checks/polish/ipad-search.png) ·
  [inline lesson search](checks/polish/ipad-inline.png). Both search scenarios passed
  again after measuring the prompt against the space available at the current text size.
- **iPhone 17e simulator:** seven UI scenarios passed, covering replacement and Done,
  exam setup and completion, the last result, selected tabs, kana libraries and
  creating and launching a custom lesson. On the phone Cards fitted the field
  beside the title; Lessons kept “+” in place and moved the field below.
  [Learn](checks/polish/iphone-learn.png) · [editor](checks/polish/iphone-editor.png) ·
  [Cards](checks/polish/iphone-cards.png) · [search](checks/polish/iphone-search.png) ·
  [Lessons](checks/polish/iphone-lessons.png) · [last exam](checks/polish/iphone-exam.png).
  The zero in the last capture is intentional: the UI test submitted “I don't know”.
  With Accessibility Large text, the four buttons kept equal dimensions in a
  [single column](checks/polish/large-practice.png); [Lessons](checks/polish/large-lessons.png)
  retained its centred heading and both actions. After the first visual check showed
  the title squeezed between the preview and the count, lesson names and details were
  given the full row below the preview at accessibility sizes.

## 12. Header measurements on Mac

At 720 pt wide with a 208 pt sidebar, the content centre was x = 464 pt.
In the original 2× captures, the centre of the visible **Lessons** lettering moved
from x ≈ 379.75 to 464.75 pt. That is an offset of about 84 pt before, under
1 pt after. This comparison uses the horizontal ink bounds of the title, not
the middle of the free space between buttons.

In a separate accessibility-frame check, the maximum absolute offset on the six
pages was 0.75 pt relative to the centre of the Learn action. Opening search did not
move the centre. With the sidebar hidden, Lessons, Cards and Reading were within
0.25 pt of the window centre. Opening Lessons with ⌘F, entering か, resizing from
1100 to 840 to 720 pt and typing き without clicking again produced かき. Escape
closed the field. A temporary command trace showed one initial lesson load and
one search for か, no further library requests while resizing. Tracing was removed
before delivery. This checks duplicate requests and placement, not frame times.

A separate drag test widened the sidebar from 208 to 348 pt in a 720 pt window.
The field moved below the title, then returned to the toolbar when the sidebar
narrowed. AppKit initially selected the entire query on the new line. After the
fix, typing か, き and く across the two moves produced かきく without refocusing.
The final rerun passed all four window layout checks and the exam scope check.

| State | Captures |
| --- | --- |
| Minimum window, light | [Learn](checks/polish/light-learn.png) · [Lessons](checks/polish/lessons.png) · [Cards](checks/polish/light-cards.png) · [Exercises](checks/polish/exercises.png) · [Reading](checks/polish/reading.png) · [Progress](checks/polish/progress.png) |
| Search with the sidebar | [Open](checks/polish/search-lessons.png) · [1100 pt](checks/polish/wide-search.png) · [840 pt](checks/polish/medium-search.png) · [720 pt](checks/polish/narrow-search.png) |
| Wide sidebar | [Second-line search](checks/polish/wide-sidebar.png) |
| Search without the sidebar | [Cards](checks/polish/no-sidebar.png) |

## 13. Delivery and verification boundaries

The build and test batches ran serially. Counts describe distinct scenarios across
runs, not a claim that every native UI test ran. The final passing checks include
reruns after fixing the Android drag target, Mac search focus and iPad placeholder.
The custom lesson and exam checks used isolated test profiles. Lesson searches on
Apple retain the last list while a query settles, but stale rows cannot be opened.

The visual checks cover both appearances on Mac and GTK, Android phone/tablet
layouts and iPhone/iPad simulators. They do not certify every colour palette, font
size or OS version, a physical touchscreen, Windows rendering or frame pacing on
every display. The layout tests compare actual accessibility frames, not mockups.
