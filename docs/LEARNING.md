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
| Strengthen | `type-meaning`, `write-meaning`, `type-reading` | `type-romaji`, `write-kana-sound` |
| In words | `missing-kanji`, `reading-in-word`, `type-word`, `listen-type` | `read-kana-word` |
| Confident | `read-sentence`, `kakitori`, `write-in-japanese` | |
| Everyday words | `everyday-word-meaning`, `everyday-word-recall` | |

All other exercises are extra. They stay out of ordinary sessions, and can be started on their own.
A liked extra exercise joins ordinary sessions; a disliked one follows the learner's setting (less
often, or never).

Without a Japanese voice, and for the kana that share a sound (ぢ, づ, を), kana are written from memory
with `write-meaning` instead of `write-kana-sound`.

## What is remembered

FSRS-5 decides when each memory is due. It is neither replaced nor tuned. What is scheduled:

- for a kanji: its meaning, its writing, its on'yomi, its kun'yomi, and hearing it in a word;
- for a word: its reading;
- for an everyday word written in kana: its meaning;
- for a kana: its sound and its writing.

Whether a word with kanji was completed (`missing-kanji`) is remembered too, as its meaning, but it is not scheduled: it only
says that the word may be typed next.

The on'yomi and the kun'yomi of a kanji are two memories, each with its own questions and dates: 日 is asked once for ニチ
and once for ひ, and the question says which of the two it wants. These are the readings on the card. The card is shown
once more right before a reading is asked for the first time. Once a reading was recalled and a shown word that uses it
was read without options, it is no longer asked on its own, because that word keeps it alive. If the word is missed, the
reading returns. All other readings are learned through words.

A kanji that is a word by itself has nothing around it to say how it is read. So for the word 日 (ひ) the answer にち counts
as right too, both when the word is read and when it is typed from its meaning. In a compound or a sentence only the
reading used there is right.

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

## Everyday words written in kana

これ, とても, もう: no kanji leads to such words, though every text is full of them. 300 of them, 200 in hiragana and 100
loanwords, are part of studying kanji (`public/content/kana-words.json`, built by `npm run data:everyday`). They are the
commonest in the example sentences, commonest first; the meanings come from JMdict. Particles, endings and set phrases are
left out, because they are grammar.

- Reading kana is no test here, so the meaning is asked: first chosen from options, then the word is recalled from its
  meaning or from a sentence with a gap.
- One comes for every two characters met, so the two keep pace, and they take at most half of the day's new words.
- A session brings characters, words with kanji or everyday words, never two of these, to stay within three kinds of exercise.
- Statistics counts a word as learned once it was recalled without options on 2 different days and not missed since.
- They are left out when the learner studies kana, one level, a list or chosen characters.

## Lessons

The page Lessons shows the whole plan for kanji. Every kanji of every level is in exactly one lesson, and new kanji come in
the order of the lessons, easiest level first. The lesson the next kanji belongs to is marked "Up next".

- N5 to N2 have 18, 33, 77 and 84 lessons of 3 to 6 kanji, put together by hand (`tools/data/curatedLessons.ts`): Count 1 to 5,
  The Elements, Joy and Love, Crime. N1 and beyond hold thousands of kanji, up to 12 to a lesson. They are grouped by topic, and what
  fits no topic by its radical or another part it shares: "Hand 手". Only kanji without a common part are in "More Kanji".
- "Add to Study" puts a lesson next: its kanji go on My list, and ordinary sessions introduce those first, whatever their
  level. The number of new kanji a day and the look-alike rule still hold.
- "Start Lesson" studies only that lesson, at once and without the daily number.
- A lesson also lists common words that use its kanji, compounds first.
- Learners can make lessons of their own. They are not part of the plan until they are added to study.

A kanji learned out of order simply counts as met; the plan goes on with the next one that is not.

## When the next stage opens

Reading and writing advance separately:

| Next step | Opens when | Why |
| --- | --- | --- |
| Meaning without options | the meaning was chosen right once | Choosing can be luck; recalling it at once is what makes it last. |
| Writing from memory | the character was traced right once, or twice in any case | Tracing teaches the order of strokes, but copying more does not teach recall. |
| The on'yomi and the kun'yomi | the meaning was typed right once | Four new things at once would be too many. |
| Words | the meaning was typed right once | A word is easier to keep when its kanji already mean something. |
| The next word of a kanji, up to 12 (3 for a kana) | the last one is Confident | One word that is known well beats three half-known ones. |
| Typing a new word | one easy question was right. A new word with a kanji that looks like another one already met is completed: its meaning is given, that kanji is missing, and the reading is hidden until the answer. Any other word has its reading chosen | Completing a word teaches telling look-alikes apart, so it is asked only where there is something to mix up. Showing the reading would give the kanji away. |
| Hearing a word | the word was read right without options | Then the ear meets something the learner can already read. |
| Confident (sentences) | the word was read right, without options, on 2 different days | Two answers on one day only show short-term memory. A night in between shows more. |
| Writing the word | Confident, and every kanji in it was written from memory | The word itself must not be the hard part. |

Trouble with writing must not hold reading back, so writing takes at most 35% of a session while reading is
waiting. With 20 or more writing reviews due, characters that were only traced wait before they are written from
memory; otherwise a learner who finds writing very hard would owe more reviews every week.

After a miss, that memory steps back: a word is asked on its own before it returns in a sentence, and a
character is written on its own before it returns in a word.

Words are the common ones listed with each kanji. Compounds of two kanji come first, because most written words are such
compounds, and each one shows two kanji at work: 火山, 水中, 大雨. For each kanji the next word is, in this order:

1. a compound of familiar kanji that shows the on or kun reading not met yet;
2. any other word of familiar kanji that does, such as 日 (ひ) or 食べる;
3. another compound of familiar kanji;
4. from 3 days after the kanji was met, a compound with an unfamiliar kanji, such as 火力 for someone who knows only 火.
   Its card shows the reading. With one level chosen, these words may use kanji of the next harder one;
5. anything else. Words with more than 3 kanji, such as 四十九日, are left out.

The content lists up to 6 extra compounds for each N5 and N4 kanji, on top of its usual words: the commonest in JMdict made
of two N5 or N4 kanji, such as 水力 and 海水 (`tools/data/elementaryCompounds.ts`).

A new word gets one easy question before it is typed, not two. Completing it and also choosing its reading cost the medium
learner 37 words in 90 days. The reading is chosen for words of a single kanji, for words without a kanji the learner could
mix up, and for words that were missed. Extra practice, which fills a session when nothing else is left, may complete any word.

## Stars

A kanji has four stars, a kana three, one for each thing the learner can do with it (`engine/training/mastery.ts`):

| Star | Reached when |
| --- | --- |
| Meaning (sound, for a kana) | it was recalled without options |
| Reading (kanji only) | its on'yomi, its kun'yomi or a word with it was read without options |
| Writing | it was written from memory |
| Words | a word with it was read without options on 2 different days |

A miss takes the star away until the next right answer. The stars are worked out from what is remembered anyway, so nothing
more is saved, and they never decide what is asked. They are on the page of a character, which also says what comes next, and
in its lesson, where one line says what the four stars stand for. The outlines that mark a kanji as learning or
learned are explained there only once a kanji of the lesson has one. "Learned" stays what it was: a measure of how strong the memories are.

## Pictures

74 kanji that look like something, such as 山, 魚 and 竜, have a picture on their card and on their page: a drawing with the strokes of the kanji
on top, and a sentence that says what it shows. The picture takes the place of the plain character, so that the same kanji
is not shown twice. They were drawn for Akarui (`tools/data/pictures.ts` and `picturesOfThings.ts`, written to
`public/content/pictures.json` by `npm run pictures`). They help to remember and do not claim to be the origin of the
character. A question never shows one.

## The parts of a kanji

Most kanji are made of simpler ones, and their parts explain them better than a picture: 明 is the sun and the moon, so bright.
The card and the page of such a kanji show its parts with their names, and a line that joins them. A question never shows them.

- The parts come from KanjiVG. For N5 to N3 they were checked, and the line was written for Akarui (`tools/data/kanjiStories.ts`).
  Like the pictures, the lines help to remember and do not claim to be the origin of the character.
- For N2 and beyond there are the parts and, where it is true, the part that shares an on'yomi with the kanji (泳 and 永, both エイ),
  worked out from the readings in the content. A division that needs a bare stroke is left out.
- A kanji that cannot be divided into parts with a meaning, such as 年, has no breakdown.

`npm run breakdowns` writes `public/content/breakdowns.json`; `npm run data` does it too.

## A day

1. What is due comes first. Only the room that due reviews leave in a session is used for new material,
   so the more has piled up, the less is new. Characters whose meaning was never recalled slow new ones down too.
2. At most 5 new characters or 5 new words in one session, and no more a day than "New characters a day"
   allows (counted separately for characters and words). A session brings one or the other: words when 3 or
   more characters wait for their first word, or when there are fewer than 2 words with kanji for each kanji met,
   otherwise characters.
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
| | now | 103 | 77 | 75 | 215 | 148 | 8, 10, 9 | 0 |
| Medium | before | 256 | 75 | 153 | 256 | 208 | 52, 65, 79 | 1254 |
| | now | 178 | 156 | 150 | 415 | 146 | 5, 6, 7 | 0 |
| Strong | before | 332 | 153 | 262 | 421 | 206 | 57, 73, 76 | 1612 |
| | now | 241 | 227 | 226 | 585 | 146 | 5, 7, 6 | 0 |
| Medium, writing very hard | before | 190 | 60 | 11 | 197 | 194 | 63, 80, 80 | 990 |
| | now | 110 | 70 | 24 | 263 | 120 | 8, 9, 11 | 0 |

"Due" counts characters with something overdue, by what each version schedules: the old engine also scheduled readings and
vocabulary for each character, so the two numbers are not quite the same thing. For the learner who finds writing very hard the
backlog is the largest, and it grows slowly: 11 after 90 days and 58 after 240, with 212 characters met by then.
That is about half a day of practice. (The 240 days were simulated before words were completed first.)

That learner's runs also fall into two groups. After 120 days some have met about 155 characters and know 130 of them, others
have met about 115 and know 60. It was so before the lessons too (4 of 6 seeds in the slower group, and 3 of 6 with the lessons).
In the slow run looked at closely, nearly all writing in words went through `write-in-japanese`, which asks for every kanji of
the word and took about two thirds of the time; in the fast one it went through `kakitori`. The two are meant to take turns, but
the session planner tends to stay with one of them. This is a known weakness, not solved yet.

What the simulation led to: the 35% limit and the pause for writing. Without them that learner's writing backlog kept growing.

Asking the on'yomi and the kun'yomi separately and putting compounds first changed the balance. Against the plan before it, every
simulated learner knew more words after 90 days (weak 209 instead of 161, medium 412 instead of 341, strong 581 instead of 508)
and had met fewer characters (medium 181 instead of 229), because questions about readings take time and 2 words come with each
kanji. With the separate readings but without the rule of 2 words for each kanji, the medium learner knew only 283 words.

Completing new words costs little. Words known after 90 days, on average of 6 seeds:

| Person | never completed | every new word completed | only words with a met look-alike (now) |
| --- | --- | --- | --- |
| Weak | 205 | 205 | 206 |
| Medium | 430 | 422 | 421 |
| Strong | 600 | 582 | 588 |
| Medium, writing very hard | 283 | 274 | 268 |

Limiting it saves almost nothing, because most kanji soon have a look-alike the learner has met. It is kept because a word
without one has nothing to mix up. The simulation cannot see what the question is for: telling the right kanji from its look-alikes.
For the learner who finds writing very hard the average depends on how many seeds fall into the slow group described above. In
5 other seeds it was 3 of 5 both before and after.

Putting the kanji in the order of the lessons changed little beside the spread between seeds.

The next three comparisons were made before those changes.

Everyday words share the same 25 minutes a day with the kanji. Against the plan without them the medium learner knows 70 more
words after 90 days and has met 20 fewer characters.

A fixed number of answers for each word (20 to 30, with a review at least every week until then) was tried and taken out: it
took time from new words, and the strong learner knew 49 fewer after 90 days, while the others gained nothing.

The short first waits (a day, two days, a week) were compared with FSRS dates alone: weak, medium and strong learners
remember more characters for the same number of answers a day, and less is overdue. The strong learner meets 25 fewer
characters and 34 fewer words are known in 90 days, because young material returns sooner.

The simulated memory (`tools/simulation/HumanMemory.ts`) forgets by a half-life, not by the curve of FSRS, and its numbers were
set before the first run. It still is a guess about people: it finds piled-up reviews and gaps in the plan, but it does not
prove that people learn better.
