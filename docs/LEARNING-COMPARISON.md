# Adaptive practice: paired 90-day comparison

**December 2026.** The new plan checks isolated kana sounds directly and replaces redundant
guided drawing with a test from memory when appropriate. On the weak katakana runs, simulated
sound recall on day 91 rose from **14.3 to 93.7 of 104**. This was not free: the simulation
answered 13.3 more questions and spent 1.6 more minutes per day. Some results moved backwards.
In particular the strong kanji profile retained five fewer words, and the poor-hand katakana
profile could write three fewer signs.

These are experiments with an independent, deliberately simplified forgetting model, not
measurements of people. The [learning plan](LEARNING.md) describes the shipped rules. The
[paired observations](learning-simulation.csv) give all 72 runs before averaging.

## What was compared

Before any engine changes, we copied the working engine and its bundled content to a separate
directory. Both versions ran through the **same** instrumented [driver](../tools/simulation/measure.ts)
and [day loop](../tools/simulation/studyDays.ts). The only change to the driver for the comparison was
measurement. The [simulated memory](../tools/simulation/HumanMemory.ts), FSRS parameters, time costs,
limits and seeds were not fitted to the outcome. To repeat the runs with two source trees:

```sh
nice -n 10 node tools/simulation/measure.ts /path/to/before > before.jsonl
nice -n 10 node tools/simulation/measure.ts . > after.jsonl
```

Each JSON line is one script, profile and seed, with 90 daily observations. Optional arguments
after the directory narrow the run, e.g. `katakana weak`. The experiment used:

- Hiragana, katakana and kanji **separately**; all kana groups or JLPT N5–N3. This is ordinary
  study, not doing optional Quick Practice, an exam, or automatically switching scripts.
- Weak, medium, strong and medium with writing difficulty (`poor-hand`); seeds 1, 2 and 3 for
  each combination, with a separate random stream for the simulated person. In total 36 runs
  per version, each starting with empty progress.
- 90 days starting 5 January 2026, a 25-minute daily budget, 10 new signs per day, sound on,
  adaptive 20-question sessions. A card costs 8 seconds, a choice 5, recall 9, drawing 14 per
  drawn part, and matching 3 per pair. Stop when the queue is empty or the time runs out.
  A final question or a card already reached can cross the cutoff by a few seconds.
- **Zero** unseen answer targets on both sides across all 72 runs. Introductions, retries and
  boards take time and count as work here even when they earn no review in the app.

Each table cell shows **before → after (change)**, the mean of the three runs. Differences use
the displayed means. Changes in percentages are percentage points.

## What was remembered

“Met” and “studied” count distinct confirmed cards, not attempts. The model tests each item's
probability one day after the final session. At least 80% counts as remembered. For a sign
the target is its meaning or sound. Its written form is counted separately. Neither uses the
app's learned badge, star count or FSRS prediction.

| Script | Profile | Signs met | Signs recalled | Writable | Words studied | Words recalled |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Hiragana | weak | 104.0 → 104.0 (0.0) | 32.0 → 98.3 (+66.3) | 101.3 → 103.7 (+2.4) | 170.7 → 167.7 (-3.0) | 170.0 → 166.3 (-3.7) |
| Hiragana | medium | 104.0 → 104.0 (0.0) | 57.7 → 104.0 (+46.3) | 104.0 → 104.0 (0.0) | 154.0 → 161.0 (+7.0) | 154.0 → 161.0 (+7.0) |
| Hiragana | strong | 104.0 → 104.0 (0.0) | 76.0 → 104.0 (+28.0) | 104.0 → 104.0 (0.0) | 146.7 → 148.0 (+1.3) | 146.7 → 148.0 (+1.3) |
| Hiragana | poor-hand | 104.0 → 104.0 (0.0) | 34.7 → 103.3 (+68.6) | 78.3 → 87.7 (+9.4) | 158.7 → 164.3 (+5.6) | 158.7 → 164.3 (+5.6) |
| Katakana | weak | 104.0 → 104.0 (0.0) | 14.3 → 93.7 (+79.4) | 103.0 → 101.7 (-1.3) | 210.3 → 218.3 (+8.0) | 208.3 → 213.0 (+4.7) |
| Katakana | medium | 104.0 → 104.0 (0.0) | 57.0 → 104.0 (+47.0) | 104.0 → 104.0 (0.0) | 200.7 → 203.3 (+2.6) | 200.7 → 203.3 (+2.6) |
| Katakana | strong | 104.0 → 104.0 (0.0) | 65.7 → 104.0 (+38.3) | 104.0 → 104.0 (0.0) | 201.0 → 201.7 (+0.7) | 201.0 → 201.7 (+0.7) |
| Katakana | poor-hand | 104.0 → 104.0 (0.0) | 31.3 → 102.7 (+71.4) | 87.0 → 84.0 (-3.0) | 205.0 → 211.3 (+6.3) | 205.0 → 211.0 (+6.0) |
| Kanji | weak | 93.0 → 98.3 (+5.3) | 58.0 → 66.0 (+8.0) | 67.0 → 74.0 (+7.0) | 233.3 → 249.7 (+16.4) | 195.3 → 206.7 (+11.4) |
| Kanji | medium | 164.7 → 173.3 (+8.6) | 128.7 → 151.7 (+23.0) | 144.0 → 151.3 (+7.3) | 415.0 → 435.3 (+20.3) | 381.0 → 397.7 (+16.7) |
| Kanji | strong | 224.0 → 223.0 (-1.0) | 218.7 → 218.0 (-0.7) | 214.7 → 216.3 (+1.6) | 559.3 → 558.3 (-1.0) | 550.3 → 545.3 (-5.0) |
| Kanji | poor-hand | 127.3 → 128.0 (+0.7) | 111.0 → 111.7 (+0.7) | 29.7 → 46.0 (+16.3) | 320.7 → 321.3 (+0.6) | 300.3 → 297.7 (-2.6) |

## Work over 90 days

One matching board counts as one question. Each drawing question counts once, including a
whole word with several drawn parts. Traces are a subset of writing. A review here means the
first graded, non-retry question of a day on a sign/word and skill already tested on an earlier
day. It is **not** the number of FSRS updates; a single question can affect several memories.

| Script | Profile | Questions/day | Writing/day | Traces/90 days | Reviews/day | Minutes/day |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Hiragana | weak | 116.3 → 130.9 (+14.6) | 35.0 → 35.6 (+0.6) | 213.3 → 132.0 (-81.3) | 81.1 → 90.7 (+9.6) | 20.7 → 23.0 (+2.3) |
| Hiragana | medium | 71.4 → 76.7 (+5.3) | 20.9 → 20.2 (-0.7) | 206.3 → 125.0 (-81.3) | 52.5 → 57.5 (+5.0) | 12.7 → 13.5 (+0.8) |
| Hiragana | strong | 56.5 → 56.9 (+0.4) | 16.0 → 16.3 (+0.3) | 211.7 → 116.7 (-95.0) | 42.7 → 43.4 (+0.7) | 10.1 → 10.2 (+0.1) |
| Hiragana | poor-hand | 94.8 → 101.1 (+6.3) | 49.5 → 48.9 (-0.6) | 240.7 → 123.7 (-117.0) | 67.4 → 72.5 (+5.1) | 18.6 → 19.6 (+1.0) |
| Katakana | weak | 125.4 → 138.7 (+13.3) | 37.7 → 33.4 (-4.3) | 221.0 → 132.3 (-88.7) | 86.6 → 95.0 (+8.4) | 22.4 → 24.0 (+1.6) |
| Katakana | medium | 80.4 → 82.9 (+2.5) | 21.3 → 21.1 (-0.2) | 198.7 → 124.7 (-74.0) | 59.5 → 61.8 (+2.3) | 14.2 → 14.6 (+0.4) |
| Katakana | strong | 60.9 → 62.0 (+1.1) | 15.5 → 15.7 (+0.2) | 208.0 → 122.7 (-85.3) | 45.7 → 47.3 (+1.6) | 10.8 → 11.0 (+0.2) |
| Katakana | poor-hand | 100.1 → 108.1 (+8.0) | 47.7 → 48.9 (+1.2) | 228.3 → 121.0 (-107.3) | 70.9 → 77.3 (+6.4) | 19.4 → 20.7 (+1.3) |
| Kanji | weak | 140.5 → 147.5 (+7.0) | 28.7 → 29.4 (+0.7) | 194.3 → 143.3 (-51.0) | 86.6 → 90.5 (+3.9) | 25.0 → 25.0 (0.0) |
| Kanji | medium | 141.9 → 146.8 (+4.9) | 26.9 → 28.2 (+1.3) | 340.3 → 230.0 (-110.3) | 87.6 → 90.7 (+3.1) | 25.0 → 25.0 (0.0) |
| Kanji | strong | 146.3 → 146.1 (-0.2) | 25.5 → 26.3 (+0.8) | 451.3 → 301.0 (-150.3) | 90.3 → 89.8 (-0.5) | 25.0 → 25.0 (0.0) |
| Kanji | poor-hand | 138.3 → 138.6 (+0.3) | 44.5 → 44.5 (0.0) | 285.7 → 215.7 (-70.0) | 86.0 → 86.5 (+0.5) | 25.0 → 25.0 (0.0) |

## Retention and unfinished work

The first two percentages are the day-91 counts above divided by signs met or words studied,
calculated within each seed before averaging. Review retention is the percentage of the
later-day tests defined above that were answered correctly. All-answer accuracy includes
ungraded checks and retries. Backlog is the mean number of still-due signs plus separately
scheduled everyday words after study, over all 90 days and over days 86–90 respectively.
A sign with several overdue skills counts once.

| Script | Profile | Signs recalled (%) | Words recalled (%) | Review retention (%) | All answers right (%) | Backlog/day | Backlog, last 5 days |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Hiragana | weak | 30.8 → 94.6 (+63.8) | 99.6 → 99.2 (-0.4) | 70.0 → 67.7 (-2.3) | 77.1 → 75.5 (-1.6) | 3.4 → 5.8 (+2.4) | 0.0 → 0.0 (0.0) |
| Hiragana | medium | 55.4 → 100.0 (+44.6) | 100.0 → 100.0 (0.0) | 82.8 → 83.8 (+1.0) | 86.2 → 86.7 (+0.5) | 0.5 → 0.9 (+0.4) | 0.0 → 0.0 (0.0) |
| Hiragana | strong | 73.1 → 100.0 (+26.9) | 100.0 → 100.0 (0.0) | 89.4 → 90.2 (+0.8) | 91.5 → 92.0 (+0.5) | 0.1 → 0.2 (+0.1) | 0.0 → 0.0 (0.0) |
| Hiragana | poor-hand | 33.3 → 99.4 (+66.1) | 100.0 → 100.0 (0.0) | 74.2 → 74.8 (+0.6) | 80.5 → 80.6 (+0.1) | 1.8 → 2.0 (+0.2) | 0.0 → 0.0 (0.0) |
| Katakana | weak | 13.8 → 90.1 (+76.3) | 99.1 → 97.6 (-1.5) | 68.7 → 66.7 (-2.0) | 76.4 → 74.9 (-1.5) | 5.4 → 6.9 (+1.5) | 0.0 → 0.0 (0.0) |
| Katakana | medium | 54.8 → 100.0 (+45.2) | 100.0 → 100.0 (0.0) | 82.4 → 83.0 (+0.6) | 85.8 → 86.2 (+0.4) | 1.1 → 1.3 (+0.2) | 0.0 → 0.0 (0.0) |
| Katakana | strong | 63.1 → 100.0 (+36.9) | 100.0 → 100.0 (0.0) | 88.8 → 90.2 (+1.4) | 91.1 → 91.9 (+0.8) | 0.2 → 0.3 (+0.1) | 0.0 → 0.0 (0.0) |
| Katakana | poor-hand | 30.1 → 98.7 (+68.6) | 100.0 → 99.8 (-0.2) | 74.2 → 74.3 (+0.1) | 80.5 → 80.3 (-0.2) | 2.2 → 2.7 (+0.5) | 0.0 → 0.0 (0.0) |
| Kanji | weak | 61.1 → 67.1 (+6.0) | 84.1 → 82.8 (-1.3) | 64.6 → 65.2 (+0.6) | 73.3 → 73.9 (+0.6) | 8.1 → 8.2 (+0.1) | 10.1 → 9.8 (-0.3) |
| Kanji | medium | 77.6 → 87.5 (+9.9) | 91.9 → 91.3 (-0.6) | 79.6 → 80.8 (+1.2) | 83.9 → 84.5 (+0.6) | 6.3 → 7.0 (+0.7) | 7.5 → 7.1 (-0.4) |
| Kanji | strong | 97.6 → 97.8 (+0.2) | 98.4 → 97.7 (-0.7) | 88.5 → 88.7 (+0.2) | 90.7 → 90.6 (-0.1) | 5.7 → 6.2 (+0.5) | 6.2 → 6.5 (+0.3) |
| Kanji | poor-hand | 87.1 → 87.2 (+0.1) | 93.7 → 92.6 (-1.1) | 74.7 → 75.3 (+0.6) | 80.5 → 80.8 (+0.3) | 7.4 → 8.4 (+1.0) | 9.5 → 10.2 (+0.7) |

## Balance of actual questions

These shares partition all questions, including retries and introductions. Writing includes
all pads. Reading includes on/kun questions, tests of a word's reading and typing a kana's
sound. Recognition and recall groups everything else: choices of sound, meanings, listening,
matching and other non-writing tasks. Grouping by task rather than by the number of FSRS
rows prevents one board or a long word from counting several times.

| Script | Profile | Reading (%) | Writing (%) | Recognition and recall (%) |
| --- | --- | ---: | ---: | ---: |
| Hiragana | weak | 67.9 → 71.0 (+3.1) | 30.1 → 27.2 (-2.9) | 1.9 → 1.8 (-0.1) |
| Hiragana | medium | 67.4 → 70.6 (+3.2) | 29.2 → 26.3 (-2.9) | 3.4 → 3.1 (-0.3) |
| Hiragana | strong | 67.5 → 67.4 (-0.1) | 28.4 → 28.6 (+0.2) | 4.1 → 4.0 (-0.1) |
| Hiragana | poor-hand | 45.3 → 49.2 (+3.9) | 52.2 → 48.4 (-3.8) | 2.5 → 2.4 (-0.1) |
| Katakana | weak | 68.1 → 74.2 (+6.1) | 30.0 → 24.1 (-5.9) | 1.8 → 1.7 (-0.1) |
| Katakana | medium | 70.4 → 71.7 (+1.3) | 26.7 → 25.5 (-1.2) | 2.9 → 2.8 (-0.1) |
| Katakana | strong | 70.7 → 70.9 (+0.2) | 25.4 → 25.3 (-0.1) | 3.9 → 3.7 (-0.2) |
| Katakana | poor-hand | 50.0 → 52.5 (+2.5) | 47.7 → 45.2 (-2.5) | 2.3 → 2.2 (-0.1) |
| Kanji | weak | 41.5 → 42.0 (+0.5) | 20.6 → 20.0 (-0.6) | 37.9 → 38.0 (+0.1) |
| Kanji | medium | 41.9 → 41.7 (-0.2) | 19.0 → 19.2 (+0.2) | 39.1 → 39.1 (0.0) |
| Kanji | strong | 42.4 → 42.1 (-0.3) | 17.5 → 18.0 (+0.5) | 40.1 → 39.9 (-0.2) |
| Kanji | poor-hand | 36.2 → 35.8 (-0.4) | 32.2 → 32.1 (-0.1) | 31.6 → 32.1 (+0.5) |

## Why the plan changed

### Investigating weak katakana

The [earlier experiment](LEARNING.md#families-and-shorter-practice-for-marked-rows) reported 29 → 14
sounds for weak katakana. The frozen baseline reproduced the low end: 14, 16 and 13. Additional
experiments changed one source of incidental credit at a time **before** changing the working
planner. All used the same 90 days and three seeds.

| Experiment | Sounds recalled | Writable | Words recalled | Questions/day | Backlog/day |
| --- | ---: | ---: | ---: | ---: | ---: |
| Frozen baseline | 14.3 | 103.0 | 208.3 | 125.4 | 5.4 |
| Do not credit sound recognition for dictation | 28.3 | 103.3 | 217.0 | 126.2 | 4.7 |
| Do not credit it for reading a word | 46.7 | 103.0 | 208.7 | 131.5 | 6.2 |
| Require direct sound tests; retain old tracing | 97.0 | 101.7 | 205.0 | 136.9 | 7.1 |
| Also replace a repeated trace after independent success | 97.7 | 101.0 | 211.7 | 136.1 | 7.1 |
| Final plan, including kana writing budget and pacing | 93.7 | 101.7 | 213.0 | 138.7 | 6.9 |

A dictation question *supplies* the sound. Reading a familiar word can also succeed without
decoding each sign. Both previously postponed the isolated sound test. The model assumes no
transfer to that sound from handwriting or whole-word practice; this is why the large modeled
gain should **not** be interpreted as a predicted gain of 79 sounds for a real person. The
final three counts were 94, 92 and 95. Most of the difference is already present before changing
tracing. We did not remove the card, guided trace, blank pad, choice or final board.

### Protecting writing without losing vocabulary

The first active-writing trial reduced recalled kanji in the poor-hand profile from 111.0 to
90.3. A whole compound can cost two or three drawings for one due character. We compared three
alternatives on all four kanji profiles. Dropping secondary meaning credit for writing gave
71.0 signs for poor-hand; deferring the first graded drawing gave 54.3. Preferring a single
missing kanji and delaying whole words when a gap was available gave **111.7 recalled and
46.0 writable**, versus 111.0 and 29.7 originally. The planner still honours a directly requested
exercise. The strong kanji profile went from 218.7 to 218.0 signs and 550.3 to 545.3 words;
its individual word counts were 560 → 551, 530 → 535 and 561 → 550.

We also compared 35%, 40% and 45% caps on scheduled writing **while reading was waiting**
for both kana scripts and all four profiles. For poor-hand katakana these gave 77.3, 84.0
and 76.0 writable signs; for poor-hand hiragana, 80.0, 87.7 and 85.5. The middle cap recovered
more handwriting without giving the weakest katakana profile the 45% variant's 8.1-item mean
backlog. Kanji keeps 35%. The cap does not include introductions, retries, or sessions with no
reading waiting.

A separate 45-day check (one 40-question session a day, 93% success) found that all 60 katakana
met were learned, but new word batches often displaced the next row. Unconditionally favouring a
row after a words-only day cost the weak hiragana runs about 26 words (170.0 → 143.7). Waiting
for two consecutive word days gave 146.7. Limiting that rule to short days gave 166.3; the
45-day check now reached all 104 signs in both scripts. Longer days keep room for vocabulary.
The short-day check was diagnostic, not a change to the timed experiment.

## Limits

- Three paired seeds are useful for finding scheduling mistakes, not for estimating small
  differences reliably. The streams start identically but a changed question consumes different
  draws. There are no human subjects or confidence claims here.
- The model uses exponential half-lives, guessed slips and fixed task durations. It does not
  model spelling ambiguity, reading speed, fatigue, a person's actual strokes, or transfer among
  skills. A whole word is a **single** simulated topic. The engine itself tracks separate word
  skills; this run cannot measure their individual retention or the effect of opting into Words.
- A higher day-91 count can coexist with lower first-review accuracy and more outstanding work:
  the new plan actually asks weak sounds that used to be postponed. A count near 104 also
  has a hard ceiling. The longer weak-profile backlogs and small losses above should be checked
  in real sessions before drawing conclusions about learners.
