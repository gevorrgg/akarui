# How Akarui teaches

The goal: with 15 to 30 minutes a day, start reading Japanese as soon as possible. Writing by hand is
part of it because it helps to remember, but trouble with writing never holds reading back.

The plan lives only in the engine (`engine/training/`). The thresholds below are the constants of
`engine/training/learningPlan.ts`; change them there and here together.

## The first rule: shown before asked

The right answer to every question has already been shown to the learner: the character, its meaning,
its reading or the word. A character is shown on its card, a word on its own short card (the word, its
reading, its meaning, its sound). The engine remembers both, so it never has to guess.

- A question about a word uses only words that were shown. If none fits, the engine shows a new one or
  asks something else.
- A word in a sentence is asked only where its kanji are read as on its card: 来る does not lead to 来た.
- A card counts as shown once the learner goes on from it. Closing the session on a card leaves it new.
- What was shown but never answered right gets its card again, once a session, right before its question.
- Wrong options come from what was shown too. Others fill in only when there are too few.
- The rule holds for every exercise, also for the extra ones and for one started on its own.

## Core and extra exercises

| Stage | Kanji | Kana |
| --- | --- | --- |
| Meet | `kanji-meaning`, `trace` | `kana-romaji`, `trace` |
| Strengthen | `type-meaning`, `write-meaning` | `type-romaji`, `write-kana-sound` |
| In words | `reading-in-word`, `type-word`, `listen-type` | `read-kana-word` |
| Confident | `read-sentence`, `kakitori`, `write-in-japanese` | |
| Everyday words | `everyday-word-meaning`, `everyday-word-recall` | |

All other exercises are extra. They stay out of ordinary sessions, and can be started on their own.
A liked extra exercise joins ordinary sessions; a disliked one follows the learner's setting (less
often, or never).

Without a Japanese voice, and for the kana that share a sound (ぢ, づ, を), kana are written from memory
with `write-meaning` instead of `write-kana-sound`.

## What is remembered

FSRS-5 decides when each memory is due. It is neither replaced nor tuned. What is scheduled:

- for a kanji: its meaning, its writing, and hearing it in a word;
- for a word: its reading;
- for an everyday word written in kana: its meaning;
- for a kana: its sound and its writing.

The readings of a kanji (on, kun) are learned through words. Their memories still grow with every word
that uses them and are shown in statistics, but they are not asked on their own.

FSRS counts every right answer, so five on one day could postpone a review by almost two weeks, though they say little
about tomorrow. Until a memory has lasted overnight a few times, its next review therefore comes no later than:

| Right on | Next review at the latest |
| --- | --- |
| 1 day, however many times | the next day |
| 2 different days | 2 days later |
| 3 different days | 7 days later |
| 4 and more | when FSRS says |

It is due from the morning of that day, whatever hour it was studied. A miss starts the count again. As with "Repeat more
often", only the date changes: what FSRS stores stays the same. Characters marked as known are not held to these waits.
For progress saved before days were counted, the count is filled in only for what was last asked on the day it was first shown.

## When a word is learned

A word counts as learned after 20 right answers, and each miss asks for one more, up to 30. Answers of every kind count:
reading it, hearing it, meeting it in a sentence, writing its kanji. Until then it comes back at least once a week,
also when FSRS would wait longer. Afterwards FSRS alone decides. Without the weekly limit the words of the first month
had 17 to 34 right answers after 90 simulated days; with it, 22 to 36. A word marked as known counts as learned at once.
Statistics shows how many words are learned.

## Everyday words written in kana

これ, とても, もう: no kanji leads to such words, though every text is full of them. 300 of them, 200 in hiragana and 100
loanwords, are part of studying kanji (`public/content/kana-words.json`, built by `npm run data:everyday`). They are the
commonest in the example sentences, commonest first; the meanings come from JMdict. Particles, endings and set phrases are
left out, because they are grammar.

- Reading kana is no test here, so the meaning is asked: first chosen from options, then the word is recalled from its
  meaning or from a sentence with a gap.
- One comes for every two characters met, so the two keep pace, and they take at most half of the day's new words.
- A session brings characters, words with kanji or everyday words, never two of these, to stay within three kinds of exercise.
- They are left out when the learner studies kana, one level, a list or chosen characters.

## When the next stage opens

Reading and writing advance separately:

| Next step | Opens when | Why |
| --- | --- | --- |
| Meaning without options | the meaning was chosen right once | Choosing can be luck; recalling it at once is what makes it last. |
| Writing from memory | the character was traced right once, or twice in any case | Tracing teaches the order of strokes, but copying more does not teach recall. |
| Words | the meaning was typed right once | A word is easier to keep when its kanji already mean something. |
| The next word of a kanji, up to 3 | the last one is Confident | One word that is known well beats three half-known ones. |
| Hearing a word | the word was read right without options | Then the ear meets something the learner can already read. |
| Confident (sentences) | the word was read right, without options, on 2 different days | Two answers on one day only show short-term memory. A night in between shows more. |
| Writing the word | Confident, and every kanji in it was written from memory | The word itself must not be the hard part. |

Trouble with writing must not hold reading back, so writing takes at most 35% of a session while reading is
waiting. With 20 or more writing reviews due, characters that were only traced wait before they are written from
memory; otherwise a learner who finds writing very hard would owe more reviews every week.

After a miss, that memory steps back: a word is asked on its own before it returns in a sentence, and a
character is written on its own before it returns in a word.

Words are the common ones listed with each kanji, first those made only of kanji the learner has met,
then those that show a reading not yet met. A kanji that has no such word after 3 days gets one with
an unfamiliar kanji in it; its card shows the reading.

## A day

1. What is due comes first. Only the room that due reviews leave in a session is used for new material,
   so the more has piled up, the less is new. Characters whose meaning was never recalled slow new ones down too.
2. At most 5 new characters or 5 new words in one session, and no more a day than "New characters a day"
   allows (counted separately for characters and words). A session brings one or the other: words when 3 or
   more characters wait for their first word, otherwise characters.
3. Characters that look alike are never introduced on the same day. Once both are known, they appear as
   each other's wrong options, and their questions follow one another.

## A session

About 20 questions of at most 3 kinds, in blocks from easy to hard.

- The kinds are the ones with the most, and most urgent, reviews. New material brings the kinds it needs.
- A liked exercise may take one block of a quarter of the session.
- New characters and words are shown right before the block that asks about them.
- A missed question comes back after the number of other questions the learner chose, with another kind of
  this session where one fits, otherwise the same one.
- The percentages of a session type steer which kinds are chosen, and 0% leaves a kind out. Exact counts
  ("at least 5 times") are followed as they are, even if they make more than 3 kinds.

## Difficult cards

"Repeat more often" raises the wanted chance of recall for a character and the words with it to 95%, unless the
learner's own setting is higher. By the FSRS curve this makes intervals 2.2 times shorter than at 90%.
Only the date a review is due changes, never the stored memory, so removing the mark restores the normal dates.

- A marked character never comes twice in a row, and marked ones make up at most half of a session while
  others are waiting.
- "You often miss these" suggests characters with at least 3 misses that make up a quarter or more of their
  reviews. The app never marks them by itself.
- In a session of chosen characters only ("Practise these now"), these two limits do not apply.

## "I already know hiragana"

Marks every character of the script as known. What was already practised keeps its memory as it is.

## Checked by simulation

    node tools/simulation/run.ts [folder of the engine] [new characters a day] [person]

Someone studies 90 days, at most 25 minutes a day, with N5 to N3 and 10 new characters a day. The table is the average of 3 seeds.
"Known" means at least 80% likely to be remembered a day after the last session. "Before" is the engine without this plan
(commit 352c677).

| Person | | Characters met | known | can write | Words known | Answers a day | Due at the end of days 26-30, 56-60, 86-90 | Asked before shown |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Weak | before | 133 | 17 | 56 | 78 | 206 | 66, 65, 68 | 667 |
| | now | 112 | 48 | 66 | 167 | 122 | 9, 12, 14 | 0 |
| Medium | before | 256 | 75 | 153 | 256 | 208 | 52, 65, 79 | 1254 |
| | now | 211 | 140 | 176 | 333 | 132 | 9, 10, 13 | 0 |
| Strong | before | 332 | 153 | 262 | 421 | 206 | 57, 73, 76 | 1612 |
| | now | 287 | 227 | 273 | 459 | 138 | 9, 10, 14 | 0 |
| Medium, writing very hard | before | 190 | 60 | 11 | 197 | 194 | 63, 80, 80 | 990 |
| | now | 128 | 54 | 26 | 196 | 109 | 12, 17, 27 | 0 |

"Due" counts characters with something overdue, by what each version schedules: the old engine also scheduled readings and
vocabulary for each character, so the two numbers are not quite the same thing. For the learner who finds writing very hard the
backlog is the largest, and it grows slowly: 27 after 90 days, 37 after 150 and 52 after 240, with 204 characters met by then.
That is about half a day of practice.

What the simulation led to: the 35% limit and the pause for writing. Without them that learner's writing backlog kept growing.

Everyday words and the 20 answers for each word share the same 25 minutes a day with the kanji. Against the plan without them
the medium learner knows 62 more words after 90 days and has met 38 fewer characters.

Before that, the short first waits (a day, two days, a week) were compared with FSRS dates alone: weak, medium and strong learners
remember more characters for the same number of answers a day, and less is overdue. The strong learner meets 25 fewer
characters and 34 fewer words are known in 90 days, because young material returns sooner.

The simulated memory (`tools/simulation/HumanMemory.ts`) forgets by a half-life, not by the curve of FSRS, and its numbers were
set before the first run. It still is a guess about people: it finds piled-up reviews and gaps in the plan, but it does not
prove that people learn better.
