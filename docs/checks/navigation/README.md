# Navigation, teaching order and interaction checks

For the later change from mixed chapters to eight stages with static topic
headings, see [My Path: stages and actual lesson starts](../stages/README.md).
The chapter screenshots and timings below document the earlier build.

These checks compare the **unreleased working copy**, not a fresh checkout of 3.4.0,
with the integrated changes. Tests use generated or scratch learners. The original
[My Path checks](../path/README.md) describe an earlier implementation; they are not
evidence for the new interactions.

## Evidence by requirement

| Scope | Implementation and checks |
| --- | --- |
| 1 | Native SwiftUI tab bar, SF Symbols and the template 字 image. [Palette samples](iphone-palette-bars.png), [gesture evidence](Apple.md). No custom hit testing of the tab bar. |
| 2–3 | One entrance per committed selection. A compact transition has 14 pt of movement over 200 ms; a regular one fades for 170 ms. The page shell stays still. See [Apple](Apple.md), [Android](Android.md) and [desktop](Desktop.md). |
| 4–6 | Reuse the current settings and bounded query snapshots, invalidate writes, cancel stale page requests and retain the last coherent page. No Reading preload. [Timing and invocation counts](Apple.md). |
| 7–8 | Header, resize, disabled animations, reduced motion, colour, keyboard and large type are separate from the native navigation gesture. See platform limitations below. |
| 9–12 | [Instrumented navigation](Apple.md) and [engine benchmark](Performance.md). Motion recordings are delivered separately, not represented by the still images. |
| 13 | My Path, Kanji, Hiragana, Katakana and Words share a disclosure presentation. Only Cards has level/status switches. The four content libraries keep the lesson editor. |
| 14 | The course meter follows the selected sequence, not the browsed level. Mixed chapters count completed lessons. Confirmation of a partially studied alphabet preserves real work and supplies explicit provenance for missing knowledge. |
| 15–17 | [Topic generation](../../WORD-TOPICS.md), [every topic and exclusions](../../WORD-TOPICS-REPORT.md), [matched profiles](course.md), [search and memory](Performance.md). |
| 18 | [Editor](../../screenshots/mac-quick-grid.png), [native menu](mac-quick-chooser.png), [focus after moving](mac-quick-focus.png). No picker screen or second modal. Only Done writes. |
| 19 | [Native SpringBoard](Widget.md), [Pixel Launcher](Android.md). Arrows stay halfway up the surface. Kana and whole-word answers are not character readings. |
| 20–21 | [Engine protocol](../../../spec/ENGINE-PROTOCOL.md), [build steps](../../BUILDING.md) and native checks below. |
| 22 | This report records trade-offs, verified environments and gaps. No release or repository publication. |
| Peek follow-up | [Mac release frames](mac-peek-exit.png), [outside release](mac-peek-outside.png), [phone release](iphone-peek-release.png), [lesson](iphone-peek-lesson.png). Release starts the fade without waiting for another click. The non-interactive exit cannot own a new press. |

### Latest follow-ups

* **Peek:** [toolbar before](mac-peek-toolbar-before.png) · [sidebar before](mac-peek-sidebar-before.png) →
  [960 pt](mac-peek-wide.png) · [720 pt](mac-peek-narrow.png) · [opening](mac-peek-opening.png) ·
  [release](mac-peek-closing.png). [Method and measurements](Apple.md#check-the-whole-window-not-just-the-card).
* **Course completion:** [Mac explanation](mac-overall.png) · [narrow search](mac-path-narrow-search.png)
  · [iPhone, both scripts confirmed](iphone-overall-explanation.png) · [iPad](ipad-overall-explanation.png)
  · [GTK](linux-overall-popup.png). The ring counts completed built-in lessons, while
  [the local bar](iphone-known-hiragana.png) reports only the current shelf or stage.
* **Rows and translated previews:** [personal lessons](mac-path-personal.png) · [classroom search](mac-path-classroom.png)
  · [iPhone](iphone-lesson-peek.png) · [iPad](ipad-lesson-peek.png) · [Android](android-topic-search-peek.png)
  · [GTK](linux-classroom-peek.png).
* **Mobile launch:** [iPhone to Learn](iphone-handoff.png) · [iPad to Lessons](ipad-handoff.png)
  · [Android phone](android-launch-dark.png) · [Android tablet](android-launch-tablet.png).
  These are frames of actual launches. Separate movies include the transitions.

## What changed in the course

The same static lesson ID resolves in Words and the path. All 49 previous starter
lesson IDs, titles and ordered references survived. The full catalogue contains
**118 topics, 1,156 lessons and 6,847 of 11,036 spellings**. It was regenerated
twice; the generated module, word index, lesson file, widget table and attribution
file matched byte for byte. The publication checks verify membership, references,
spelling prerequisites and the stable registry. The unit suite also actually starts
each of the 1,156 word lessons and exercises its words, including lessons longer
than a single automatic turn. This is independent of the simulation.

A static chapter is not an assignment of every word in it. An eligible slice can
be one word. Manual work updates the same memory, without granting character credit
or enrolling the entire chapter. Personal cohorts already in a backup remain
addressable. A mixed review with no single lesson retains a course anchor.
See [learning rules](../../LEARNING.md#my-path) and [word selection](../../WORDS.md).

## Matched 90-day study

[Full per-profile metrics](course.md) · [Baseline observations](course-before.jsonl)
· [Final observations](course-after.jsonl) · [Harness](../../../tools/simulation/course.ts)

Nine profiles, seeds 1/2/3, 90 days, 25 minutes per day. The harness uses the same
synthetic memory model, spelling prerequisites and dictionary at both endpoints.
The learner starts on 5 January 2026, with audio and ten new items per day, using
all kana groups and the same three initial kanji levels. A modelled first encounter
costs eight seconds; answers use the exercise's estimated duration. The first word
is flagged to check removal by later real practice. Retention excludes warm-ups.
Queue estimates are means over the final five days. The two queues can overlap;
they are not additive. The 500-known profile starts with many same-age memories;
its backlog dominates the aggregate. “Both” and “medium” intentionally have the
same starting conditions. These are simulations, not human efficacy estimates.

| Equal-weight mean of 27 runs | Baseline | Isolated topic | Unbounded refill | Final |
| --- | ---: | ---: | ---: | ---: |
| Newly remembered signs | 120.7 | 121.0 | 116.0 | 117.4 |
| Introduced words | 304.4 | 211.0 | 318.4 | 317.2 |
| Remembered words | 287.9 | 199.0 | 297.4 | 296.4 |
| First-attempt retention | 74.2% | 72.6% | 74.2% | 74.7% |
| Outstanding course rows | 69.8 | 71.4 | 70.0 | 68.8 |
| Due word rows | 3.9 | 4.4 | 5.0 | 4.2 |
| Questions / day | 152.5 | 147.7 | 153.1 | 152.8 |
| Minutes / day | 24.9 | 24.9 | 24.9 | 24.9 |

[Isolating one topic](course-isolated.jsonl) often spent a turn on one eligible
word. [Filling every spare slot](course-unbounded.jsonl) restored vocabulary
throughput but added review pressure, particularly on resumed lessons. The final
policy groups related words inside the existing ranked window, does not refill a
resumed cohort and admits only readable material. The last run also includes the
editorial corrections, so it is not a single-variable ablation of the refill policy.

The novice still saw a word in session 2, first katakana on day 15.3 and first
kanji on day 31 on average. There were zero unseen prompts or unmet prerequisites.
There is a cost: the novice retained nine fewer new signs and 6.7 fewer readings
while remembering 10.3 more words. The medium learner retained fewer signs **and**
words even with higher retention. The poor-handwriting profile gained 49.3 words.
Aggregate readable spellings fell from 2,155.4 to 2,135.1. Do not interpret the
average retention improvement as a gain in every profile or an FSRS change.

## Native lesson views

The earlier Mac column uses retained window captures of the preceding working
build. These are visual references, not pairs of identical learner fixtures.
The new images are window captures of the built app or simulator screenshots.

| Shelf | Earlier Mac | Updated Mac | Phone / tablet |
| --- | --- | --- | --- |
| My Path | [Before](mac-before-path.png) | [New learner](mac-path-new.png) · [First words](../../screenshots/mac-word-lessons.png) | [Phone](iphone-path-new.png) · [Tablet](ipad-path-new.png) · [Folded](ipad-path-folded.png) |
| Established | [Before](mac-before-established.png) | [Current lesson](mac-path-established.png) | [Android](android-path-established.png) |
| Kanji | [Before](mac-before-kanji.png) | [Levels](../../screenshots/mac-lessons.png) | [Phone](iphone-path-kanji.png) · [Tablet](ipad-path-kanji.png) |
| Hiragana | [Before](mac-before-hiragana.png) | [Families](../../screenshots/mac-hiragana-lessons.png) · [Known](mac-hiragana-known.png) | [Android](android-hiragana-known.png) |
| Katakana | [Before](mac-before-katakana.png) | [Separate shelf](mac-katakana.png) · [After confirming hiragana](mac-path-known.png) | [Android](android-path-katakana.png) |
| Words | [Before](mac-before-words.png) | [Topics](../../screenshots/mac-word-topics.png) · [Narrow](mac-words-narrow.png) | [Phone](iphone-path-topics.png) · [Tablet](ipad-path-topics.png) |
| Word lesson | — | [Search](mac-path-search.png) | [Phone](iphone-path-word-lesson.png) · [Tablet](ipad-path-word-lesson.png) |

[Mac, iPhone and iPad observations](Apple.md) · [Android checks](Android.md)
· [All five GTK shelves and window checks](Desktop.md) · [SpringBoard](Widget.md)

## Verification matrix

All figures below are local results, not a claim of testing every model or
every combination of settings. Counts of UI scenarios refer to distinct cases
across runs. Corrected cases were rerun; do not add retries to the totals.

| Target | Verified |
| --- | --- |
| Shared engine | Typecheck, engine bundle, reproducible content generation, rebuilt protocol vectors and **569/569** Vitest tests. An initial run on the installed Node 24.16.0 stopped with a native process fault. The successful run used an isolated Node 24.14.0 and a single worker at a time. |
| .NET | **102/102** shared tests. GTK build and live interactions under Xvfb, including hold, release, drag, keyboard, narrow and wide layouts. See [desktop](Desktop.md). |
| Windows | C# compiled against WinUI references. The full build reached the Windows-only XAML executable and failed on Linux arm64. No XAML, packaging or live Windows validation. |
| Android | **51/51** JVM tests, app and instrumentation APKs, **68/68** phone scenarios and **26/26** tablet subset on API 37. After fitting the dropdown to whole rows: **4/4** phone and **2/2** tablet checks. The course header and preview reruns passed 8/8 on each layout; the launch pass added 3/3. See [Android](Android.md). |
| Apple builds | XcodeGen, signed local macOS debug build with an isolated identifier, iOS Simulator and generic iOS device build without signing. The engine, word index, credits and widget catalogue in the Mac bundle matched the prepared files. **64/64** Mac unit tests. |
| iPhone 17e simulator | 13 main UI scenarios across two runs. The first run failed its drag test. All seven follow-up tests passed, including drag, choice, cancellation, relaunch, large type, creation from My Path, search state and release of a held word. The last launch, lesson and accessibility run passed **8/8**; two dark reruns also passed. Separate tab scrubbing and system widget checks are in the Apple reports. |
| iPad Air 11-inch simulator | **9/9** cases: both orientations, disclosures, page order, search alignment, known kana, Saved, Back, exam, shortcuts, reorder, persistence. The subsequent launch, layout, search and rotation checks passed **7/7**. This was not a Stage Manager or external display test. |

### Quick Practice at a glance

| Platform | Dropdown | Reorder and focus |
| --- | --- | --- |
| Mac | [Native menu](mac-quick-chooser.png) · [Discarded intermediate panel](mac-quick-chooser-intermediate.png) | [Saved Characters](mac-quick-focus.png) |
| iPhone | [Editor](iphone-practice-editor.png) · [Menu](iphone-practice-choices.png) | [Diagonal insertion](iphone-practice-reordered.png) |
| iPad | [Editor](ipad-practice-editor.png) | [Diagonal insertion](ipad-practice-reordered.png) |
| Android | [Menu](android-practice-menu.png) | [Phone](android-practice-focus.png) · [Tablet](android-practice-focus-tablet.png) |
| Linux | [GTK menu](linux-quick-anchored.png) | [Reordered](linux-quick-reordered.png) |

No personal progress database, signed-in Home Screen or existing emulator was used
as a fixture. There was no physical phone or tablet, new Apple developer provisioning,
Windows session or macOS desktop widget placement. No claim is made for spoken
accessibility output, every accessibility preference combination, a guaranteed
touch-to-pixel time or a measured count of compositor frame drops.
