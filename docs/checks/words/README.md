# Words, Cards and Lessons — verification

Changes after 3.4.0. [Scope checklist](../../WORDS-CHECKLIST.md) · [Course rules](../../WORDS.md) ·
[Protocol](../../../spec/ENGINE-PROTOCOL.md) · [Main gallery](../../../README.md#features)

## What changed

- **Navigation:** Learn → Lessons → Cards → Exercises → Reading → Progress, then Settings
  where it is a destination. Five-tab layouts keep Learn, Lessons, Cards, Progress and Settings.
  Page identity is not the tab index.
- **Cards:** the books button filters the current query in place. Saved intersects the
  category, progress, search and applicable kanji level. No Collections window, Difficult
  toggle or Readable filter. Words shows paged spellings, readings when different, a
  gloss, mastery and separate mark targets. Hold the text to peek; open the full card
  directly or from Peek. Exam uses the entire filtered selection, not just the visible page.
- **Lessons:** this first pass measured 15 thematic lessons covering 107 distinct
  entries. [My Path](../path/README.md) supersedes this layout and expands the library
  to 49 lessons in 25 sections. The editor and detail action store ordered
  dictionary references, not copies of a word's memory. No inferred word JLPT grades.
- **Learn:** a vocabulary turn can follow the first vowels. Compounds and words with
  kana endings become more prominent once the spelling is familiar. The lesson preview,
  admission rules and actual launch share a planner. A new word has a card, a silent
  first check, a reminder on error and, where possible, a mixed board. Only subsequent
  graded answers train the five skills. The four stages for a new character remain intact.
- **Practice, Reading and widgets:** one mark for the word across all uses. Saved is
  independent of the course. Difficult raises the target to at least 95%; after flagging,
  a lapse restarts recovery. The same skill needs successful graded practice on three
  different days, at least seven days of stability and no unresolved weak skill. Viewing
  the entry, tracing, hints, exams and widgets do not count.

## Results at the same daily time budget

For a beginner the first vocabulary card moved from **session four to session two**.
The first new katakana arrived on day 15.3 vs 16.0, and the first kanji on day
31.0 vs 31.7. Average time was 24.5 vs 24.6 minutes/day. There were slightly
more prompts, not fewer (144.7 vs 139.1, including ungraded work).

This was **not a gain on every measure**. The learner met 289 vs 361 words and
remembered 266.7 vs 281.0 by the model's threshold. The fraction retained among
those introduced rose from about 78% to 92%. This is different from first-attempt
review accuracy (77.1% → 78.4%). The independent human model retained 108.3 vs
110.0 signs, 71.0 vs 46.7 on/kun topics and could decode 1,650.3 vs 1,610.7
spellings by character coverage. Compounds rose from 52.6% to 73.3% of new
vocabulary. The mean number of due word rows left after study fell from 268.2 to
2.9. The old policy could leave a skill overdue without explicitly bringing it
back; the new planner budgets these reviews before adding more new words.

Across all 27 runs the number of new words missing a spelling prerequisite went
from 622 to zero. All 27 sampled flags cleared, none before day three. At most
0.33% of prompts targeted the first flagged word as their primary graded target.
The absolute number of remembered words fell in **all** profiles. The strongest
gains were in retained readings, not the number of words seen. In the known50
profile there were 121.0 remembered readings vs 48.7, but only 302.0 remembered
words vs 396.3. For poor handwriting, retention slipped from 75.5% to 74.9%
and outstanding course rows rose from 9.9 to 23.0. The overloaded known500
fixture retained only 31.0 readings vs 48.0 and had 551.8 outstanding course
rows vs 534.0. This remains a limitation rather than a measured improvement.
The stricter familiarity gate, extra warm-ups and previously deferred skill
reviews each consume opportunities for novel words. The pilots below tested
the admission trade-off, not the isolated causal contribution of each change.

For a future trial, compare shorter handwriting blocks for learners with a large
writing backlog and a better-calibrated initial memory for familiar signs. Do
not silently credit the words or remove their spelling prerequisites. Three
seeds are not evidence for a universal improvement or a forecast for a person.

Median repeated word search in the JSON bridge fell from 15.43–16.17 ms to
0.84–0.88 ms across the five fixtures. Cold opening of the empty learner's
catalogue cost 15.45 ms vs 7.92 ms: the first request builds a lookup table.
These are engine timings, not measured native frame times.

## How to read the simulation

[All nine profiles, before / after / delta](course.md) · [Original runs](course-before.jsonl) ·
[Updated runs](course-after.jsonl) · [Measured engine latency](latency.md)

The first baseline was run before changing the planner. The archived baseline was
replayed with the same instrumented runner to include both queues and a common
readability denominator. To reproduce with Node and the content of each revision,
replace /path/to/old with a separate checkout of 79d5fd1, with dependencies installed:

```sh
node tools/simulation/course.ts /path/to/old > before.jsonl
node tools/simulation/course.ts . > after.jsonl
node tools/simulation/courseReport.ts before.jsonl after.jsonl > course.md
node tools/simulation/libraryPerformance.ts .
```

- Three paired random seeds (1, 2, 3; memory seeds offset by 1,000), 90 local days
  from 5 January 2026, voice available, default Smart profile, ten new signs per day,
  N5/N4/N3 and all kana groups. Sessions continue until work runs out or the 25-minute
  budget is spent. A final task may slightly overrun. Introductions cost eight seconds;
  questions use the [existing task costs](../../../tools/simulation/studyDays.ts).
- New, hiragana, both, known50 and known500 have medium ability, with zero, one or
  two alphabets supplied and optionally 50 or 500 kanji. The ability comparisons
  start at kanji with both alphabets. Thus **both and medium are the same control**,
  not two independent samples. The supplied skills are marked known in the engine
  but receive only a single initial exposure in the simulated human. This is a
  particularly severe stress test for known500, not a model of a fluent reader.
- [Simulated recall](../../../tools/simulation/HumanMemory.ts) uses exponential forgetting
  separate from FSRS. Remembered means at least 80% recall probability on day 91.
  Signs use a meaning/sound proxy, excluding the seed set. Readings are on/kun topics,
  including initially supplied topics. A word is a single simulated memory, **not**
  five independent human faculties; writing also exercises stroke topics. Actual
  progress stores the five skills separately. Readable means all spelling components
  of an entry in the same 11,036-word index are learned, not that its meaning is known.
- A board counts as one prompt. Retention is the first graded, non-retry prompt per
  target and skill on a day after a previous graded day. Warm-ups consume time but
  cannot inflate that measure. A board uses the lead target for that aggregate.
  Outstanding course rows count due signs and everyday words. Due word rows count
  distinct shown words with at least one due skill. The queues can overlap; do not
  add them. Both average the last five days, after studying. Spelling shares use
  separate script patterns and need not sum to 100%. Four retired substitutes are
  excluded from the natural kana numerator on both sides.
- The first word was flagged in each run. This probes one recovery per learner;
  it cannot establish an optimal threshold for every learner. Separate regressions
  cover same-day guesses, other weak skills, reflagging, merge and removal.

## Compatibility and regressions

An isolated learner generated by the actual 3.4.0 engine at 79d5fd1 had six familiar
signs, a custom hiragana lesson including きゃ, four ordered shortcuts and a graded
review of あい. The current engine imported [that export](../../../tests/fixtures/words-3.4.0.json)
and reopened the saved rows.
The old practice survived; the two marks followed the explicit identity to 愛 without
granting reading credit. Removing the flag and merging the stale export twice did not
restore it. The suite also checks different words studied offline, repeated merges,
lesson edits and removal, stable cohort identity, independent skill memories and exam
history. These are local protocol and storage checks, not a live cloud sync test.

Issues caught in checks included a last kana row starved by daily vocabulary turns,
a word exam that allowed a drawing hint, a writing pad that tried to restart after
giving up on the final exam question, stale exam eligibility when a bookmarked
set changed size or members, an outside click that failed to close GTK Peek and GTK
focus moving to a different page when the sidebar collapsed. The minimum-width
drawing and tile layouts were checked again after fixing horizontal clipping.

## Pilot decisions

The [saved pilot runs](pilots.json) illustrate why there is no fixed percentage of
word work. These are experiments, not independent validation sets.

- An early extra graded pass after every word's warm-up left only 229 remembered
  words in the first novice seed. A looser single-retrieval policy reached 313
  remembered words on average but delayed the first kanji to day 36.3 and left
  only 88.7 new signs remembered. Simply maximising word count displaced signs.
- Reserving room for both queues even when a compound practised the same kanji
  left only 192.3 remembered words. The adopted admission policy accounts for
  kana prerequisites and makes a separate estimate for learned kanji.
- A one-session-per-day regression test then exposed a final kana row that could
  wait behind a succession of short vocabulary sessions. Giving signs *every*
  morning regardless of available time got the novice only 98.7 signs and 248.3
  words. The planner now considers whether the previous day's practice fit one
  session. For longer kana study days it can service short word reviews first.
  Kanji can be introduced individually rather than holding space for an entire row.

## Native checks

All checks used a separate learner, snapshot or temporary database. The images below
are captures of native running apps, not recreated UI. The historical Mac comparison
is the existing 3.4.0 gallery capture. The mobile and GTK before captures use the
older build. Unchanged screenshots elsewhere in the project are not evidence for
the new feature.

| Area | Captures |
| --- | --- |
| Before | [Mac Collections](mac-collections-before.png) · [Android](android-before.png) · [GTK](linux-before.png) |
| Mac course | [Learn](../../screenshots/mac-learn-words.png) · [First word](mac-first-word.png) · [Check](mac-word-check.png) · [Editor](mac-word-editor.png) · [Personal lesson](mac-word-personal-lesson.png) |
| Mac catalogue | [Kanji](../../screenshots/mac-cards.png) · [Hiragana](../../screenshots/mac-hiragana-cards.png) · [Katakana](../../screenshots/mac-katakana-cards.png) · [Words](../../screenshots/mac-words.png) · [Saved](../../screenshots/mac-saved-words.png) · [Empty](mac-empty-saved-words.png) |
| Mac sizing | [Sidebar open](mac-narrow-sidebar-words.png) · [Collapsed](mac-narrow-saved-words.png) · [Narrow Peek](mac-narrow-word-peek.png) · [Wide Peek](../../screenshots/mac-word-peek.png) |
| Mac exams | [Search](mac-word-search.png) · [Preview](mac-word-peek-search.png) · [Setup](mac-exam-word-setup.png) · [Test](mac-exam-word-question.png) · [Feedback](mac-exam-word-feedback.png) · [Result](mac-exam-word-result.png) |
| iPhone | [Learn](../../screenshots/iphone-learn.png) · [Words](iphone-words.png) · [Peek](iphone-word-preview.png) · [Full entry](../../screenshots/iphone-word.png) · [Saved query](iphone-saved-word-search.png) · [During practice](iphone-marks-question.png) · [Result](iphone-word-exam-results.png) |
| iPad | [Learn](ipad-learn.png) · [Lessons](ipad-lessons.png) · [Cards](ipad-cards.png) · [Words](ipad-words.png) · [Peek](ipad-word-preview.png) · [Details](ipad-word-details.png) · [Restart](ipad-marks-after-relaunch.png) |
| iPad writing exam | [Setup](ipad-word-exam-setup.png) · [Question](ipad-word-exam-question.png) · [After the first kanji](ipad-word-exam-part.png) · [Results](ipad-word-exam-results.png) |
| Android phone | [Saved](../../screenshots/android-saved-words.png) · [Peek](../../screenshots/android-word-peek.png) · [Large text](android-large-peek.png) · [Detail](android-detail.png) · [Dark list](android-words-dark.png) |
| Android lessons | [Editor](android-word-editor.png) · [Draft guard](android-confirm-discard.png) · [Lesson](android-word-lesson.png) · [Card](android-word-intro.png) · [Exercise](android-word-exercise.png) · [Marks](android-marks.png) · [Exam setup](android-word-exam-setup.png) · [Writing](android-word-exam.png) · [Results](android-word-exam-results.png) |
| Android size and widgets | [Resized](android-resized-dark.png) · [Wide Peek](android-wide-saved-peek.png) · [Source selection](android-widget-config.png) · [Pixel Launcher after bookmark removal](android-widget-refresh.png) |
| Android tablet layout | [Words](tablet-words.png) · [Saved](../../screenshots/android-tablet.png) · [Details](tablet-word-detail.png) · [Your Course](tablet-your-course.png) · [Topics](tablet-word-lessons.png) |
| Linux library | [Words](linux-words.png) · [Search](linux-word-search.png) · [Saved](linux-saved.png) · [Peek](linux-word-peek.png) · [Detail](linux-word-detail.png) · [Narrow dark](linux-smallest.png) |
| Linux study | [Topics](linux-topics.png) · [Lesson](linux-word-lesson.png) · [Editor](linux-editor.png) · [Exercise](linux-check-narrow.png) · [Exam](linux-exam.png) |

### What was exercised

- On Mac, accessibility geometry assertions check the 38 pt books control and
  an 8 pt gap between the mark hit rectangles. Tested 720 pt with a manually
  opened and collapsed sidebar, and a larger window. The main Mac gallery uses
  1600 × 1134 PNGs with transparent corners; the four corner alpha values were
  inspected, not just the presence of an alpha channel.
- The original iPad UI test found the results heading but the screenshot also showed
  a stale writing-pad error in front of it. The fix binds feedback to the outgoing
  question instead of the next step. The rerun explicitly selected Writing with
  美術館, submitted a partial answer, checked for a hidden model and reading, and
  checked that the results did not have a modal error. The same exam restrictions
  apply to each pad, not just the first part.
- Android: on an isolated API 37 launcher, two real word widgets retained different
  sources, positions and answers. Wrapping back from the first Saved word selected
  the fifth. Removing it selected the next remaining word with the answer hidden;
  Difficult kept 美しい and its revealed answer. A wide-to-phone resize preserved a
  draft; a separate resize kept the selected tab, text query, Saved state and result.
  After shutdown and an in-place debug APK upgrade both widget cursors and reveal
  states survived. On [the second part of 日本](android-word-exam-partial.png) the first
  blank is dimmed rather than giving away the kanji, and there are no hint controls.
  The phone suite first reported a timeout trying to click a bottom bar hidden by
  scrolling. The rerun used a real swipe to bring navigation back into view.
- GTK: 18 smoke interactions in an actual Linux ARM64 GTK / libadwaita process
  under Xvfb. Checked hold, secondary click, keyboard, outside dismissal, narrow
  dark and wide light layouts, sidebar clicks, selection on resize and a 350 px
  exercise. A separate final [writing exam](linux-word-exam.png) for 学校 hid
  both hints and the reading before [feedback](linux-word-exam-feedback.png).
  The Xvfb capture is not a Windows screenshot.
- WinUI: the Windows project reached the native markup stage but the host returned
  `XamlCompiler.exe: Exec format error`. A separate C# compile with markup and
  packaging disabled passed. That is not a complete Windows build or UI check.

## Builds and test results

Resource-intensive runs were serial. Apple and Android test builds used disposable
profiles. Repeated tests below describe the particular scenario rerun and are not
counted as new independent coverage.

| Target | Result |
| --- | --- |
| Engine and content | Rebuilt decks and the search index. TypeScript typecheck passed, 541/541 tests passed in 36 files and the shared scenario vectors were regenerated. Replayed the 3.4.0 migration against the built bundle. |
| .NET | 94/94 shared tests passed, including the real engine vectors and multi-part exam guard. Linux build and separate WinUI C# compilation: zero errors and zero warnings. Full Windows build blocked at the XAML compiler, as detailed above. |
| macOS | XcodeGen, Debug app and embedded widget built. Verified the local signature and compared bundled engine and search index to the project. 50/50 unit tests; 5/5 focused UI tests on a separate bundle ID. |
| iPhone | iPhone 17e simulator. Five initial UI checks passed; the targeted Words, Saved, Peek, Back and exam flow passed again after the layout changes. |
| iPad | iPad Air 11-inch simulator. Three targeted checks passed. After visual inspection, reran the writing exam separately, now with a multi-part answer and an assertion against stale alerts. Generic simulator and unsigned iPhoneOS builds passed. |
| Android | Debug and test APKs built; 42/42 local tests. The initial 54 device cases included 51 passes, two optional-recording assumptions and the hidden-navigation timeout. All four follow-ups passed, including the corrected case and a new multi-part writing exam. Across both runs: 53 different passes, two skipped. Tablet layout: 9/9 at 1728 × 1152 on the resized API 37 emulator. Verified packaged engine, index and vectors against the originals. |

## Limits

No personal desktops, learner profiles or cloud accounts were used. The Apple
extension was built and its snapshot and cursor code were tested, but it was not
installed on a personal desktop or verified on SpringBoard in this run. Physical
devices, production signing, real folding hardware, stylus latency, every palette
and font size, full VoiceOver/TalkBack interaction and all reduced-motion
combinations were not exercised. The stock Android test image lacked a usable
Japanese voice. The app still requests system speech on mobile and does not
bundle optional recording packs. The Windows C# check does not validate XAML,
packaging, visual layout or input on Windows.

The verified Mac app was started on Cards with a separate scratch learner after
the checks. No personal progress file was opened for the gallery. Test Android,
iPhone and iPad sessions and the temporary GTK container were stopped. No commit,
push or release was made.
