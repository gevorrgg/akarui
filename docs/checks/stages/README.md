# My Path: stages, topics and the lesson that actually opens

These checks compare the working build immediately before the stage change with the
new one. They use disposable learners and the bundled engine, not a user's database.
Both alphabets were marked known before opening the first kanji stage.

## The map is not the scheduler

The old Numbers chapter contained **2 character lessons and 34 word lessons**.
Its first rows were *Count 1 to 5 → Counting things → People and quantities →
Prices in yen → Units and counters · キロ*. *Numbers and quantities · 数* was row 10
and *Count 6 to 10* was row 25. The topic assignment and proportional distribution
put 23 vocabulary lessons in that gap. That was a display order, not a queue of
23 compulsory sessions.

The first six rows are now:

| Stage | Static topic | Lesson | Material |
| --- | --- | --- | --- |
| N5 | Numbers & Counters | Count 1 to 5 | 一 二 三 四 五 |
| | | Counting things | 一つ 二つ 三つ 四つ 五つ |
| | | Count 6 to 10 | 六 七 八 九 十 |
| | | Counting more things | Counters using the new digits |
| | Nature | Sun, Moon and Land | 日 月 山 川 |
| | | The Elements | 火 水 木 金 土 |

The complete lesson containing 数, 数値, 指数, 量 and 数量 now appears in the
**N2 stage of Akarui**. This describes the position of the last required signs in
the course, not an official JLPT classification of those words. Neither lesson
count nor screen height determines where the next topic starts.

[Before](mac-before.png) · [New path](mac-path.png) · [Narrow window](mac-narrow.png)

## Same library, different entry points

The two bundled engines were opened with identical clocks and fresh profiles.
For each case we read Learn, found the current row in My Path, opened its details
and separately started the automatic session (seed 4).

| Known beyond kana | First automatic card, before and after | Former current row opened | Current row now opens |
| --- | --- | --- | --- |
| None | 一 | Count 1 to 5 | Count 1 to 5 |
| 一 二 三 | 一つ | All five counters | 一つ, 二つ, 三つ |
| 学 生 | 学生 | 学校, 学生, 先生, 教室, 大学 | 学生 |
| 日 本 人 | 日本 | 人, 大人, 日本, 日本人, 外国人, 友達 | 日本, 日本人 |

The current path row keeps the stable library ID. Only its detail and practice
address change to the active cohort. An explicit visit to **Words** still opens
all the entries, even with unfamiliar kanji. An explicit visit to the 数 lesson
after 一二三 can start at 数. Closing it without confirming an introduction leaves
the next automatic card at 一つ. The first check of a one-kanji word such as 水
asks for a reading rather than repeating the sign's elementary meaning.

### Following Learn rather than clicking rows

We also played ten successive sessions per build using the [scripted learner](../../../tools/studyScenario.ts),
seeds 7–16, correct answers, 6 seconds per answer and a new day after every
third session. Learn and the current row agreed at each start. Both builds started
with *Count 1 to 5 → Counting things → Count 6 to 10 → Words with 十*. The
planner introduced 一, 二, 四, 六 and 九 in the first session, not the whole
first row. The corresponding counter group changed from 一つ, 四つ, 二つ to
一つ, 二つ, 四つ. The session also used two separately eligible words, 九九
and 一二. 日 appeared in session six and 日々 in session seven. No 数値 or
指数 appeared. This is a deterministic check of sequencing, not a retention study.

## Catalogue and credit

| Stage | Signs | Character lessons | Complete vocabulary lessons |
| --- | ---: | ---: | ---: |
| Hiragana | 104 | 17 | 8 |
| Katakana | 104 | 17 | 2 |
| JLPT N5 | 79 | 18 | 5 |
| JLPT N4 | 168 | 33 | 15 |
| JLPT N3 | 369 | 77 | 36 |
| JLPT N2 | 368 | 84 | 80 |
| JLPT N1 | 1,233 | 150 | 776 |
| Advanced | 2,783 | 289 | 234 |
| Total | 5,208 | 685 | 1,156 |

This is the full catalogue before a personalised turn. Comparing the ID sets
found **zero additions, deletions or duplicates**. The same two known alphabets
earned 34 / 1,841 lessons (1.8%) in both builds. Stage counts include signs only.
The [catalogue regression test](../../../tests/unit/courseStages.test.ts) walks
every spelling in every built-in word lesson and checks it against the preceding
signs. It also checks actual lesson starts, search, progress, import and repeat sync.

We imported three pre-change exports into the new bundle and reopened them:

- A learner with both alphabets confirmed.
- A learner with an admitted but unseen classroom group, who resumed at 学生
  with the original group ID and date.
- A learner with ten sessions, 218 sign records, 19 word records, 113 review
  records, a saved word, a difficult word and a custom lesson. The ring still
  credited 35 of 1,841 lessons.

All three re-exports were structurally identical to the originals. Viewing the
path did not change the export, and repeated merges reported no changes.

## Native verification

- **macOS:** [wide window](mac-path.png) and [720 pt window](mac-narrow.png).
  When N5 was the first open stage, a new caption initially pushed Hiragana
  under the glass. Measuring how many leading rows already fit kept both
  alphabets visible without changing deep-course positioning. We folded N5,
  searched for *Count 6 to 10*, cleared the search and expanded the stage again.
  The [current classroom row](mac-current.png) opens one eligible word; the
  [Words library](mac-library.png) opens all five. Returning to My Path retains
  its independent selection. Starting the current lesson from there opened
  [学生, not 学校](mac-introduction.png), including its reading and meaning.
- **iPhone and iPad:** [iPhone 17e](iphone-n5.png), [all stages folded](iphone-folded.png)
  and [iPad Pro 11-inch](ipad-n5.png) on iOS/iPadOS 27.2 simulators. Each
  learner marked both alphabets known from Learn. The first N5 lesson was
  visible below a non-button topic caption and starting Learn introduced 一.
- **Linux:** [wide, light](linux-path-level-wide.png), [narrow, dark](linux-path-level-narrow-dark.png),
  [classroom Peek](linux-word-turn-peek.png). Tested the GTK app under Xvfb.
  Pressing the caption did not toggle anything. Collapsing N5 removed its captions;
  search still found the lesson. Clearing search and switching shelves restored
  a 340 px offset to 340 px. Both the five-counter and single-student previews
  were mounted 68 ms after release and gone at the next check. Two fresh path
  requests took 662 and 693 ms in the ARM64 .NET container. Ten subsequent reads
  per profile reused the same object and averaged 0.025 ms each. This measures
  retrieval through the native bridge, not time to the first rendered frame.
- **Android:** [N5 after kana](android-n5.png) · [all stages folded](android-folded.png) ·
  [later in N5](android-current.png) · [Peek for the current classroom lesson](android-classroom-peek.png).
  The Compose tests used a disposable API 37 phone emulator. A hold on the current
  classroom row showed 学生 and its translation, not 学校. Releasing it dismissed
  the preview; tapping and starting the row opened the same word.
- **Windows:** the shared tests and C# compilation passed. The complete WinUI
  build requires the Windows XAML compiler; its executable returned an exec
  format error on Linux ARM64. The Windows UI was not run.

## Verification totals

TypeScript type checking, engine bundling, protocol vector generation and all
578 tests in 41 files passed. The shared .NET suite passed 104 tests and GTK
built successfully. Android passed 52 unit tests, the debug build and eight
instrumented tests. After XcodeGen, macOS and iOS Simulator built successfully;
65 macOS unit tests and three targeted macOS UI scenarios passed, as did two
UI scenarios each on iPhone and iPad simulators. Mobile hardware was not tested.
