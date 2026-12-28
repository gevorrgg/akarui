# Apple navigation and interaction checks

## Method

These are local measurements, not performance guarantees. I used a fresh isolated profile on
a disposable compact iPhone simulator (iOS 27.2) and a separate, sandboxed macOS process at
960 × 760 pt. The comparison used the same learning engine for both sides. Test-only probes in
a throwaway source copy recorded monotonic timestamps for the committed selection, view
appearance, decoded content, engine invocations and resident memory. No tracing, event
injection, artificial delay or test database was added to the production app.

The phone runs used XCUITest and Simulator video. On Mac, a diagnostic driver assigned the
same observable selection as the sidebar. ScreenCaptureKit recorded the isolated application,
not the user's desktop. Quick Practice and Peek used local window mouse events and native menu commands, not direct calls
to the views' actions. These are software tests, not a hardware latency measurement.

## What the recordings established

* The supplied video used the previous order of Lessons and Cards. On the current baseline,
  the same dragging defect was reproducible. The label followed the system selection but
  the app had already coloured each image according to the **committed** selection using
  `.alwaysOriginal`. UIKit could not interpolate that image. The replacement supplies template
  images, including the custom 字, and leaves both colours to the native bar and the app tint.
  Frame inspection during forward, reverse and whole-bar drags showed the outgoing icon
  losing its tint with its label and the destination acquiring both, in light and dark
  appearances. For a direct Learn → Settings scrub the engine did not load any intermediate
  page. A diagnostic unselected-tint override was unnecessary and was not shipped.
* macOS bypassed the old transition entirely. The compact implementation listened only for
  changes, including on views that had not mounted when the selection changed. It also
  depended on a second loading event. A tab could be mounted with its final values and its
  real content arrive **after** the transition. The trace confirms that sequencing; it cannot
  establish how SwiftUI combines its internal transactions. A committed visit now owns a
  single keyframe entrance, including on first appearance. Only scrolling content moves
  (14 pt, 200 ms in compact mode); regular presentations fade in place (170 ms). The initial
  opacity is 65%, not zero. Reselecting, resizing and loading are not visits.
* Settings requested and decoded the same schema already available at startup. On the first
  baseline tap the request took 12.2 ms end-to-end, including 0.5 ms in JavaScript.
  The original 1.6 s delay was **not** reproduced. The redundant loading gate was real, but
  native first layout was the larger cost in this trace. Settings now opens from the current
  settings snapshot, with no visit-time settings query.
* Cards initially mounted with no grid model. In the first baseline tap, its empty grid
  appeared at 169.0 ms and the populated grid at 295.6 ms; the actual browse invocation
  took 1.5 ms. Video also showed a title and filters without cards. In the warm-start
  comparison the first grid already contained its data. A cache miss now presents a
  coherent loading state rather than a misleading empty result. Learn primes the default
  Cards, My Path and Progress snapshots serially after its own data is ready. Searches and
  subsequent dictionary pages are not retained. Reading is not preloaded.

## Measurements

Milliseconds from **selection commit** to first content appearance in the view hierarchy,
not from physical finger-down to a composited or fully interactive frame. First and repeated
visits have different costs. These are individual matched traces, not medians.

| Run / endpoint | Before | After |
| --- | ---: | ---: |
| iPhone tap, first Settings | 173.4 | 156.0 |
| iPhone tap, first populated Cards | 295.6 | 300.5 |
| iPhone scrub, first populated Cards | 251.9 | 120.6 |
| iPhone scrub, repeated Cards (two visits) | 30.8 / 96.5 | 81.1 / 18.4 |
| iPhone scrub, first Settings | 209.3 | 328.3 |
| iPhone scrub, repeated Settings | 21.8 | 14.6 |
| Mac, first populated Cards | 125.8 | 44.0 |
| Mac, repeated Cards (two visits) | 48.9 / 29.4 | 30.5 / 29.1 |
| Mac, first Exercises | 96.2 | 95.3 |
| Mac, first Reading shell | 29.9 | 27.6 |
| Mac, first Progress | 89.2 | 52.5 |
| Mac, first return to Learn | 56.7 | 52.4 |
| Mac, next return to Learn | 24.2 | 22.3 |

The equivalent phone scrub sequence issued **12 → 5** engine invocations including startup:
settings 3 → 1, home 5 → 0, and one each of open, browse, decks and statistics.
The Mac sequence went from **15 → 10**. Resident samples at first / last committed selection
were **455 / 432 → 442 / 331 MiB** on the simulator and **145 / 214 → 158 / 206 MiB**
on Mac. This is not peak allocation or proof of a memory saving: memory pressure differed
between runs.

Some cold visits were slower even without a second request. In particular, the ordinary
first Cards tap did not get faster and cold Settings varied by more than 100 ms. The benefit
was elimination of empty intermediate grids and repeat queries, not a universal speedup.
A separate stress run requested ten confirmed selections 135 ms apart; slow first mounts
delayed that sequence. Intermediate keyframes changed direction on return to Learn, and
the final selection settled. This was an application-selection stress test, **not** a second
physical gesture test. The first cold Lessons frame could arrive more than 370 ms after
commit. Captured video and SwiftUI keyframe callbacks cannot reliably count compositor drops,
measure first touch feedback or establish a ≤50 ms end-to-end latency guarantee.

## Quick Practice baseline

The original editor's empty sheet appeared after 16.0 ms, but its populated content appeared
after **330.4 ms** on first open and **309.1 ms** on reopening. The first `quick.list`
request took 2.0 ms including 1.0 ms in JavaScript. The second presentation transaction,
not one second of engine work, dominated the visible wait on this Mac. The baseline recording
includes choosing a replacement, a drag attempt, saving and reopening. The original drag
did not establish a completed reorder under the local event driver.

## Scope

The system bar was exercised with confirmed taps, held drags, midpoint and off-bar releases,
a repeated tap and scrolling. The new compact tab-order / revisit and scrub tests passed.
The first baseline tap test stopped at an obsolete assertion about a system Lessons title;
the existing title is a custom header. The corrected test checks the New Lesson action.
The paired scrub traces cover the complete sequence. No claim is made here for a physical
iPhone, VoiceOver output, every accessibility combination, a particular
compositor frame rate, or a real touch-to-interactive deadline.

## Final tab and Peek checks

A further run with the new catalogue passed both the confirmed-tab sequence and, after
fixing an issue found during that run, the hold-and-release scenario. The first attempt
revealed that dragging outside a button could leave click suppression active when the
system never sent a release click. Suppression now expires at the end of that native event.
The next tap (including a tap too brief for a separate SwiftUI pressed-state update)
opens the full page again.

In the updated-catalogue tap run, first / repeat Settings measured **107.7 / 15.5 ms**
and first / repeat Cards **163.6 / 14.0 ms**. These are follow-up observations, not
substitutions in the matched comparison above. Sampling the returning Cards transition
in the final film at 195 px width showed non-empty body content throughout. The dark
pixel bounds of the central heading remained at x = 74–75 through 119 px (the first
pixel crossed the threshold during the fade); its centre changed by at most half a
sample pixel while the body moved. The sampled appearance settled in about 200 ms.

The fresh-profile touch test searched for 美しい, held and released it, repeated the hold
with a drag, visited Lessons → Words → Basic greetings and repeated the two gestures on
おはよう. It then opened the complete word page with a tap, returned to Cards, verified
the retained query and opened 美しい with a tap. The trace contained four Peek openings
and only the two intentional full-detail requests. The element stayed at the same vertical
position. The Simulator film contains intermediate exit frames: the text, background,
rounded surface and soft shadow fade together.

The corresponding Mac film shows an ordinary release on ようこそ, a new press 81 ms
later, a drag out of the row, the Basic greetings lesson and a hold on おはよう in its
detail. The first logical release was observed 1.6 ms after mouse up; a separate
150 ms ease-out removes the visual layer. Frame inspection showed intermediate opacity
after both an ordinary release and cancellation outside the row. Only a subsequent short
click opened the full page. Animation-disabled and Reduce Motion branches remove the
layer without a custom transition. The 14 initial targeted tests passed before this final
cancellation correction; the subsequent device-interaction check exercised the corrected
implementation.

A separate diagnostic pass applied all eight real palettes through settings in light
and dark appearances while Cards was selected. All 16 captured tab bars showed matching
icon and title tint. The same run disabled app animations and changed the committed
selection seven times; the keyframe probe recorded no non-resting offsets. This is not
a claim that every palette was tested during an interactive drag or that assistive
technologies were run.

## Quick Practice: final native menu and keyboard run

An intermediate experiment used a tall fixed popover with a search field and a second
row of position controls. Inspecting the opening frames showed why the visible top
jumped: a 372 pt panel expanded above a tile with only approximately 310 pt between
it and the window edge. This was a placement and presentation issue, not a new engine
query. The final Mac implementation uses an AppKit dropdown anchored to the clicked
tile. It has the tile's minimum width, real menu-item checkmarks and the system's
type-ahead and scrolling. No search or reorder rows are interleaved with exercises.

| Edit action → all four tile appearances | Before | Final |
| --- | ---: | ---: |
| First open | 330.4 ms | 38.7 ms |
| Reopen after Done | 309.1 ms | 22.4 ms |
| Reopen after Restore Defaults → Cancel | not recorded | 27.2 ms |
| Additional `quick.list` calls per open | 1 | 0 |

These times exclude the rest of the native sheet animation; they do not measure the
first composited frame. The clock started in the Edit button's action and stopped
at the last tile's SwiftUI appearance callback. The second, screenshot-only run
independently measured 37.5 ms for the first opening.

Checks in the isolated Mac app:

* Escape dismissed the first menu, not the editor. The second dropdown offered
  Words and the unused choices, excluding the three other pins. The driver invoked
  the real Saved Characters menu item through AppKit's public menu action, not by
  writing the draft. A menu can extend below the app window, as the native desktop
  capture shows. The safety crop of the video ends at the application window.
* The keyboard test initially failed. The tile did not acquire SwiftUI focus,
  and an arrow included the numeric-pad modifier as well as Option. After making
  the tile focusable and comparing only user chord modifiers, Option+Down on the
  **new** tile moved it from position two to four. The recorded rounded focus
  border now follows the same shape as the tile, without the previous square outline.
* Done issued one `quick.save`. The order on Learn and after reopening was
  Characters, Handwriting, Listening, Saved Characters. Restore Defaults changed
  only the draft; Cancel and another reopening restored the saved order with
  no second save. Escape then dismissed the editor.
* The first local-event driver could not complete a system drag. A subsequent
  macOS XCUITest did: the app accepted a leftward insertion, Done, process restart,
  Restore Defaults and Cancel. Another run opened the native menu from **each**
  of the four tiles, checked that the other three choices were absent, escaped
  and dragged in all four diagonal directions. No drag opened a menu. The system
  test separately replaced Words with Saved Characters and used Option+Down
  without another click. The Mac drag film shows that native reorder, not a
  simulated change to the draft model. The test waits for the actual rendered
  frame because the first attempt sampled a tile in mid-animation.

The diagnostic Mac processes exited and the isolated compact simulator was shut
down. Personal profiles and the user's running application were not used as test targets.

## Final input and layout regressions

The focus ring and fill share a single continuous path inside the pressed
label, so the press transform affects both. While dragging, highlighting the
destination takes precedence over keyboard focus. A further instrumented run
measured 36.6 ms on first open and 25.4 ms after Done. These are the same
appearance milestones as above, not physical touch or compositor latencies.

The iPhone test exposed a difference between SwiftUI Menu and a regular button:
the menu began tracking the held touch before a drag could commit. UIKit now
presents the native menu at the tile **after** button activation. The drag
recognizer can win instead. [iPad editor](ipad-practice-editor.png) ·
[Characters moved across the diagonal](ipad-practice-reordered.png).
On compact phones the label has more space and the editor uses the same page
and tile surfaces as Learn.

On Mac the title and category group were checked during repeated switches with
Animations both on and off. Replaying a scroll offset on a shelf that had never
been scrolled put the next heading under the toolbar. Only deliberate scrolling
now opts into restoration. [Heading hover](mac-heading-hover.png) ·
[Established path](mac-path-established.png) · [Same lesson on Learn](mac-matching-learn.png)
· [Medium](mac-path-medium.png) · [Narrow](mac-path-narrow.png).
A native menu attached to + now lets the learner choose material before an editor
opens; previously a disappearing confirmation could swallow its presentation.

## Mac: course header and lesson previews

The built-in course counts its lessons once. The same summary survived switching
shelves and searching. On the 960 pt window, the Lessons title was within 0.5 pt
of the content centre [with the sidebar](mac-overall.png), and exactly centred
[without it](mac-path-wide-hidden.png). The same check passed at 720 pt with
the [sidebar open](mac-path-narrow-sidebar.png), [hidden](mac-path-narrow.png)
and during [search](mac-path-narrow-search.png). The native course button announces
the summary and whether the explanation is expanded. A single-line lesson preview
does not change its study order. [Personal lessons](mac-path-personal.png) ·
[Classroom search](mac-path-classroom.png).

### Check the whole window, not just the card

The original lesson overlay stopped at the controls. Lifting the overlay to the
detail column exposed two other edges: the [52 pt toolbar boundary](mac-peek-toolbar-before.png)
and the [sidebar boundary](mac-peek-sidebar-before.png). The mark next to the
sidebar was the start of the 12% dim layer, **not** an increase in the shadow
cast by the system sidebar. For example, the recorded grey levels at the sidebar
rim and first shadow pixel were 252 and 214 while held (difference 38).

One non-interactive overlay now belongs to the native tab window, spanning the
toolbar and both columns. Only the card is aligned to the measured detail column.
Its rounded background casts the shadow into an oversized drawing surface, with
64 pt of transparent space inside the animating group. The drawing, shadow
and scrim are retained for the 150 ms exit fade. No overlay consumes the release.
This also avoids relying on the root tab's environment in pushed lesson details.

The final Mac UI test ran at **960 × 760** and **720 × 760**. In each size it
held the same word lesson with both sidebar states, then a word inside a lesson,
a kanji lesson, a sign inside it, a sign and a word in Cards, and a word in
Exercises → Difficult cards. Each release left the toolbar frame and source row in
place; both outside and inside releases were exercised. The mouse was not used
to click a dismissal button. The recordings include the system recording indicator.

| Grey samples across the native edge (sidebar / rim / shadow / page) | Before hold | Held | Released |
| --- | --- | --- | --- |
| [960 pt](mac-peek-wide.png) | 248 / 255 / 243 / 255 | 219 / 224 / 214 / 224 | 248 / 255 / 243 / 255 |
| [720 pt](mac-peek-narrow.png) | 248 / 255 / 242 / 255 | 218 / 224 / 213 / 224 | 248 / 255 / 242 / 255 |

These are frame samples, not an accessibility contrast metric. The edge was at
147.5–148 pt in the final recordings. The rim-to-shadow difference stayed at
10–11 when held. At x=230 pt the adjacent rows immediately above and below
the toolbar boundary (y=103/104 physical pixels) matched through opening, hold
and exit. [Opening frames](mac-peek-opening.png) · [Closing frames](mac-peek-closing.png)
· [Word detail hold](mac-peek-word.png) · [Character hold](mac-peek-kanji.png)
· [Difficult Words](mac-peek-collection.png).

## Mobile launch and resume

The native launch screen and the first in-app surface share the centred Akarui
logo and system background. No minimum duration is imposed. A quick launch may
finish before a UI test can even locate the logo. These are real simulator frames:

| Destination | Light | Dark | Transition to content |
| --- | --- | --- | --- |
| iPhone | [Logo](iphone-launch-light.png) | [Logo](iphone-launch-dark.png) | [Learn](iphone-handoff.png) |
| iPad | [Logo](ipad-launch-light.png) | [Logo](ipad-launch-dark.png) | [Lessons](ipad-handoff.png) |

The first short recordings captured the logo but ended too soon to verify the
handoff. The follow-up recordings continue through the first usable page. The
launch tests also checked a non-default destination using the test route, return
from the background with the shortcut editor still open, and the visible error
from a deliberately missing fixture. A launch argument is not an external URL test.
The final subset passed 8/8 on iPhone, 2/2 dark reruns and 7/7 on iPad, including
the surrounding Lessons checks. [Phone preview](iphone-lesson-peek.png) ·
[Tablet preview](ipad-lesson-peek.png).

The repeat Mac hold test on the gallery build also passed (42.075 s). These
window-only captures show the [lesson with the sidebar](../../screenshots/mac-lesson-peek.png)
and [dictionary word without the sidebar](../../screenshots/mac-word-peek.png).
They were taken during a real mouse hold without starting a screen recorder.
