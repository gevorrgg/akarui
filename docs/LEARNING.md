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
- Wrong options come from what was shown too. Others fill in only when there are too few.
- The rule holds for every exercise, also for the extra ones and for one started on its own.

## Core and extra exercises

| Stage | Kanji | Kana |
| --- | --- | --- |
| Meet | `kanji-meaning`, `trace` | `kana-romaji`, `trace` |
| Strengthen | `type-meaning`, `write-meaning` | `type-romaji`, `write-kana-sound` |
| In words | `reading-in-word`, `type-word`, `listen-type` | `read-kana-word` |
| Confident | `read-sentence`, `kakitori`, `write-in-japanese` | |

All other exercises are extra. They stay out of ordinary sessions, and can be started on their own.
A liked extra exercise joins ordinary sessions; a disliked one follows the learner's setting (less
often, or never).

Without a Japanese voice, and for the kana that share a sound (ぢ, づ, を), kana are written from memory
with `write-meaning` instead of `write-kana-sound`.

## What is remembered, and when a stage opens

FSRS-5 decides when each memory is due. It is neither replaced nor tuned. What is scheduled:

- for a kanji: its meaning, its writing, and hearing it in a word;
- for a word: its reading;
- for a kana: its sound and its writing.

The readings of a kanji (on, kun) are learned through words. Their memories still grow with every word
that uses them and are shown in statistics, but they are not asked on their own.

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

After a miss, that memory steps back: a word is asked on its own before it returns in a sentence, and a
character is written on its own before it returns in a word.

Words are the common ones listed with each kanji, first those made only of kanji the learner has met,
then those that show a reading not yet met. A kanji that has no such word after 3 days gets one with
an unfamiliar kanji in it; its card shows the reading.

## A day

1. What is due comes first. Only the room that due reviews leave in a session is used for new material,
   so the more has piled up, the less is new.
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

## "I already know hiragana"

Marks every character of the script as known. What was already practised keeps its memory as it is.
