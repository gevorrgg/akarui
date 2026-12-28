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
- What was shown but never answered right in **scheduled practice** gets a reminder card once a session,
  right before its question. A card already confirmed in this session needs no reminder.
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
- for a word: meaning, reading, listening, recall from a gloss and handwriting have independent dates;
- for an everyday word written in kana: its meaning;
- for a kana: its sound and its writing.

Whether a word with kanji was completed (`missing-kanji`) is remembered as a meaning result. In ordinary study it
says that the word may be typed next. In Words its own date can bring the meaning back for review.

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

## Vocabulary throughout the course

[The vocabulary guide](WORDS.md) describes the Smart planner, cohort admission and
recovery thresholds. Vocabulary runs alongside the current script; reviews can cross
a route boundary. A spelling becoming readable is **not** a word being recalled.

## Everyday words written in kana

これ, とても, もう: no kanji leads to such words, though every text is full of them. 300 of them, 200 in hiragana and 100
loanwords, are available during the appropriate kana stage and later practice (`public/content/kana-words.json`, built by `npm run data:everyday`). They are the
commonest in the example sentences, commonest first; the meanings come from JMdict. Particles, endings and set phrases are
left out, because they are grammar.

The following describes the dedicated everyday-word exercises in character profiles, not the Smart word turn:

- Reading kana is no test here, so the meaning is asked: first chosen from options, then the word is recalled from its
  meaning or from a sentence with a gap.
- One comes for every two characters met, so the two keep pace, and they take at most half of the day's new words.
- A session brings characters, words with kanji or everyday words, never two of these, to stay within three kinds of exercise.
- Statistics counts a word as learned once it was recalled without options on 2 different days and not missed since.
- They are left out when the learner studies kana, one level, a list or chosen characters.

## Learn and Quick Practice

The main button follows the active session type. Its preview uses an unstarted session with a
private seed, not the number of unseen signs in the library. It shows a row within a family,
the learned share of the family, the new material and scheduled reviews. Time is an estimate:
recent active time per graded question (bounded to 4–45 seconds; 9 before any answers today)
plus 36 seconds per character introduction. There is no timer. Today's question setting
doubles as a goal; it does not close practice. Activity counts local calendar days, not groups
of 24 hours. An unfinished today does not break a run that included yesterday. The full calendar
lives in Progress. On phones and tablets, the flame and day count on Learn open that calendar.

Learn starts the saved profile directly (Smart session by default). Choose a different permanent
profile in Exercises → Settings. Quick Practice has four slots: Characters, Words, Handwriting and
Listening by default. Edit presents the same grid without launching practice. Each tile opens
a native dropdown of available replacements with the current choice checked. A disabled
pin stays in its slot. Drag to insert a tile or use its accessible move actions. On the Mac,
Option and an arrow key move the focused tile. Escape dismisses a menu before it can
cancel the editor. Restore Defaults changes only the
draft, Cancel discards it and Done saves it. Older lists show the first four recognised exercises,
filling gaps from the defaults without duplicates. No pin changes automatic likes, dislikes or profile weights.
An explicit drill can practise familiar signs even when their reviews are not due. It uses
the active question budget, not the remaining daily goal. A tiny pool can end earlier rather
than repeatedly ask the same question. Even traditionally timed exercises are untimed when
launched from a pin. Kanji listening can introduce a readable word, then test only its sound.

Session accuracy is the share of correct first attempts, excluding the introduction sequence
and retries. A new sign is one introduced in this session; it need not be learned yet. A newly
readable spelling requires every sign in it to be learned, including kana endings, and at least
one of them to have crossed that threshold during the session. This is **not** a vocabulary
credit. The separate word counter uses spaced recall. Review missed signs and missed words
independently; a wrong translation is not evidence against a particular character.

## Known kanji and word selection

“I already know” on a kanji skips its remaining standalone questions in that session, including a
question already waiting behind a reminder card. In later automatic sessions, a previously marked
kanji is not used to fill spare slots. Its due skills, mistakes, and explicit requests (including
Repeat more often and targeted drills) remain eligible. The engine recognises the existing mark
from memories seeded without an exercise; it does not change FSRS, migrate old saves, or grant
credit for words.

For new vocabulary, Smart sessions use compounds (including repeated signs such as 九九),
words with kana endings such as 美しい and natural kana spellings. They do not introduce
an isolated kanji again just to fill a vocabulary turn. Existing cohorts and genuine
reviews still count. Quick Practice → Words can use a one-kanji entry when there is no
contextual alternative or the word has already been shown. It still prioritises missed
and due words and requires familiar spelling components.

An explicit request for the dictionary word 水 remains valid even when the character
is already familiar. The first check asks for the reading, not the character's meaning.
Practice focuses on reading and, with sound enabled, listening. Other skills can still
return for a retry or an outstanding review. A one-kanji entry is not used to pad a
word–meaning matching board. Its memory remains separate from the character's.

## Quick Practice: Words

**Words** starts immediately with the usual session length. It does not introduce characters, change
the regular plan or count a word result as a review of its first letter. The engine chooses words from
the bundled vocabulary. A word must be spelled with familiar signs, including the whole sound きゃ,
not just き. For kanji, the automatic pool respects the selected levels. Reading and the summary
can request particular words; the first usable word selects one script for the entire set.

Words with a missed or due skill come first. Among new words the engine favours signs met recently
and earlier entries in the dictionary's common-word lists. After あいうえお alone, a learner can
already meet いいえ. 愛, 家, 上 and 青 wait for their actual spellings. Katakana has its own
starter words, not mechanical transcriptions of hiragana words.

Before a word is tested for the first time, its card shows the spelling, reading, meaning and
pronunciation. It includes the kanji and their meanings when available. A dictionary example
appears with its translation only if it fits the learner's script and familiar signs. There is no
generated example. Leaving on the card does not save it as shown.

The session rotates between choosing a meaning or a word, matching words and meanings, rebuilding a
word from tiles, choosing or typing a reading, identifying or typing what was heard, and handwriting.
Only shown words are matched. Choices always have four different answers; an insufficient pool
switches to a different task instead of adding foreign signs. With no voice, listening is skipped.
Handwriting needs a successful meaning test, unaided reading and a writable model for each sign
that has already been written from memory. A tile such as キャ stays together on the pad too.

Each skill has its own FSRS date in the word's saved row. A board counts as one question, but a
miss affects only the mistaken words. Listening or drawing a word never advances its count of
days read unaided. Earlier backups without listening or writing start those skills untested.
Sync merges each memory independently. The time budget in the [simulation](LEARNING-COMPARISON.md)
covers ordinary study, not optional additional Words sessions.

## The first Start Learning

With no saved settings, characters, words or reviews, Learn starts a course:
**Hiragana → Katakana → Kanji**. The first session starts with あ. All three kana groups are
enabled initially. The first rows are あいうえお, かきくけこ, がぎぐげご, then さしすせそ.
The same order starts again with ア in katakana. A dedicated alphabet lesson uses one
script. Smart vocabulary turns can revisit earlier scripts without mixing the alphabets
on a board. Recent introductions, due work and the available question budget determine
when the next word cohort fits. The first session of the day protects an unfinished alphabet
from being displaced by yesterday's vocabulary. The usual daily limit spans script changes.

A row is ready to give way to the next once **shown**. An alphabet is finished when every
sign in its **enabled** rows counts as **learned** in Lessons, including signs explicitly
marked known. Confirming the final card, answering an ungraded check or running out of new
cards for today does not end a stage. The engine checks at the end of practice, never between
two questions, and also when marking signs known, changing groups, reopening or merging progress.
There is no second list of completed lessons to keep in sync.

On Learn, **I already know hiragana** asks for confirmation, gives credit for hiragana and
moves to katakana. **I already know katakana** then leads to kanji. This also works on a
manually selected alphabet. Existing memories and practice dates stay intact. Learn has
no script switcher or separate skip button. To try kanji without claiming any kana, open a
kanji lesson in Lessons. Launching a lesson or an exam does not choose a different course.
The saved plan survives restart and backup restore.
Stored plans without a course flag stay manual, even if their first card has not been opened.
Erasing progress preserves manual choices; an active course starts over at hiragana.

## Lessons

Lessons opens on **My Path**. Kanji, Hiragana, Katakana and Words are independent libraries
for studying ahead or revisiting material. Cards has only those four categories. Browsing
either page, starting a lesson or taking an exam does not select a different course.
Genuine answers in practice contribute to the same memories as automatic sessions.

### Whole-course completion

The ring beside the Lessons title counts **finished built-in lessons**, not answers,
characters plus words, time spent, current recall, or exam readiness. The current
catalogue has 17 hiragana families, 17 katakana families, 651 kanji lessons and
1,156 topic lessons (1,841 total). Count each source lesson once. The path reuses
those sources; learner-created decks and personalised cohorts add no denominator.
Practising the same material elsewhere still counts toward the built-in lessons.

A character needs its recorded learning milestone (including an explicit mark as
known). A word needs the course's independent recall-day threshold and a successful
unaided reading or meaning recall. All entries in the lesson must qualify. A later
mistake or due date can change the current practice state, not the historical credit.
No new event, memory or backup field is written. The first completion is 0.05%
in this catalogue; 100% is reserved for completing the last lesson. Tap the ring
to see the counts. The thin bar below the selector describes only the current
stage or shelf. On a kana shelf its label is just the number learned / total.

### My Path

The eight sections are **Hiragana, Katakana, JLPT N5, JLPT N4, JLPT N3, JLPT N2,
JLPT N1 and Advanced**. Each preserves the order of its character lessons. Within
a section, a caption such as *Basic*, *Numbers & Counters* or *Nature* introduces
the following rows. Captions are not controls. A subject can recur at another level:
the first N5 counters do not bring the N2 lesson containing 数値 forward.

Section headers count only learned characters, including those marked known.
Kana shows learned / total; each kanji stage shows the percentage rounded down.
Vocabulary has its own row counts. The separate meter below the selector follows the
configured study sequence (including enabled kana groups, My List or a custom
profile), not whichever lesson is open. Its percentage describes the selected
Akarui stage, **not** JLPT exam readiness. The independent kana libraries still show
Basic and Combined even if regular sessions use only some of those rows.

The current lesson is the one previewed by Learn for the selected profile and remaining
budget. For a word review spanning multiple lessons, keep the position in the character
course instead of inventing a review lesson. With no scheduled sign and no budget for
introductions, use the first unfinished sign in the configured course, or its final
sign if complete. Never use the order in which records arrived from another device.
The next character lesson is the first different one with unseen material in the
selected order, respecting enabled kana groups, the learner's kanji list and course
settings. Neither indicator locks any lesson.

The current section starts open. Disclosure choices and scroll anchors belong to the
device, not to the study plan. Search covers the entire path, including closed sections.
Searching for *Numbers & Counters* finds lessons under that heading across stages.
Returning from a lesson or clearing a search restores the list rather than starting
another trip to the current lesson.

### Words

My Path places each complete vocabulary lesson after **all** its spellings become
possible in course order. Learn can offer a smaller [personal turn](WORDS.md#smart-session)
earlier. After 一二三, for example, *Counting things* can cover 一つ, 二つ and 三つ
without asking about 四つ or 五つ. The current row opens only that part of the lesson.

**Words** lists complete lessons directly under topic headings for study at any time.
Search matches topics and lesson titles as well as the spelling, reading, romaji and
translation of entries in thematic and custom lessons. All uses of a word share the
same five skills.

### My Lessons

The **+** next to Search opens the editor for the selected category. On My Path it first
asks which of the four kinds to create. Custom lessons appear only in their own library,
not in My Path. Word lessons store ordered dictionary keys. Name, description and contents
can be edited later, but the type is fixed. Old lessons without a script remain kanji lessons.

The engine removes duplicates and characters outside that script. For example, pasting
`きゃ キャ きゃ きゅ 水` in a hiragana lesson gives two cards: きゃ and きゅ. A combination
is a single sound in the editor, tiles, progress and questions. Start Lesson uses the first
unfinished row in the order entered and the same daily allowance as built-in kana lessons.
Editing or deleting a lesson never deletes character progress.

### Hiragana and katakana

**Cards** shows the traditional 26 rows per alphabet. **Lessons** groups these into 17
independently startable families per alphabet, with the base row first. These are the lessons in
study order; each plus sign separates **sessions**, not alphabets:

| Group | Rows, named by their first sound |
| --- | --- |
| Basic (71 sounds) | あ, か + が, さ + ざ, た + だ, な, は + ば + ぱ, ま, や, ら, わ |
| Combined (33 sounds) | きゃ + ぎゃ, しゃ + じゃ, ちゃ, にゃ, ひゃ + びゃ + ぴゃ, みゃ, りゃ |

Basic and voiced rows have five signs except や ゆ よ and わ を ん. Each combined row has three
sounds: きゃ, きゅ, きょ are three cards, not six. The content builder, Lessons and the training plan use
the same chart in `engine/content/kanaRows.ts`. No second list of kana lessons is stored in `decks.json`.

- Cards shows a centred line for each row under Basic, Voiced and Combined. Built-in names
  use the first sound (Ka) or the family's first sounds (Ka + Ga), without a suffix. Filtering
  hides empty rows without merging the rest or renaming a row when its first sign is missing.
  A text search on Cards still looks across scripts. Search on Lessons uses the selected script.
- Katakana follows the same order in separate lessons. きゃ + ぎゃ and キャ + ギャ have separate
  cards, choices, boards and progress. No example or feedback introduces the other script.
  The explicit exercise for comparing the two scripts remains available outside lessons.
- Regular study walks the families in order, filtering **rows** by `study.kanaGroups`. The
  three settings remain Basic, Voiced (including handakuten) and Combined. Basic alone skips
  が after か; Voiced alone starts at が. Combined includes its own marked sounds such as ぎゃ.
- “Up next” is the family containing the first enabled row with an unseen character. The fraction is **learned** out of
  total, not merely shown. Marking a sound or the whole alphabet known counts as learned too.
- An ordinary session introduces at most one row. It finishes a partially shown row first and never
  fills the gap with the next row. Reviews can leave no room for a new row; otherwise its 3–5 cards
  stay together even in short sessions. Only the remaining daily allowance can split a row. For a
  limit of three, the first two batches are あいう and えお, not あいう and えおか.
- On a manual plan, if yesterday had about one session's worth of answers (including its retry
  allowance) and brought new words but no new signs, today's first available row comes before
  another batch of new words. Due reviews and the daily limit still come first. Longer days
  allow more room for the ordinary vocabulary queue.
- Look-alikes **in** a row are met together on purpose, for instance あ and お. If another row met
  today contains a look-alike (い and こ), the next row waits intact rather than dropping a sound or
  skipping ahead. A row is complete once all its cards have been confirmed, not when all are mastered.
- **Start Lesson** overrides the automatic order, group filter and look-alike check, but not
  the daily new-character allowance. It introduces at most one row and can review familiar signs
  from the same family. Start the same lesson again to continue: は → ば → ぱ takes at least
  three sessions. At the limit, reviews still work; a completely new lesson explains why it
  cannot start. Marking a reminder from a previous day as known never refunds a slot today. There is no
  “Add to Study” for kana: My list is for kanji, while My Lessons supports all three scripts.

### Kanji

Every kanji of every level is in exactly one lesson, and new kanji come in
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
| Writing from memory | the independent introduction drawing succeeded in this session, or the character was traced right once in practice, or twice in any case | A successful introduction can remove a guide, but cannot award a review. |
| The on'yomi and the kun'yomi | the meaning was typed right once | Four new things at once would be too many. |
| Words | the meaning was typed right once | A word is easier to keep when its kanji already mean something. |
| The next word of a kanji, up to 12 (3 for a kana) | the last one is Confident | One word that is known well beats three half-known ones. |
| Typing a new word | one easy question was right. A new word with a kanji that looks like another one already met is completed: its meaning is given, that kanji is missing, and the reading is hidden until the answer. Any other word has its reading chosen | Completing a word teaches telling look-alikes apart, so it is asked only where there is something to mix up. Showing the reading would give the kanji away. |
| Hearing a word | the word was read right without options | Then the ear meets something the learner can already read. |
| Confident (sentences) | the word was read right, without options, on 2 different days | Two answers on one day only show short-term memory. A night in between shows more. |
| Writing the word | Confident, and every kanji in it was written from memory | The word itself must not be the hard part. |

Trouble with writing must not hold reading back. While reading is waiting the ordinary plan reserves at
most 35% for kanji writing and 40% for kana writing, unless the learner asked for a higher share.
A two-question plan can fit one sound and one drawing. Retries and the ungraded introduction are
separate from these shares. With 20 or more writing reviews due, characters that were only traced wait before they are written from
memory; otherwise a learner who finds writing very hard would owe more reviews every week.

After a miss, that memory steps back: a word is asked on its own before it returns in a sentence, and a
character is written on its own before it returns in a word.

Words are the common ones listed with each kanji. Compounds of two kanji come first, because most written words are such
compounds, and each one shows two kanji at work: 火山, 水中, 大雨. For each kanji the next word is, in this order:

1. a compound of familiar kanji that shows the on or kun reading not met yet;
2. any other word of familiar kanji that does, such as 日 (ひ) or 食べる;
3. another compound of familiar kanji;
4. another word whose complete spelling is familiar. There is no time-based exception for unknown kanji. Words with more than 3 kanji, such as 四十九日, are left out.

The content lists up to 6 extra compounds for each N5 and N4 kanji, on top of its usual words: the commonest in JMdict made
of two N5 or N4 kanji, such as 水力 and 海水 (`tools/data/elementaryCompounds.ts`).

A new word gets one easy question before it is typed, not two. Completing it and also choosing its reading cost the medium
learner 37 words in 90 days. The reading is chosen for words of a single kanji, for words without a kanji the learner could
mix up, and for words that were missed. Extra practice, which fills a session when nothing else is left, may complete any word.

## Stars

A kanji has four stars. Kana have two for sound and writing, plus one if there are words to practise
(`engine/training/mastery.ts`). Combined sounds use their composed stroke model in scheduled practice
as well as during introductions. Kana that cannot be distinguished by ear do not require a separate
listening result to count as learned.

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
3. In the automatic plan, look-alikes wait for different days except within a kana row. Once both are known, they appear as
   each other's wrong options, and their questions follow one another.

## A session

### Meeting new characters

Before scheduled practice, finish **one character at a time**, for both kana and kanji:

1. Read the card and confirm it.
2. Trace the character in stroke order, with a model and stroke hints.
3. Write it again from its sound or meaning. The pad shows the usual centre lines unless disabled,
   but no model, arrows or automatic stroke feedback. Hint is available on request outside exams.
   Check the whole drawing at the end.
4. Choose the sound in romaji for kana or the meaning for kanji. Only then show the next card.

Combined kana are one sound and one drawing. The model places a smaller ゃ, ゅ or ょ (or its
katakana counterpart) after the first sign. Content without stroke paths can still use the choice.

Every single-answer choice, including the first one, has **four distinct options**. The three wrong
labels in a card check favour confirmed characters from this row or lesson, then other familiar
characters. Where necessary, use plain labels from comparable unseen cards without revealing their
symbols. Exclude equivalent sounds and overlapping meanings. Never offer a shorter list just
because a particular exercise cannot find enough unambiguous alternatives. Matching boards and
multiple-selection questions are not single-answer choices.

A wrong choice brings back the same card and then just its choice, not another two drawings.
It is not a second introduction. Choosing
“I don't know” again after the reminder moves on without awarding credit, so skipping cannot trap the
learner in a loop. “I know this already” skips the check and leaves that character off the board.
One shuffled matching board then covers the new characters and their sounds or meanings. It uses only
distinct answers shown on the cards and is omitted if fewer than two can be matched. It runs once.

Neither the two drawings nor the checks measure durable recall: the model was just on screen.
Neither a success nor a miss updates FSRS, changes due dates, opens a skill, schedules a normal retry
or contributes to accuracy, daily questions or the summary. The **session** counter and bar do
count each card, drawing, choice and matching board. Five drawable characters with a board and
20 scheduled questions start at `0 / 41`: the first trace reads `1 / 41`, freehand `2 / 41`, the
choice `3 / 41`, and the first scheduled question `21 / 41`. Feedback advances the count once;
Continue does not count it again. Skips, reminders and retries can change the total. The
new-character allowance is charged when the card is confirmed.

With autoplay on, pronounce the new card on its first appearance and after a successful
independent drawing. Tracing, failed attempts, the immediate choice, reminder and mixed board
are silent. Manual playback is separate. In graded reading tasks, accepted alternative readings
are spoken as entered (for example, `yon` for 四 gives よん), not as the first dictionary reading.

If the session ends here, the next session can still give the normal reminder before testing that character.

### Scheduled practice

About 20 questions of at most 3 kinds, in blocks from easy to hard.

- New dakuten and handakuten rows keep the full introduction, including the mixed board. When
  typing is enabled, go straight to graded sound recall instead of repeating the four-way choice.
  Budget one sound and up to one writing question per new sign, plus waiting reviews, within
  the session limit. With correct answers and no reviews, that is 10 rather than 15 graded
  questions for five sounds, or 6 rather than 9 for a combined row. A miss still receives
  normal feedback and retries, with the original retry allowance. Choice-only sessions and
  explicit question counts are respected. No FSRS credit comes from the introduction.
- The kinds are the ones with the most, and most urgent, reviews. New material brings the kinds it needs.
- An independent drawing that passed can replace the next automatic trace of that sign with a
  graded drawing from a cue. A miss, a requested trace, disabled recall or a paused writing queue keeps
  the guide. Only the graded drawing can earn a review. This permission expires with the session.
- Hearing a sound in dictation and reading a whole word do not postpone the separate test of reading
  an isolated kana. In an adaptive session a single missing kanji is preferred to writing an entire
  compound. Whole-word writing remains directly available and can be scheduled after three writing
  reviews if no suitable gap is available.
- A liked exercise may take one block of a quarter of the session.
- New words still get their cards right before the block that asks about them, not a character check.
- A missed question comes back after the number of other questions the learner chose, with another kind of
  this session where one fits, otherwise the same one.
- The percentages of a session type steer which kinds are chosen, and 0% leaves a kind out. Exact counts
  ("at least 5 times") are followed as they are, even if they make more than 3 kinds.

### Recommended settings

Every slider shows its current value and a separate **Recommended** value from the engine.
For the daily limits and retention these are the original settings, not the last saved values.
For recall and category weights a built-in session type uses its own original mix, and a custom
type uses the balanced mix. Category recommendations are shares of that reference mix, not
percentages recalculated with the learner's other weights. A recommended 0% means off by default.
Reading a recommendation never edits a setting or a session type.

## Difficult cards

A **flag** requests more practice. A **bookmark** only saves a card for later. They can be set
independently, even before the learner has seen or answered the card. Neither action is an answer,
an introduction, a vote for an exercise, an entry in My List or a change to the study route.
The orange flag replaces the old Repeat more often control; existing flags have the same effect.

The engine chooses the target. A dictionary word such as 美しい is separate from 美 and from any
other word containing it, even when word and character have the same spelling. A cue for a single
missing sign is not itself the target. The learner can flag or save a single target on the card,
while writing or answering, and during feedback. For a board, the engine returns individual
targets **after** checking. Exams never show marks before checking and marks never affect scoring.

The books control in Cards filters the current script or Words to Saved, including during search.
The Difficult flag is retired only after [stable post-flag practice](WORDS.md#flags-history-and-migration).
 Exercises → Difficult
Cards separates manual flags, frequent mistakes and confused pairs. Any of the four saved/difficult
collections can occupy a Quick Practice slot. A drill reads current membership and the search, not
just the visible page of results. An empty list stays empty. Deliberately practising a saved word
can introduce it even if the learner has not met all its characters. This does not teach the
characters by implication. A single-word collection asks for one retrieval, not a whole session
of the same prompt. Distractors and matches come from the same script.

The **character** flag (formerly "Repeat more often") raises desired retention for the character
and its words to 95%, or the learner's own setting if higher. By the FSRS curve this makes
intervals 2.2 times shorter than at 90%. Only the due date changes, never the stored memory.
Removing the mark restores the normal dates.

Flagging a **word** applies the same retention floor to its own reading, meaning, listening and
writing schedules, without copying the flag to its components or boosting retention twice.
Due and missed skills come first; a flag does not create a review for every skill. With ordinary
alternatives available, flagged words get at most half the regular Words rotation. Explicit
collection practice is intentionally restricted to the requested material.

- A marked character never comes twice in a row, and marked ones make up at most half of a session while
  others are waiting. These two limits do not apply in a drill restricted to chosen characters.
- Frequently missed suggests unflagged characters and words with at least 3 misses in at least
  a quarter of the reviews of their still-struggling skills. Three distinct days of correct
  practice since the last lapse retire that skill's old mistakes from the suggestion, not from
  history. Repeating on the same day cannot clear them. Recommendations never edit manual flags.

An additional signal is missing the same sign in two completed exams within 30 days. Compare
combines both directions of a pair within one script. It requires three mix-ups and at least
5% of attempts, or five mix-ups. Dated pairs age out after 45 days; old backups without dates
use their counts. The two real cards, their sounds and a six-question contrast drill are
available on demand. Drilling the complete list creates separate rounds for each script.

## Looking at a widget is not practice

The [Card Deck widget](WIDGETS.md) uses the same Saved and Difficult selections as the app.
Often Confused contains the distinct members of qualifying pairs. Recently Learned uses the
last 20 symbols with a learning date, not just an introduction. Viewing an unlearned card,
revealing an answer or advancing the deck does not introduce a symbol, schedule a review,
spend the daily allowance, count as activity or contribute to accuracy.

## Cards exams

An exam snapshots the active shelf and intersects it with search and the selected strength
filter. Start with Mixed, or a supported single skill. All covers the eligible deck; a matching
board tests multiple characters but is one question. Fixed sizes deal without replacement
until another pass is needed. Mixed shuffles skill cycles and avoids repeating a skill when an
alternative is available. Matching needs distinct labels. A final singleton can reuse a partner.
Small pools use typing rather than fabricating three alternatives. Writing uses a blank pad;
indistinguishable prompts are excluded from that skill.

No introduction, model, timed countdown, automatic retry, course change, review or daily
credit is awarded by an exam. Leaving before completion discards the attempt. Completed exams
store category, filter key, mode, completion time, question and correct counts, and missed
symbols separately from study. The result shows this attempt's responses and time, and compares
percentages for the same scope, mode and chosen length. Two All attempts are comparable even
if they needed different numbers of matching boards. Cards displays
the latest score for its scope regardless of mode. Retake shuffles the same pool. Practising
mistakes is a new, ordinary learning activity, never a retroactive change to the exam.

## "I already know hiragana"

Marks every character of the script as known. What was already practised keeps its memory as it is.

## Checked by simulation

The [current paired comparison](LEARNING-COMPARISON.md) reports all twelve profiles, the controlled
experiments behind the changes, the trade-offs and the limits of the model. Older comparisons below
describe previous versions of the plan.

    node tools/simulation/run.ts [folder of the engine] [new characters a day] [person or all] [kanji | hiragana | katakana]

### Families and shorter practice for marked rows

The earlier row-by-row version and the family version ran for 90 days with the same 25-minute
budget, all groups, 10 new characters per day and seeds 1, 2, 3. The family version also makes
all 33 combined sounds per script eligible for scheduled writing. All runs met all 104 sounds,
with no unseen targets. “Known” is simulated sound recall of at least 80% on day 91, **not**
the app's learned count. Answers/day includes ungraded checks and handwriting.

| Alphabet | Profile | Sounds known, separate → families | Answers/day, separate → families | Writable, families |
| --- | --- | ---: | ---: | ---: |
| Hiragana | weak | 34 → 32 | 101 → 116 | 101 |
| Hiragana | medium | 53 → 58 | 66 → 71 | 104 |
| Hiragana | strong | 83 → 76 | 53 → 56 | 104 |
| Hiragana | poor-hand | 41 → 35 | 81 → 95 | 78 |
| Katakana | weak | 29 → 14 | 118 → 125 | 103 |
| Katakana | medium | 53 → 57 | 74 → 80 | 104 |
| Katakana | strong | 73 → 66 | 57 → 61 | 104 |
| Katakana | poor-hand | 33 → 31 | 88 → 100 | 87 |

Shorter first practice for a marked row does not imply fewer questions over 90 days. More
sounds now receive scheduled handwriting, and sound recall fell in six of eight comparisons.
In a separate trial on weak katakana, going straight to scheduled dictation instead of another
guided trace for marked forms gave 19 known and 125 answers/day, still below the previous 29.
That alternative is not enabled: neither the introductory drawings nor error correction were
removed. The simulation models writing and sound recall separately and cannot establish how
much handwriting transfers to reading for a real learner.

### Rows, handwriting and four-way choices

The same 90 days, 25 minutes a day, 10 new characters a day and seeds 1, 2, 3 were run before
and after this change. Each script was studied separately (N5 to N3, or all three kana groups).
For example: `node tools/simulation/run.ts . 10 all hiragana`. Known means at least an 80% chance
of recalling the meaning or sound on day 91 in the simulated human memory, not an FSRS grade.
Answers/day counts actual work, including both drawings, choices, retries and one answer per board;
the app's graded counter deliberately excludes the introduction. No run asked about an unseen target.

| Script | Person | Known before → after | Answers/day before → after |
| --- | --- | ---: | ---: |
| Kanji | weak | 77 → 58 | 148 → 141 |
| Kanji | medium | 156 → 129 | 146 → 142 |
| Kanji | strong | 227 → 219 | 146 → 146 |
| Kanji | poor-hand | 70 → 111 | 120 → 138 |
| Hiragana | weak | 39 → 34 | 98 → 101 |
| Hiragana | medium | 56 → 53 | 62 → 66 |
| Hiragana | strong | 84 → 83 | 49 → 53 |
| Hiragana | poor-hand | 47 → 41 | 82 → 81 |
| Katakana | weak | 30 → 29 | 119 → 118 |
| Katakana | medium | 35 → 53 | 72 → 74 |
| Katakana | strong | 69 → 73 | 54 → 57 |
| Katakana | poor-hand | 38 → 33 | 90 → 88 |

Two drawings at 14 seconds each, a 5-second choice and 3 seconds per pair add about 3 minutes
to an introduction of five signs, before any misses. In this earlier comparison the normal block was not shortened. This
can crowd out reviews or new material within a fixed daily budget. An alternative worth testing
is omitting a redundant trace from that block, not giving FSRS credit for copying. These numbers
compare the changes together; they neither isolate the effect of writing nor predict human outcomes.

### Earlier comparison: the original learning plan

Someone studies 90 days, at most 25 minutes a day, with N5 to N3 and 10 new characters a day. The table is the average of 3 seeds.
"Known" means at least 80% likely to be remembered a day after the last session. "Before" is the engine without this plan
(commit 352c677).

| Person | | Characters met | known | can write | Words known | Answers a day | Due at the end of days 26-30, 56-60, 86-90 | Asked before shown |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Weak | before | 133 | 17 | 56 | 78 | 206 | 66, 65, 68 | 667 |
| | original plan | 103 | 77 | 75 | 215 | 148 | 8, 10, 9 | 0 |
| Medium | before | 256 | 75 | 153 | 256 | 208 | 52, 65, 79 | 1254 |
| | original plan | 178 | 156 | 150 | 415 | 146 | 5, 6, 7 | 0 |
| Strong | before | 332 | 153 | 262 | 421 | 206 | 57, 73, 76 | 1612 |
| | original plan | 241 | 227 | 226 | 585 | 146 | 5, 7, 6 | 0 |
| Medium, writing very hard | before | 190 | 60 | 11 | 197 | 194 | 63, 80, 80 | 990 |
| | original plan | 110 | 70 | 24 | 263 | 120 | 8, 9, 11 | 0 |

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
