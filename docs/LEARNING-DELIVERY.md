# Learning, Quick Practice and Cards exams

**26 December 2026 · Pre-release verification.** See the [later interface checks](INTERFACE-POLISH.md)
for the final four shortcuts and revised controls. The starting tree already had the
beginner course, kana families, four introduction steps, custom lessons, matching layout
and recommendations. These were retained, extended and checked, not credited as new work.
The native Windows build and some hardware checks remain open.

- [Requirements 0–24](IMPLEMENTATION-CHECKLIST.md) · [Visual comparison and gallery](LEARNING-SCREENS.md)
- [All 12 paired simulation profiles](LEARNING-COMPARISON.md) · [72 individual runs](learning-simulation.csv)
- [Learning rules](LEARNING.md) · [Reading](READING.md) · [Protocol](../spec/ENGINE-PROTOCOL.md)
- [Desktop verification](DESKTOP-CHECKS.md) · [Project status](PROGRESS.md)

## The three entry points

| Entry | What happens | What it changes |
| --- | --- | --- |
| Learn | Start or continue the automatic course. The preview is derived from a private, unstarted study plan. | Normal study progress, independently graded skills and scheduled reviews. |
| Quick Practice | Tap a pin. The active profile supplies the question budget. No duration selector, confirmation or answer countdown. | The skills actually practised. Editing pins does not change exercise preferences or the course. |
| Cards → Start Exam | The shelf, JLPT level, strength filter and search determine eligible cards. Only mode and count are requested. | Exam preferences, a completed attempt and error signals. No study credit, daily consumption, FSRS change or course change. |

## What changed on each page

- **Learn (§§1, 2, 9).** The script picker is gone. The large current sign, lesson, row preview,
  progress, upcoming work and estimated minutes sit above Start/Continue. A small session menu
  remains. New learners follow hiragana → katakana → kanji. The two confirmed “I already know…”
  actions advance in order; there is no second Skip command. Browsing and studying a manual
  lesson do not select a different course. Today's question target reuses the existing daily
  setting. Local calendar activity supplies current/best streaks and active days.
- **Quick Practice (§2).** Characters, Words, Handwriting and Listening initially. Edit lets the
  learner pin available exercises or Difficult Cards, drag to reorder, remove or restore defaults.
  Disabled audio and script-specific entries do not silently disappear from saved preferences.
  A brief display in a visual-memory exercise is still part of its prompt, not a time limit.
- **Cards (§24).** Grouped kana tiles and existing filters remain. The launcher and latest score
  share a row. The sheet offers supported modes only and remembers the previous count and mode.
  Its numeric entry also supports keyboard submission on iPad. See exam rules below.
- **Lessons (§4).** Status icons, learned fractions, progress, due counts and contextual actions
  distinguish upcoming, started, completed and due material. Future lessons remain accessible.
  Basic and marked rows stay in the same family but not necessarily the same session. The two
  scripts and their custom editors stay separate; きゃ is one unit. Search and add remain available.
- **Exercises and settings (§§5, 13).** Keep the library, likes, profile selection and settings;
  no duplicate JLPT exam launch. Current and Recommended values are independent. A per-control
  reset uses the engine's recommendation. Difficult Cards separates marked, frequently missed
  and repeatedly confused signs. Compare uses real glyphs, audio where available, stroke models
  and a six-question contrast drill. It is available on demand, not after every miss.
- **Study (§§6–8, 10).** Per sign: card → guided drawing → clean pad → four distinct choices.
  The mixed board follows the last new sign when two or more labels can be matched. These steps
  have descriptive progress labels, not graded increments. A missed check reopens the card before
  trying again. Regular practice retains delayed error recovery. Ink is smoothed for display, not
  substituted for the input used by the judge. Direction, undo, clear, feedback, reference and
  stroke replay are kept separate from blank recall. Match rows share a height, with equal-width
  wrapping tiles. A submitted answer cannot be rewritten to improve a score.
- **Results (§§9–11).** First-attempt accuracy excludes introduction steps and retries. Time, new
  material, mistakes, newly readable spellings and appropriate follow-up actions are based on the
  completed session. New does not mean mastered. Compact drills do not require a full course recap.
- **Reading (§11).** Finished and opened texts are counted separately. The reader shows measured
  vocabulary recall apart from spelling coverage. Native clients exclude opened texts and fetch
  lightweight profiles in a batch. The engine chooses a relevant text from at most 60 excerpts
  using recent material, familiar signs, whole-text kanji coverage and known words. No suitable
  text means no recommendation. The Mac flow opened ねこといぬ from a real summary.
- **Progress (§12).** Script and JLPT totals, time, answers, retention, active days, known words,
  readable spellings, skills with practice links and a chronological exam history. Trends are
  comparisons in percentage points, not estimates of mastery of the entire alphabet.

## Vocabulary and error handling (§§3, 5–6)

Words is a separate activity, not a character quiz with words as decoration. Only familiar
spellings from the relevant script enter a round. The first hiragana row already permits あい,
いえ, うえ and あお. Priority includes due and weak skills, level, common vocabulary and recent signs.
Show the spelling, reading, gloss and pronunciation before a new word's first test. Use dictionary
examples, translations and kanji breakdowns only where available. A limited pool changes the form
of the question rather than supplying ambiguous or out-of-script answers.

Meaning, reading, listening and handwriting use separate evidence in the same FSRS model. Activities
include forward/reverse choice, reading choice and typing, listening, matching, tile reconstruction
and writing when ready. Reading a word does not credit its first letter. A revealed reading is not
unaided recall. “Readable” is about the component signs; knowing a word requires actual recall.

Repeated confusions combine both directions, within one script: at least three mix-ups representing
at least 5% of attempts, or five mix-ups. Dated pairs expire after 45 days. Repeatedly missing a
card on two completed exams within 30 days can also put it in the difficult set. Practice on that
set or a pair is separate from an exam. Marking a card remains the learner's decision.

## Exam behaviour (§24)

- Mixed is the initial mode. Recognition, Reading, Writing, Listening and Matching are offered
  when there is material. Counts are 10, 20, 50, All or a custom integer from 1 to 10,000.
  A board counts as one question, not one question per pair. All covers the eligible set; its
  question count can therefore differ from the card count.
- Deal without replacement while possible. Mixed cycles through shuffled eligible skills.
  Only an exhausted pool or a remaining singleton in matching requires reuse. Small sets can
  use typed responses instead of underfilled choices. Ambiguous writing prompts are excluded.
  No new-material cards, guided writing, pre-answer hints, timers or automatic retries.
- The result shows right and wrong totals, elapsed time, percentage by tested skill, responses
  and corrections for mistakes, and comparison to the previous matching scope, mode and size.
  All compares with All even if the number of boards changed. A mistake opens its character.
  Practice Mistakes targets the missed signs; Retake reshuffles the exam plan. Done returns to
  Cards. Cancelling an incomplete exam does not save a result.
- Progress retains completed attempts, dates, categories, mode, counts, scores and comparable
  changes. Cards shows the latest completed score for the open scope across modes. Summary-only
  response details are not a permanent replay log. A wrong drawing has a judgement and reference
  symbol, not a permanent copy of the learner's ink.

## Learning experiment (§19)

The paired runs used 90 days, three equal seeds, four profiles and three separate scripts.
The 25-minute daily ceiling was held fixed, **not** the time actually used. Example: weak
katakana, means of three runs. The day-91 recall criterion is an independent simulated
probability of at least 80%, not the app's “seen” flag.

| Measure | Before | After | Difference |
| --- | ---: | ---: | ---: |
| Signs seen | 104.0 | 104.0 | 0 |
| Isolated sounds recalled | 14.3 | 93.7 | +79.4 |
| Signs writable | 103.0 | 101.7 | −1.3 |
| Words studied | 210.3 | 218.3 | +8.0 |
| Words recalled | 208.3 | 213.0 | +4.7 |
| Questions/day | 125.4 | 138.7 | +13.3 |
| Writing questions/day | 37.7 | 33.4 | −4.3 |
| Reviews/day | 86.6 | 95.0 | +8.4 |
| Minutes/day | 22.4 | 24.0 | +1.6 |
| Correct on scheduled reviews | 68.7% | 66.7% | −2.0 pp |
| Mean outstanding queue/day | 5.4 | 6.9 | +1.5 |
| Mean queue, final five days | 0 | 0 | 0 |

The earlier 29 → 14 report was investigated, not taken as the new baseline. This version
reproduced 14, 16 and 13. Dictating and reading whole words postponed isolated sound reviews
without directly asking for those sounds. The new schedule reserves that credit for direct tests.
After successful independent writing the next redundant automatic trace can become graded recall.
Explicit tracing, error recovery and due reviews remain available. Derived rows keep the full
introduction but require less routine repetition. The controlled alternatives and trade-offs are
in the [comparison](LEARNING-COMPARISON.md). The weak hiragana sound count rose 32.0 → 98.3,
but its recalled words fell 170.0 → 166.3. Poor-hand katakana writing fell 87 → 84 and strong
kanji words 550.3 → 545.3. These are not human outcomes. The experiment covers ordinary study,
not extra time in Words or Exam.

## Verification (§§14–22)

| Target | Evidence in this working tree |
| --- | --- |
| Engine | TypeScript check; regenerated decks and character lookup, engine bundle and vectors. 475/475 tests in 29 files, up from 420 at baseline. Single-worker rerun avoided a worker crash during parallel native checks. |
| .NET 10 | 83/83 shared tests including backups, sync, vectors and the real after-study selector. Linux Debug built. GTK under Xvfb: 31 activations, no failures on the final run. |
| Windows | The normal build reached the Windows App SDK and failed to execute its Windows XAML compiler on Linux ARM64. A separate C# compilation without XAML and the entry point passed with no errors or warnings. This is **not** a WinUI build or a visual check. |
| Android | Debug app and Android-test packages assembled. 26/26 unit tests. Across runs, 36 distinct device tests on a separate AVD: phone, resized tablet and synthetic folds, progress, speech, matching, dashboard, route, reader and shared vectors. A final nine-test subset included engine parity, storage, audio, Reading and Exam. |
| Mac | XcodeGen and Debug build. 28/28 unit tests; 18 distinct UI tests passed across runs including reruns of failures, a complete あいうえお session, Words, Compare, Reading, custom lessons, rapid library switches, reduced motion, settings, pin persistence and exam history on relaunch. |
| iPhone/iPad | Generic iOS build without signing. iPhone 17e: 16 distinct non-optional UI cases passed across runs, including all pages in both orientations and an entire session. The separate opt-in README screenshot tour was skipped; the history fixture was run on Mac. iPad mini: layout, families, pin editing and a one-question exam. The iPhone 18 Pro Max also passed the layout and custom-exam checks. iPhone Duo ran the layout and exam flows, but its screenshots were black and are not visual evidence. |

Isolated test databases, simulated history, an independent Android emulator and temporary Linux
data were used. No learner database was erased. The pre-change Mac reader still displayed local history
with a named test profile. That capture is excluded from the gallery; named test profiles now
have their own reading history too. No commit or push.
Some platform checks preceded the last narrowly scoped changes; the counts are distinct passing
cases across the verification cycle, not a claim of a single full cross-platform run.

## Measured response times (§14)

The [measurement driver](../tools/measureInteractions.ts) can be run with
`node tools/measureInteractions.ts` at the root of either tree. Each starts an engine with both
alphabets marked known, audio enabled, a fixed clock and an empty external review log. The same
script was run against the untouched baseline and the new content and engine. For each command
we timed the first request in the sequence and 25 repeats, including JSON encoding and decoding.
Numbers are **before → after, milliseconds**, the median of each statistic across five alternating
pairs of fresh Node processes after native builds finished. First request is not a cold OS cache.

| Operation | First | Warm median | Warm p95 |
| --- | ---: | ---: | ---: |
| Learn | 0.44 → 0.56 | 0.27 → 0.26 | 0.38 → 0.59 |
| Cards: hiragana | 1.06 → 1.19 | 0.25 → 0.27 | 0.60 → 0.51 |
| Cards: N5 | 0.09 → 0.13 | 0.04 → 0.05 | 0.05 → 0.09 |
| Lessons: kanji | 7.37 → 5.90 | 1.56 → 1.93 | 2.22 → 2.45 |
| Lessons: katakana | 0.63 → 1.35 | 0.09 → 0.25 | 0.14 → 0.45 |
| Open Ka + Ga | 1.16 → 1.23 | 0.09 → 0.11 | 0.14 → 0.17 |
| Open 水 | 2.70 → 2.19 | 0.47 → 0.47 | 0.72 → 0.90 |
| Search water | 116.23 → 6.58 | 10.70 → 0.02 | 15.49 → 0.05 |
| Reading profile | 0.68 → 0.49 | 0.35 → 0.29 | 0.55 → 0.53 |
| Progress | 100.09 → 14.85 | 4.38 → 1.04 | 6.13 → 1.57 |
| Settings | 0.40 → 0.42 | 0.06 → 0.08 | 0.10 → 0.11 |
| Exercises | 0.30 → 0.32 | 0.09 → 0.11 | 0.14 → 0.15 |
| Start a session | 2.59 → 1.36 | 0.28 → 0.33 | 0.60 → 0.60 |
| Open ぬ pad | 0.39 → 0.42 | 0.14 → 0.14 | 0.26 → 0.20 |

The largest savings come from searching a compact spelling/meaning index rather than loading all
levels, memoizing the last search, narrowing the candidate lessons before full scoring and reusing
coverage and retention across chart changes. These gains are not uniform: returning lesson status,
due and difficulty costs more on repeated raw library requests. Native views reuse complete
responses, discard obsolete requests and keep the previous content and header in place.
The profile is synthetic; a large SQLite review log, the graphics compositor, hardware input,
navigation and frame timing are **not** included in this table.

For sensitivity to load, an additional paired run during simulator startup measured 208.34 → 11.65
ms for the first search and 110.79 → 26.27 ms for the first statistics request. The much earlier
single pre-change observations were 67.51 and 44.61 ms respectively. Only compare like-for-like
runs. [GTK measurements](DESKTOP-CHECKS.md) include view construction and show that a cold Progress
load can still exceed 100 ms. No claim is made that every visible interaction meets that target.

## Problems found during the checks

- A restored backup could leave the previous course's preview in memory. Key the preview by
  learner and revision, and ignore superseded native loads.
- A recently reviewed skill could start an empty drill; explicitly selected practice can use
  familiar cards that are not due. A pinned timed exercise also inherited its countdown; it is
  now untimed without changing the exercise preference.
- Ambiguous writing prompts and valid but unspoken alternate readings could give misleading
  results. The tests distinguish dictation from general reading, guided evidence from recall,
  and comparison of All attempts from fixed counts.
- The floating phone tab bar covered the primary action in landscape. A shorter glyph block,
  top alignment and a hit-test assertion protect it. Keyboard submission works on the iPad
  sheet. Mac settings accept full-width Latin input. Long GTK labels and short romaji were
  rechecked after wrapping changes. Several test locators also assumed an old search field,
  a default N5 shelf or a unique Start Exam button; these now target the actual controls.

## Remaining boundaries

- The full native Windows build, WinUI interaction, real stylus latency, physical hinge behaviour,
  live voice quality, all palettes at every scale and exhaustive keyboard/assistive technology
  coverage remain unverified. No frame-by-frame GPU trace or exhaustive memory-leak test was made.
- Apple and Android offer individual eligible dictionary words from the reader; desktops offer
  the eligible set for the text. My List holds kanji, not a new personal word collection. Saving
  arbitrary reader tokens as words needs stable dictionary/sense identities and sync semantics;
  an opened token must not imply knowledge. The suggestion searches excerpts, not full bodies.
- A completely fresh learner may have no eligible words or difficult cards. The app must not
  introduce unshown glyphs just to fill such a drill. Very small word pools cannot support every
  activity. The four starter nouns have no invented example sentences.
- After a graded drawing, correction is through feedback and practice rather than editing the
  submitted attempt. Free practice supports repeated attempts; a word drawing can show the
  correct word rather than a per-stroke overlay for every component.
