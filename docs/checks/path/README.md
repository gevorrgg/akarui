# Lessons and My Path — verification

[Before: the separate course in Words](before-words.png) · [Vocabulary and Cards checklist](../../WORDS-CHECKLIST.md) ·
[Learning rules](../../LEARNING.md#lessons) · [Protocol](../../../spec/ENGINE-PROTOCOL.md#my-path-and-the-four-lesson-libraries)

## Scope

Checks below track the implementation. Platform evidence and exceptions are separate:
a test of the shared projection is not a native UI test.

- [x] 1. Lessons starts with My Path, Kanji, Hiragana, Katakana and Words. Neither Cards nor the sidebar gains a category.
- [x] 2. Eight sections, one vertical list, no level or state picker on the path. The 685 character lessons use existing identifiers.
- [x] 3. Separate current and next indicators, completion, due reviews, partial progress and unstarted rows. The 104 + 104 kana and 5,000 kanji totals never include words.
- [x] 4. Default to the current section. Explicit disclosures take precedence; each shelf keeps a place independent of search.
- [x] 5. Preview one eligible vocabulary lesson. Store its ordered words, ID and spelling anchor on start, not on browse.
- [x] 6. Use Learn's planner, active profile, review queue and budget. A mixed review is not a fictitious new lesson.
- [x] 7. Every lesson opens directly. Studying a later lesson contributes real progress but does not select that stage.
- [x] 8. Kanji retains its level selector and 651 built-in lessons, plus the learner's own.
- [x] 9. The two alphabets each retain 17 families, Basic / Combined, and shorter practice for derived rows.
- [x] 10. Words contains topic headings and direct lesson links. No second picker or readability filter.
- [x] 11. 25 sections, 49 lessons and 268 distinct dictionary spellings, five to seven entries per lesson. Retrieve each list by ID and compare every entry with the dictionary.
- [x] 12. An introduction in My Path also appears in the corresponding theme, with the same skill memories and no second introduction.
- [x] 13. The right-hand + button asks for one of four types only on the path. Custom lessons stay on their own shelves.
- [x] 14. Search includes closed sections on the path, and topic, title, spelling, reading, romaji and gloss on Words. Search does not admit a lesson.
- [x] 15. Native compact menus or centred controls, no reserved space for a hidden picker. Keep navigation independent of library selection.
- [x] 16. Lazy native lists, one engine response, cached summaries and a separate request only on opening a lesson.
- [x] 17. Existing progress and preferences, optional anchors, old unanchored imports and repeated two-device merge.
- [x] 18. Engine, storage, navigation, disclosure, positioning, search and UI regressions.
- [ ] 19. Serial checks, captures, matched simulations and test-device cleanup ran. Full WinUI build/runtime and external Mac UI automation remain unverified; see below.
- [x] 20. Guides, gallery, limitations and Mac launch with the isolated five-vowel learner.

## What determines the next row?

The [preview](../../../engine/interface/commands/homePreview.ts) looks at available work,
the daily budget, audio support and active profile. The [path](../../../engine/interface/commands/myPath.ts)
looks up that lesson in the ordinary catalogue. The next character lesson is the
first distinct one with unseen material in the configured study order. Browsing a
different shelf, a bookmark or the last exam is not a choice of study route.
An exhausted new-material budget used to let the first stored kanji determine
the fallback. In a test with 茨 studied out of order and 一 through 五 complete,
both pages showed *Grass 艹 1*. They now show *Count 6 to 10* with 六 next, even
when the character records are loaded in reverse order. This does not admit an
extra sign or change the daily limit.
With the same zero budget, a walk through all 52 base, derived and contracted
kana rows found no mismatch between Learn and the highlighted family.

For example, after あいうえお the next offered vocabulary includes いいえ. Starting
it fixes the lesson just after **A**. For コーヒー the two long vowels require オ
and イ as well as コ and ヒ. The latest family in that spelling is **Ha + Ba + Pa**,
regardless of which sign the learner marked known last. A word lesson can also
appear in an earlier chapter than the learner's current stage. Its own count and
memories stay separate from those of the signs.

## Exercises and compatibility

TypeScript checking and **552 tests across 37 files** passed. Tests ran with a
single worker after a parallel Node 24 worker exited abnormally. Regenerating
the protocol vectors succeeded. A regression where searching for a title
containing a radical could miss the lesson was fixed without changing matches
for a single kanji.

The [path regressions](../../../tests/unit/myPath.test.ts) start with an empty profile,
a learner who skipped kana, a learner with 50 familiar kanji, and old and new
copies of the same course. They compare the highlighted row with Learn, practise
out of order, reload the learner, merge the two copies in both directions and
check that opening a preview or searching cannot change a backup. Custom lessons
remain separate from the course. The [vocabulary report](../words/README.md#compatibility-and-regressions)
covers the original imports, per-skill memory and deletion records.

Walking through **every topic** exposed a failure when returning to Learn after
*Drinks*. The long vowel in ジュース was looked up after an isolated ュ, leaving
an invalid character reference. The spelling parser now resolves the full sound,
and a legacy entry with missing components cannot break the study agenda. The
same check now covers ニュース, にゃー and ティー. Replaying all 49 lessons with
correct answers took 68 practice sessions: 268 introductions, 1,410 prompts,
563 four-way choices with distinct labels, 268 word records and **zero** character
records. Every return to Learn succeeded. This is a scripted engine check, not
68 manual UI sessions.

## Engine and bridge timings

Run `npm run engine`, then `node tools/simulation/pathPerformance.ts` at the project
root. [Raw observations](latency.jsonl). Times in milliseconds include the bundled
engine, host content reads, JSON encoding and response parsing on Node, **not**
window rendering, SQLite or a device's JS runtime. Cold is the first request after
opening a fresh in-memory learner. Warm figures use 20 repeats. The search rotates
four terms, including a contracted sound and an English prefix. The final profile
has 600 five-word lessons. The non-beginner fixtures know both alphabets.

| Known kanji | Known words | Path cold | Warm median / p95 | First after bookmark | Search median / p95 | Topics first / median | Path bytes |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 0 | 8.88 | 1.22 / 1.38 | 1.20 | 0.65 / 9.87 | 7.96 / 0.18 | 270,264 |
| 50 | 0 | 30.66 | 1.97 / 2.12 | 1.98 | 0.71 / 5.37 | 0.36 / 0.23 | 270,946 |
| 500 | 0 | 30.75 | 1.63 / 2.03 | 1.40 | 0.56 / 4.74 | 0.27 / 0.17 | 271,496 |
| 2,000 | 0 | 30.74 | 1.25 / 1.40 | 1.24 | 0.57 / 4.02 | 0.27 / 0.17 | 272,966 |
| 5,000 | 3,000 | 187.32 | 4.34 / 4.86 | 4.73 | 2.91 / 8.44 | 2.97 / 2.56 | 527,480 |

These are the first measurements, not the best of several attempts. Two
independent repeats ([second](latency-2.jsonl), [third](latency-3.jsonl)) put
the largest profile at 94–187 ms cold and 2.37–4.39 ms warm across the three
runs. A new learner took 8.88–9.92 ms cold and 1.22–1.40 ms warm.

The first path read loaded the lesson catalogue and, for learners with word work,
the compact word index. Repeats, bookmark refresh and path searches needed no more
content reads. No request to browse a lesson wrote progress. The large cold response
still has a cost: the native lists create views lazily, not one view per returned row.

## 90-day comparison

[All profiles and deltas](course.md) · [Before](course-before.jsonl) · [After](course-after.jsonl) ·
[Method and limitations](../words/README.md#how-to-read-the-simulation)

The [original baseline](../words/course-after.jsonl) and a snapshot of the engine
were saved before working on My Path. Nine profiles, seeds 1, 2 and 3, 25 minutes
per day, 90 days. The first replay with the new layout and topics, before fixing
long vowels, matched all 27 original runs byte for byte. The optional topics
do not add a ranking bonus. The final comparison includes the spelling fix.

Correcting the spelling parser also corrected the **measurement** of readable
spellings. For a fair comparison the same simulator was run on the frozen engine
and current engine using the corrected counter on both sides. This adds 59
previously unresolved spellings to the baseline coverage for a learner who knows
all kana. It does not mean they learned 59 words. The novice still met the first
word in session two. None of the 27 final runs introduced an automatic word
missing a spelling prerequisite.

The corrected comparison matched exactly for **26 of 27** pairs. All sampled
difficulty flags cleared between days 3 and 41. For the remaining pair (new
learner, seed 2), a step-by-step replay first diverged on day 33 in session 194.
After ラジオ, the old version introduced ギター. The corrected version could
offer コンピュータ because ピュ now resolves the long vowel. Later prompts and
random outcomes diverged. That learner remembered 25 fewer words, one fewer
sign and one more reading. The position of a row on screen cannot explain this:
the simulation does not open Lessons.

The earlier algorithm change **did** have trade-offs. Here are novice means from
the [full nine-profile comparison](../words/course.md). The last two columns distinguish
the vocabulary change from this subsequent Lessons change.

| Measure | 3.4.0 | Vocabulary before My Path | With My Path |
| --- | ---: | ---: | ---: |
| New signs remembered | 110.0 | 108.3 | 108.0 |
| Words remembered | 281.0 | 266.7 | 258.3 |
| On / kun readings remembered | 46.7 | 71.0 | 71.3 |
| First-attempt retention | 77.1% | 78.4% | 78.2% |
| Outstanding word rows | 268.2 | 2.9 | 2.3 |
| Minutes per day | 24.6 | 24.5 | 24.5 |

**Sensitivity check.** To avoid tuning for one unlucky trajectory, repeat the
novice comparison with seeds 4–12 as well ([before](novice-before.jsonl),
[after](novice-after.jsonl)). Across all 12 seeds, 10 runs were unchanged;
seed 5 gained 20 words while losing seven signs. Mean remembered words moved
from 262.42 to 262.00, signs from 109.83 to 109.17, first-attempt retention from
78.48% to 78.51% and the remaining word queue stayed at 2.72. All 12 encountered
a word in session two, none with missing prerequisites. This is not evidence of a
general retention gain or loss.

Two isolated trials tested whether prioritising shorter katakana spellings was
justified. Subtracting 0.3 per spelling part beyond four (maximum 0.9) changed
none of the 12 runs. [Ranking all short words ahead of longer words](novice-length-trial.jsonl)
changed only seed 2. It increased the mean to 264.08 words remembered but also
raised due word rows from 2.72 to 2.88 and outstanding course rows from 6.80
to 7.07. This would privilege length over frequency for every learner based on
one trajectory. Neither experimental rule was shipped.

This is a simulated learner, not an estimate of an individual's progress. It tests
automatic sessions, not how often people will voluntarily open topics. See the
[earlier analysis](../words/README.md#results-at-the-same-daily-time-budget) for
the smaller absolute number of remembered words, the writing backlog and the
known-500 case.

## Native screens

These are captures of the running clients with disposable progress, not mock-ups.
[Earlier Mac layout](before-words.png) · [Current Mac library](../../screenshots/mac-word-topics.png) ·
[Kanji](../../screenshots/mac-lessons.png) · [Hiragana](../../screenshots/mac-hiragana-lessons.png) ·
[Katakana](mac-path-katakana.png) · [Both pickers](mac-path-kanji-medium.png) ·
[Narrow topics](mac-path-topics-narrow.png)

| Learn | The same lesson on My Path |
| --- | --- |
| ![Learn after the first five vowels](../../screenshots/mac-learn-words.png) | ![First words follows A](../../screenshots/mac-word-lessons.png) |
| ![Learn on Linux](gtk-learn-words.png) | ![Personal lesson on Linux](gtk-course-words.png) |

| Android: first visit | First words | All sections collapsed | 50 familiar kanji | Words |
| --- | --- | --- | --- | --- |
| ![New](android-new.png) | ![First words](android-first-words.png) | ![Collapsed](android-folded.png) | ![N5](android-established.png) | ![Topics](android-topics.png) |

| Mac: established learner | Medium window | Narrow window |
| --- | --- | --- |
| ![N5](mac-path-established.png) | ![N5 at medium width](mac-path-medium.png) | ![N5 without sidebar](mac-path-narrow.png) |

| iPhone: new | Collapsed | Large text | Themes | Lesson |
| --- | --- | --- | --- | --- |
| ![A](iphone-new.png) | ![All chapters](iphone-folded.png) | ![Dynamic Type](iphone-large.png) | ![Words](iphone-topics.png) | ![Basic greetings](iphone-word-lesson.png) |

| iPad: My Path | Search across sections | Word lessons |
| --- | --- | --- |
| ![Current family](ipad-path.png) | ![Search for ka](ipad-search.png) | ![Topic sections](ipad-topics.png) |

| GTK: initial placement | Search | New lesson |
| --- | --- | --- |
| ![N5](gtk-advanced-start.png) | ![Search in word lessons](gtk-words-search.png) | ![Editor](gtk-editor.png) |

[New Mac learner](mac-path-new.png) · [Search](mac-path-search.png) · [Narrow Linux window](gtk-narrow-dark.png) ·
[Compact topics](gtk-topics-narrow.png) · [Drinks](gtk-drinks.png) ·
[All word topics on one page](gtk-words.png) · [Android Learn](../../screenshots/android-learn-words.png)

## Native checks and limits

Heavy checks ran serially. No personal database or existing phone simulator was used for a test.

- **Android:** debug app and test APK built; 45 JVM tests passed. On the isolated
  API 37 emulator, 12 distinct phone scenarios passed across runs. The first pass
  was 11/12: deleting a user lesson could restore a numeric row position in the
  changed Words list instead of the original topic. After preserving the visible
  row by key, the create → reorder → edit → launch → delete scenario passed on
  its own. All seven tests in the [tablet configuration](android-tablet.png)
  passed together, including the four My Path tests. The packaged engine, word
  index and vectors matched the checked inputs. The test AVD was stopped.
- **.NET:** all 97 tests passed on ARM64 Linux. The Linux app built with no warnings.
  GTK 4.14.5 and libadwaita 1.5 under Xvfb: 40 actions on a new learner and two
  on a returning learner, zero failures. Tested 360–1,200 px, both appearances,
  [Drinks](gtk-drinks.png), collapsed search, custom creation, resizing and Back.
  Path and Words restored their separate offsets of 346 and 540 px. At the first
  opening with 50 familiar kanji the [current row](gtk-advanced.png) was centred
  within seven pixels of the viewport midpoint. During an abrupt 720 → 360 resize
  libadwaita logged a transient header size warning (321 requested, 269 available).
  The final [compact controls](gtk-topics-narrow.png) fit. The test display and
  container were stopped.
- **Windows:** the parallel C# views compiled against WinUI with the XAML target
  disabled for that check. The normal build was also attempted. It stopped at
  `XamlCompiler.exe` with `Exec format error`: the compiler and native XBF
  generator need Windows. No Windows host was available for packaging or visual
  verification. The C# check is not an app build.
- **macOS:** generated with XcodeGen, built and verified the signed debug bundle.
  55 tests passed, including SQLite, JavaScriptCore, vector replay, Drinks, and
  hosted SwiftUI windows. Native clicks folded a section and opened a future
  katakana lesson. A 720 × 480 window exercised deep placement and restoration.
  An external macOS XCUITest run could not obtain the host's UI automation
  authorisation. These in-process actions and actual window captures are not a
  claim that the external Mac automation suite passed.
- **iPhone and iPad:** both the iOS Simulator build and the unsigned iOS device build
  passed. Five selected iPhone 17e XCUITests passed, followed by a second pass of
  two tests for the path and larger text (six distinct tests). Four iPad Air XCUITests
  passed in dark appearance. These included opening future lessons, switching
  categories, checking navigation order, going back, measuring search centring
  and creating and launching a combined kana lesson. In the first phone capture,
  こんばんは broke between kana. The preview now moves a whole word to the next line
  when it fits there. See the [rechecked phone layout](iphone-topics.png). The iPad
  suite ran after the final zero-budget fallback fix; iPhone and Android UI runs
  preceded that last shared-engine change. Both test simulators were stopped.

The phone and tablet checks used simulators and an Android emulator. Physical
devices, a real foldable hinge, exhaustive combinations of every palette, font
size and reduced-motion setting, and a complete VoiceOver or TalkBack session
were not verified. The earlier [word and widget tests](../words/README.md#native-checks)
are separate from these Lessons checks.

On the GTK host, the first Jint request for a new learner took 271.43 ms and
the first request with 50 known kanji took 75.79 ms. The averages of ten cached
requests were 0.018 and 0.035 ms respectively. These include the native page
cache, unlike the Node measurement above. The first measurement also includes
runtime warm-up; the two cold times do not show a speed-up from having more
progress. They are not frame times.

For review, the latest Mac build was opened on Lessons using an isolated database
with only the five vowels familiar. The window showed A at 5/5, First words as
current and Ka + Ga next. Its engine and word index matched the local build. The
existing learner database was not used for this launch.
