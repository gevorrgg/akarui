# Android navigation and interaction checks

## Reproduction

A disposable API 37 arm64 emulator ran the debug APK and the instrumentation APK. The
phone viewport was 1080 × 2280 at 420 dpi; the tablet viewport was 1728 × 1152 at
220 dpi. Compose tests used a fresh in-memory learner and reading history. The launcher
checks used two existing **test** widget instances, outside the test activity. No personal
launcher or study profile was used.

The [previous path](../path/android-new.png), [previous topics](../path/android-topics.png),
[previous advanced learner](../path/android-established.png) and
[previous shortcut editor](android-practice-before.png) are captures of the preceding
implementation, not reconstructed images. They are not a timed A/B run. The current
activity captures below come from the Android UI tests. Launcher captures come directly
from Pixel Launcher; the four geometry comparison images are downscaled for this report.

## Navigation

Android already had a native Compose navigation suite, page transitions independent of
the bar/rail and a separate transition for entering a study session. Replacing those with
an Apple-like control would not have addressed the repeated work. The previous Settings
screen fetched its schema even though the app had already loaded it. Learn likewise
discarded the home projection returned by opening the engine, and leaving a composition
discarded non-default queries and loaded reading rows.

Settings now uses its live values and schema. Learn uses the opening projection only if
no write has committed and the local minute still matches. The navigation shell retains
one Learn, Progress and Exercises projection, the last Cards page per category and the
currently loaded portion of Reading. It does **not** start the reading library at launch.
Progress changes replace the cache, overlays retain their source page, and Saved
membership checks wait for pending mark writes. A tab visit restores subpages and search;
a deliberate shortcut to a specific settings screen or calendar takes precedence.

## Lessons and Quick Practice

| Check | Activity captures |
| --- | --- |
| Initial and established target | [New learner](../../screenshots/android-path.png) · [Mid-course, dark](android-path-established.png) · [Tablet](../../screenshots/android-path-tablet.png) |
| One-level disclosures | [Folded](android-path-folded.png) · [Numbers expanded](android-path-expanded.png) · [Search](android-path-search.png) |
| Separate libraries | [Kanji](android-path-kanji.png) · [Hiragana](android-path-personal.png) · [Katakana](android-path-katakana.png) · [Words](../../screenshots/android-topics.png) · [Words, tablet](android-topics-tablet.png) |
| Confirm a partly learned alphabet | [Path: 104/104](android-path-known.png) · [Library: Marked as known](android-hiragana-known.png) |
| Local shortcut draft | [Phone](../../screenshots/android-practice-grid.png) · [Tablet](android-practice-tablet.png) · [Large type](android-large-pins.png) |
| Replacement and focus | [Attached dropdown](android-practice-menu.png) · [Saved Characters](android-practice-focus.png) · [Tablet](android-practice-focus-tablet.png) |
| Hold-only preview | [Cards](../../screenshots/android-word-peek.png) · [Lessons](android-lesson-word-peek.png) · [Large type](android-large-peek.png) · [Release frames](android-peek-release.png) |

Lesson tests check the actual first visible target against Learn, restore the list's
scroll offset across search, details and tab changes, and assert 71/71 Basic and 33/33
Combined without granting a word. The first user-created lesson must also be visible
when returning to an untouched library; a scrolled library restores its anchor instead.
The shortcut grid renders the four pins and available choices from the same home response.
There is no editor-open engine request. Each tile anchors its own Material dropdown
through the native open/close transition. It contains only the available exercise names
and the checked current name. Focus and drag use the same rounded Material button border
as the tile background. Reordering stays on the tile: drag, Ctrl+arrows or a TalkBack custom action.
The editor tests cover cancellation, persistence and independent exercise preferences.

A word uses the same held overlay as a character and a lesson. Touch tests keep a real
pointer down for the capture, move it beyond the row and release it, or cancel the gesture.
The flag and bookmark are independent controls, outside the gesture target. Release
ends the hold immediately, without opening details; a separate ordinary tap opens them.
The window-sized layer retains the card while card, shadow and backdrop fade together
over 150 ms. There is no wait before the fade and no deferred callback that can close
a subsequent hold. System motion scale and Akarui's Animations switch are respected.

## Motion evidence

System animations were enabled for two native Android screen recordings delivered
separately. The temporary phone ran the installed app outside the test activity.

* `android-peek.mp4`: two holds on ようこそ and こんにちは, then a normal tap that opens
  ようこそ. The last fully held and first clear frames are at 2.058/2.211 s and
  3.804/3.970 s. These intervals include capture quantization; they are not measures
  of finger-to-screen latency. The [frame strip](android-peek-release.png) uses original
  frames 48, 49, 51, 53 and 55 (zero-based). Separate paused-clock UI tests sample
  pixels in the card, shadow area and backdrop before and during release, interrupt
  the transition with another hold and verify both motion-off paths.
* `android-quick-practice.mp4`: open Edit, open the second tile, dismiss just its dropdown
  with Back, reopen it, replace Words with Saved Words, drag Characters diagonally
  from the first to the fourth slot, save and reopen. The new order is Saved Words,
  Handwriting, Listening, Characters. The test profile's original defaults were restored.

## System card deck

[Before](../widget/android-both.png) · [Current configuration](../../screenshots/android-widget-config.png) ·
[Saved and Difficult Words](../../screenshots/android-widget-words.png) ·
[山 and 美しい, dark](../../screenshots/android-widget.png) · [150% text](android-kanji-large-type.png)

Pixel Launcher UIAutomator bounds, in physical pixels, **before resizing the screenshots**.
Both actions were 116 × 126 px. The x values in this table are the centers of the hit
targets, not the centers of the smaller, outward-aligned chevrons.

| Top widget | Bounds | Left / right center x | Both center y, hidden / shown | Captures |
| --- | --- | ---: | ---: | --- |
| Small | (50,423)–(521,916) | 119 / 452 | 670 / 670 | [Hidden](android-kanji-small-closed.png) · [Shown](android-kanji-small-open.png) |
| Medium | (50,423)–(776,916) | 119 / 706 | 670 / 670 | [Hidden](android-kanji-closed.png) · [Shown](android-kanji-open.png) |

The widget midpoint was y = 669.5 px. The action centers stayed within half a pixel,
with symmetric margins to pixel rounding. The heading and glyph centered on the same
axis. Changing the size reduced the number of alternatives for 一 without dropping On
or Kun. A swipe followed by disclosure selected the visible card. Repeated taps in
both directions reset disclosure without altering the other instance. A rapid burst of
three taps and a sequence with 200 ms gaps succeeded. A stress burst of ten shell tap
commands without any gap advanced six positions; launcher delivery at that rate is not
guaranteed. Unit tests also cover multiple actions carrying an older render revision.

The one-word case was checked with a real inflated RemoteViews layout, not with a
separate launcher installation. The tests check semantics and custom actions, not a
spoken TalkBack session. They do not measure physical touch-to-display latency,
compositor frame drops, other launchers, or system tint overrides. Instrumentation
disabled the system animation scales for stable-state checks, except for the dedicated
test clock and the live recordings described above.

## Results

* `testDebugUnitTest assembleDebug assembleDebugAndroidTest`: 49 unit tests passed.
  The engine bundle, word index, credits, widget catalogue and shared study scenario were
  byte-compared with the APK assets.
* A full phone run passed 68/68 tests in 168.3 s. The tablet subset passed 26/26
  in 67.2 s, covering My Path, custom lessons, navigation, the editor, menu, keyboard,
  accessibility actions, held previews and widget geometry.
* The first native recording showed the top edge of a ninth label at the bottom
  of the 420 dp dropdown. The final ceiling is 400 dp: eight standard Material rows
  plus vertical padding. It limits the viewport, not the size of individual rows.
  After rebuilding, 4/4 phone and 2/2 tablet checks passed (12.1 s and 7.6 s),
  including scrolling to the final option from all four anchors. The published
  recording and dropdown capture use that final build.
* The reruns covered insertion of a first personal lesson while the outgoing list was
  still mounted, keyboard reordering after leaving touch mode, and propagation of
  the 180% test font scale into the editor's separate window. Earlier checks also
  exposed a stale first Learn after pre-render writes and a test that assumed leaving
  Exercises discarded its open subpage. Both were corrected and retested.

## Follow-up: progress, translated previews and mobile startup

The follow-up exercise passed 8/8 cases in each of the phone and tablet layouts,
including the shared overall indicator, shelf selection and previews.
[Lesson with translations](android-topic-search-peek.png) ·
[Entry and release](android-peek-first-exit.png). The header uses the engine's
whole-course denominator and a separate local bar. Quick Practice still uses its
own four saved slots.

After the launch changes, the debug app and test APK built with **51 JVM tests**
and **3/3** focused instrumentation cases passing. An isolated API 37 emulator
showed the existing brush glyph in [light](android-launch-light.png) and
[dark](android-launch-dark.png) phone starts, on a [tablet](android-launch-tablet.png),
and on a [reader launch](android-launch-reader.png) with animation scale zero.
The four recorded cold activities reported 4338, 4584, 3460 and 3390 ms of
instrumented emulator TotalTime respectively. This includes recording and emulator
overhead, not real device latency or a deliberate hold. A warm start resumed the
existing task. Android 8–11's XML fallback, physical hardware, mid-launch rotation
and process restoration deep in a document were not exercised.
