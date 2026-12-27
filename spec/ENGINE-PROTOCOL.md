# The Akarui engine protocol

Load `engine-dist/akarui-engine.js` into a JavaScript engine. It defines one global:

```js
const engine = AkaruiEngine.create({
  readContent(fileName) { /* the text of public/content/<fileName> */ },
  readReviews() { /* every saved review as a JSON array, oldest first */ },
});
const responseJson = engine.handle(requestJson);
```

Both host functions are called synchronously. `AkaruiEngine.protocolVersion` is `2`.

## Requests and responses

A request is a JSON object with `command`, `now` (milliseconds since 1970; the engine never reads the
clock) and the command's arguments.

```json
{ "ok": true,  "result": { }, "changes": [ ] }
{ "ok": false, "error": { "code": "invalid-request", "message": "…" }, "changes": [] }
```

Error codes: `unknown-command`, `invalid-request`, `not-open`, `no-session`, `invalid-backup`,
`internal`.

Apply `changes` in order, in one transaction, before showing the result:

| Change | Do |
| --- | --- |
| `save-character` `{ progress }` | insert or replace the row of `progress.symbol` |
| `delete-character` `{ symbol }` | delete that row |
| `save-word` `{ progress }` | insert or replace the row of `progress.text` |
| `delete-word` `{ text }` | delete that row |
| `save-general` `{ general }` | replace the general row |
| `add-reviews` `{ reviews }` | append the reviews |
| `replace-everything` `{ file }` | delete everything, then save `file.general`, `file.reviews`, `file.characters`, `file.words` |

## Commands

The types of every result are in `engine/interface/presentation.ts`, `engine/interface/commands/` and the native
protocol models (`Akarui.Shared/Protocol`, `protocol/*.kt`, `Sources/Protocol`).

### Opening and home

| Command | Arguments | Result |
| --- | --- | --- |
| `engine.describe` | | `{ protocolVersion, dataVersion }` |
| `open` | `characters`, `words`, `general` (saved rows, or nothing), `hasAudio` | home |
| `audio.set` | `hasAudio` | nothing |
| `home` | | what is due, the next character, today, the activity squares, and `kanaToConfirm`: while kana are studied and not all are learned, `{ script, buttonLabel, title, question, confirmLabel }` for the button that marks the alphabet as known; otherwise null |
| `kana.mark-known` | `script`: `hiragana` or `katakana` | home. Every character of the script counts as known; what was practised keeps its memory. Ask with the texts of `kanaToConfirm` first |

`open` must come first. It may report `save-general` on a first start, an upgrade or a course
transition. Only if `general` is absent or null and characters, words and saved reviews are empty
does the engine start the beginner course. An existing plan without `study.followsKanaCourse`
is manual. This optional boolean is persisted in settings, not exposed as a writable control.

All home results include `automaticRoute`: either null or `{ description }` for the
automatic Hiragana → Katakana → Kanji course. The only confirmation action is
`kanaToConfirm`. Confirming the active alphabet through `kana.mark-known` also advances
the saved study script, including on a manual plan. Learn shows the course, not a script
selector. Explicit `settings.change` of the study script still selects a manual plan without
granting credit. The engine does not infer a study choice from a library request.

When all signs of the current enabled rows have a learning date, the course advances to the
next incomplete script or to kanji. A session keeps its script through the last answer. Refresh
cached settings and home after a summary or close, marking known, sync or import. A change to
`study.kanaGroups` can also move the course forward; use the returned settings.

Home also returns `lessonName`, `lessonPreview`, `lessonProgress` (0–1), `sessionText`,
`goalText`, `goalProgress` (0–1), `streakText` and `quickPractice` (four distinct ordered pins).
Use `hasStarted` for Start/Continue and keep library selections independent of this object.

### Card Deck widget

After `open`, send `widget.snapshot` with no arguments. It returns
`{version: 1, sources: [{id, name, symbols: string[], words?: true}], wordCards?}`, always with `changes: []`.
The result is a **replacement**, not a patch. Refresh it after committed changes to the
learner, including import, sync and erase. It contains no review logs, notes, lesson
descriptions, memory records or widget positions. The command does not open a session
or advance a running one. Personal word answers may require loading the levels of their kanji.

Sources in display order:

| Stable ID | Membership |
| --- | --- |
| `lesson:<deck id>` | Each entry in My Lessons, in saved order. The label includes the script to distinguish similar titles. Renaming does not change the ID. |
| `difficult` | Exactly `repeats.practiceSymbols`, including marks, frequent misses and confused pairs. |
| `difficult-words` | Flagged and frequently missed vocabulary; `words: true`. |
| `saved-characters` | Bookmarked characters, independent of My List. |
| `saved-words` | Bookmarked vocabulary; `words: true`. |
| `my-list` | The kanji collected in My List. |
| `confused` | Distinct symbols from `repeats.confused`, in pair order. |
| `recent` | At most 20 characters by newest `learnedAt`. Merely seeing an introduction does not qualify. |

Append the sources from the bundled `public/content/widget-cards.json`, generated by
`npm run decks`. It has the same version and source shape plus
`cards: { [symbol]: { reading: string, meaning: string } }`. It includes `hiragana`,
`katakana`, `jlpt:5` through `jlpt:1`, `jlpt:0` (Advanced) and each built-in kana family
using its Lessons ID. Use this table only for character sources. For `words: true`, each element
of `symbols` is a whole spelling; look it up exclusively in the snapshot's
`wordCards: { [spelling]: {reading, meaning} }`, which contains only the union of the two word
lists. Kana use the course
romaji. Kanji use a dictionary pronunciation and the first meaning, independent of personal
reading preferences. Omit empty fields; do not supply guessed readings or translations.

Each array element is one card, including `きゃ` and `キャ`. Bind a widget to the source ID,
never the label or list index. An empty array is a valid empty deck. A missing ID after a
successful refresh means that the source is gone; neither case selects a different deck.
Each widget owns its cursor and answer visibility locally. Browsing, revealing and automatic
advances do not call the training or grading commands.

### Flags and bookmarks

`MarkState` is `{id, difficult, saved}`. Use the ID unchanged; never speak it to the learner or
infer a target from a prompt, a chosen option, or a word's first kanji. An introduction, question
or feedback can carry a single `mark`. Boards instead carry `markedTargets: [{text, mark}]` only on
feedback. Exams return neither field before checking. Omit controls if there is no identified target.
The `character` detail, its individual `words` and the `repeats` character entries also carry marks.

| Command | Arguments | Result |
| --- | --- | --- |
| `marks.get` | `id` or `kind: "character" / "word", text, reading?` | `{mark?}`; Reading supplies the dictionary lemma and its reading, not an inflection. A mismatch returns no target. |
| `marks.set` | `id, field: "difficult" / "saved", value: boolean` | Updated MarkState; an idempotent request writes nothing. A real edit emits only `save-general`. |
| `marks.rollback` | none | `{rolledBack}`. Host only: immediately after the local transaction fails, before any other command. No changes emitted; does not reset the question, judgment or drawing. |
| `word.detail` | `id` | Word presentation with `mark`. |
| `collections` | `kind` as above, `filter: all / saved / difficult / marked / missed`, optional `search, offset, limit` | `{entries: [{text, reading, meaning, mark, missText}], total, emptyText, quickId?}`. Default 60, maximum 200 per page. |

Send `session.start` with the returned `quickId` and the same `search` for collection practice.
Membership is resolved anew, without pagination. `marked` and `missed` select only manual or
automatic difficulty respectively. They can be practised separately without occupying a slot.
If the collection is now empty, the summary has `isEmpty: true` and `emptyText`. The browser does
not replace the scope of `browse` or exams.

### Practice, assessment and reporting

| Command | Arguments | Result |
| --- | --- | --- |
| `quick.list` | | `{pinned, choices, defaults}`; the current four, full library and four original slots. Each entry is `{id, name, available}` |
| `quick.save` | four ordered `ids: string[]`, or `reset: true` | same as `quick.list`; rejects duplicate or unknown IDs. Refresh home. |
| `reading.suggest` | `studied: string[]`, at most 60 unopened `excerpts: string[]` in difficulty order, matching `kanjiShares: number[]` (0…1) | `{index, matches}`: zero-based candidate index, or −1 when none qualifies; literal matches with the session. No changes. |
| `reading.practice` | `words: string[]` from one selected text | `{words}`: eligible spellings, in order, in one script. No changes. |
| `exam.options` | current `browse` arguments: `script, level, filter, search` | `{category, count, modes: [{value,label,count}], mode, questionCount}`. Show only these modes. |

Additional **mutually exclusive** `session.start` arguments, all returning ordinary steps:

- `quickId`: `characters`, `words`, `handwriting`, `listening`, `saved-characters`, `saved-words`,
  `difficult-characters`, `difficult-words` or a named exercise. Legacy `difficult` resolves
  to `difficult-characters` before the four slots are filled and deduplicated.
  Do not show a setup form. No `timeLimitSeconds`, even on Word Sprint; a missing limit never auto-submits.
- `words: string[]`: selected words from Reading or a summary. A word introduction can include
  `word.kanji: [{symbol,meaning}]`. A word question specifies `wordSkill`: `meaning`, `reading`,
  `listening` or `writing`. The latter two memories are optional on older saved word rows.
- `compare: [symbol, symbol]`: a short drill within one script. The `repeats` result adds
  `confused: [{symbols, count, labels, sounds}]` and `practiceSymbols` across all three groups.
- `exam: {script, level, filter, search, mode, questionCount}`: the displayed scope, with mode
  `mixed` (default), `recognition`, `reading`, `writing`, `listening` or `matching`.
  Zero means All, otherwise use a whole number from 1 to 10,000. A board counts as one question.
  Questions carry `isExam: true`. Show no help, preview, correction opportunity or guided drawing.
  For matching, lock each pair once and send `{mistakenIds, mistakenAnswers}`, where the latter
  maps each wrong left ID to the right **label actually chosen**. A wrong board fails as a whole.
- `retake: true` or `examMistakes: true`: a shuffled exam from the last completed plan or a learning
  session restricted to its errors. These actions are for the result screen in the same engine instance.

Summary additions: `isQuick`, `accuracyText`, `durationText`, `readableWordCount` (newly readable),
`missedWords` and `exam` (null outside an exam). Exam results contain the history fields below plus
`skills: [{name,scoreText}]` and `mistakes: [{symbol,answer,correct}]`. Open the symbol with
`character`. Closing an unfinished exam does not append a score. Refresh Cards and Progress after
completion even though no memory or daily counter changed.

- `browse.lastExamText` is empty or the last percentage for this scope. `statistics.examHistory`
  returns newest first: `{date,category,mode,questionCount,rightCount,scoreText,changeText}`.
  The change is in percentage points for identical scope, mode and chosen length; empty if
  not comparable. New All history entries set optional `coversAll: true` so different board
  counts still compare. Older history without this flag retains the actual-length comparison. `statistics` also adds `knownWordCount`, `streakText` and `skills[].quickId`
  (empty if unavailable). `reading.profile.knownWords` describes recall, not spelling coverage.
- Both lesson summaries and details add `state` (`new/learning/next/complete/review`), `dueCount`,
  `actionLabel` and `difficultSymbols`. Do not disable unrelated or future lessons.
- Earlier pin arrays and old clients' saves are supported. Keep the first four known IDs,
  then fill unused slots from Characters, Words, Handwriting and Listening in that order,
  skipping duplicates. Availability does not affect slot order. Reading does not rewrite
  saved preferences. Edit a draft using `defaults` for Restore Defaults; save only on Done.
- Optional general fields: `practicePins`, `examPreferences`, `exams`, `confusedAt`. No destructive
  migration. Sync unions exam IDs and takes the latest pair timestamps; preferences stay local.
  No exam response text, ink or recording is written to the review log.

### Sessions

| Command | Arguments | Result |
| --- | --- | --- |
| `session.start` | `symbols` (optional: only these), `seed` (optional), `profileId` (optional: another session type than the active one), `level` (optional: 5 to 1, or 0, only the kanji of that level, new and known, in the session type's mix), `category` or `exerciseId` (optional: only that kind of exercise, or only that exercise, even if it is switched off) | a step |
| `session.continue` | `wasRight` (optional, after an answer with `canBeOverruled`: the typed answer was right after all) | the next step, after a card or after an answer. The engine rates the answer. A card counts as shown only now, or with `session.mark-known`; closing the session on it leaves it new |
| `session.mark-known` | | the next step, the character or word on the card counted as known |
| `session.answer` | `answer`, `hasGivenUp`, `milliseconds` | feedback |
| `session.close` | | `{ kind: "summary" }` or `{ kind: "closed" }` |

A `card` to learn from (an introduction, or `character`) may have a `picture` `{ hint, shapes, strokes }`, otherwise null. All paths are
in the 109-unit box: draw each shape `{ path, isFilled }` in order, outlined in the accent colour and filled with the soft accent if
`isFilled`, then the strokes of the kanji in ink. Show `hint` under it.
It may also have a `breakdown` `{ parts, explanation }`, otherwise null: the simpler parts `{ symbol, name }` the kanji is made of, in order,
and a line that joins them. `name` and `explanation` may be empty.

A step's `kind` is `introduction` (the `card` of a new character), `word-introduction` (`word`: a new word with its
reading, meaning and an example), `question` or `summary`.

For kana the card's `kana` is `{ romaji }`, not a translation into the other alphabet.
Show that label once, even if it is also in `meaning`. The old `counterpart` and
`counterpartLabel` fields are gone. Examples in the other alphabet are omitted. Audio-only
fields (`speech`, `speakNow`, `mainSound`) are pronunciation hints for the synthesizer, not
visible spellings: even hiragana particles may be pronounced using katakana.

A `question` step may have `introductionCheck`. Use the existing views, answer, feedback and
continue commands. Consecutive questions can be drawings of the **same** symbol: start a fresh pad
for each. The stages are `guided` (trace), `independent` (write from memory), `single` (a choice)
and `mix` (matching). The first three repeat for each new card. A wrong choice returns to the card
and its choice. The board follows the last card if there are at least two distinct pairs.

Render `progress.label` and `progress.share` from both the step and feedback. The numerator
`answeredCount` includes confirmed cards and completed ungraded checks. Feedback includes the
current answer; Continue does not count it twice. The denominator `totalCount` includes planned
introductions and can adjust for skips and retries. These UI counts are not graded statistics.
A confirmation still saves the character as introduced. The checks do not change memories,
review history or answer statistics.

Use `speakNow` as the sole automatic pronunciation request. With autoplay enabled only the first
card presentation and successful independent feedback speak during character introductions.
For accepted alternative readings, feedback uses the matched kana in `correctAnswer.reading`,
`correctAnswer.speech` and, if enabled, `speakNow`.

Every `choice` has four distinct options and one solution. This includes the timed exercise with
the legacy id `true-false`; render the supplied options, not fixed Yes/No buttons. Do not derive
an answer from the option id or speak a kana check's solution before the answer. A `pairing`
uses two equal-width columns in the supplied independent orders. Each visual row takes the height
of its taller, wrapped label; both tiles fill the row.

Feedback: `isPassed`; `correctAnswer` `{ text, reading, meaning, speech }` and `explanation` (one line, may be
empty), both shown only after a miss; `canBeOverruled` (show "I was right"); `speakNow` (null when automatic sound is
off); `soundEffect`; `evaluation`; `progress`. After a right answer show only the answer in green and Continue. Questions are told apart by their own
`kind`: `choice`, `selection`, `typing`, `drawing`, `word-drawing`, `stroke-order`, `pairing`, `tiles`, `card-recall`,
`proofreading`, `passage`, `word-sprint`. The shape of each answer is in `Answers` of every app.

A `word-drawing` question has `meaning`, a sentence with a gap as `prompt`, `reading` (shown on request) and
`parts` `[{ text, isDrawn }]`: kanji to draw one by one and kana already in place. Send `drawing.start` with `position`
for each drawn part in turn, and answer `{ drawings, hasSeenReading }`.

### Drawing

| Command | Arguments | Result |
| --- | --- | --- |
| `drawing.start` | `symbol` for free practice, or nothing for the current question; `position` for a kanji of a `word-drawing` question, 0 for the first drawn part | the drawing to show |
| `drawing.stroke` | `points` `[{x, y}]` in the 109-unit KanjiVG box | the verdict on that stroke |
| `drawing.hint` | `freehandStrokeCount` | `{ hintStrokeIndex }` |
| `drawing.check` | `strokes` (free mode: all strokes at the end) | `{ drawing, acceptedStrokes }` |
| `drawing.undo` | | `{ nextStrokeIndex, drawnCount }` for guided mode; remove unsubmitted freehand strokes locally |
| `drawing.restart` | | `{ nextStrokeIndex }` |

Strokes are judged by order, direction and shape against KanjiVG stroke data, never by pixels.
The optional `allowsHints` defaults to true. In `when-finished` mode keep the learner’s strokes
until `drawing.check`; `drawing.stroke` is rejected. Do not show a model or directions on a freehand
pad before checking. Respect `showsGrid` independently. A deliberate Hint may reveal a stroke
during independent practice. Exams set `allowsHints: false`; hide Hint and expect a null
`hintStrokeIndex` from `drawing.hint`.

### Characters, statistics, settings

| Command | Arguments | Result |
| --- | --- | --- |
| `character` | `symbol` | everything about one character. `mastery` `{ starCount, mostStars, description }` holds its stars, null before it was met |
| `character.mark-known`, `character.forget`, `character.toggle-list` | `symbol` | the character |
| `character.repeat-often` | `symbol`, `isRepeated` | the character; `isRepeatedOften` says whether it is marked "Repeat more often" |
| `repeats` | | `{ marked, suggested }`: the marked characters, and those often missed; each `symbol`, `meaning`, `missText`. "Practise these now" is `session.start` with the marked `symbols` |
| `character.note` | `symbol`, `text` | nothing |
| `character.prefer-reading` | `symbol`, `kind` (`on` or `kun`), `reading` | the character |
| `browse` | `script`, `level`, `filter`, `search` | tiles of characters. A search finds a character by itself, a reading, or a whole word of its meaning in any form: "hesitation" finds "hesitate" (English stems, `engine/core/englishStem.ts`) |
| `statistics` | `metric` (`time`, `answers`, `learned`), `range` (`week`, `month`, `year`) | `totals.reviewCount` counts graded questions answered, not individual skill records. Forecast buckets and review labels use local calendar days, including across daylight-saving changes. |
| `settings` | | `{ values, sections }`: the values and how to show each setting. Each section has a `scope`: `application` (shown in the app's settings) or `learning` (shown with the exercises). The `voice` control's `choices` are the recorded voices (`female`, `male`); a value names the voice's files in the speech pack, `akarui-speech-<value>.caf` and `akarui-speech-<value>-index.json`, and the app lists installed Japanese voices. Omit recorded choices when the files are absent, including all mobile builds |
| `settings.change` | `group`, `key`, `value` | `{ values }` |
| `profiles` | | `{ activeProfileId, profiles }`: the session types; Start Learning uses the active one |
| `profile.activate` | `id` | as `profiles` |
| `profile.get` | `id` | `{ profile, recommended, isBuiltIn, categories, skills, choices }`: one session type, its reference mix, the names of its skills, the names and descriptions of its categories, and the labelled choices for `difficulty`, `source`, `order` and an exercise's `frequency` |
| `profile.save` | `profile`: a whole session type that exists | `{ profile }`. Values no session could follow are refused with `invalid-request`; only kanji are kept in `customSymbols` |
| `profile.copy` | `id` | as `profiles`, and `profile`: a copy named "… copy", which becomes the active one |
| `profile.delete` | `id` (not a built-in one) | as `profiles` |
| `exercises` | | every exercise: `id`, `name`, `category`, `categoryName`, `description`, `trains`, `answerMode`, `needsAudio`, `suitsScript` (used for the script studied), `canBeHeard` (needs no sound, or the device can speak), `isCore` (part of the learning plan for the script studied; the others are extra), `isAvailable` (both), and `preference` (`like`, `dislike` or `neutral`) |
| `decks` | `script`, `search` (both optional) | Lessons for one script: `script`, `editor`, `search` and either `levels` (each with its built-in `decks`) and `custom` (the learner's own), or `results` for a search. Kanji search includes `matches` and ranks by name, description and meaning, including word prefixes and related forms. A summary: `id`, `script`, `name`, `description`, `isCustom`, `levelName`, `count`, `learnedCount`, `learningCount`, `studyCount` (in My list), `isNext` and `preview`. |
| `deck` | `id` | a summary with `editor`, `kanji` (each tile's `symbol`, `meaning`, `kunReading`, `onReading`, `state` of `new`, `learning` or `learned`, and `starCount` of `mostStars`), `words` as on a card, and `starsExplanation` |
| `deck.study` | `id`, `add` (false to take out) | as `deck`; adds the kanji to My list once each, or takes them out. Unseen kanji of My list are the next new ones in ordinary sessions, whatever their level. Progress is not touched |
| `deck.create` | `script`, `name`, optional `description` and `symbols` (text) | as `deck`; keeps distinct supported symbols from that script in input order. Omitting `script` means kanji for older clients. |
| `deck.save` | `id` and any of `script`, `name`, `description`, `symbols` (text) | as `deck`; built-in decks and attempts to change a lesson's script are refused |
| `deck.delete` | `id` | null; built-in decks are refused |
| `exercise.prefer` | `id`, `preference` (`like`, `dislike` or `neutral`) | as `exercises` |
| `exercises.preferences` | `dislikedHandling` (`less` or `exclude`, optional), `favorsLiked` (optional) | `values`: all settings. Likes and dislikes live in `values.exercises` and are backed up with the settings. Liked exercises come up more often in automatic sessions when `favorsLiked`; disliked ones less often, or never when `exclude`, unless the session type always includes them. Extra exercises come up automatically only when liked. Switched-off exercises never do. |
| `text.to-kana` | `text`, `isFinished` | `{ kana, reading }`: romaji typed so far as kana |
| `reading.profile` | | `{ characters, knownWords, studyScript, studyLevels, strongStrength }`: every character the learner has met, each `symbol`, `strength` (0 to 1) and `isStrong` (as Strong in Cards). Read only; used by readers to choose a text from the app's reading pack, which the engine does not hold |

### Slider recommendations

Every `settings.sections[].settings[].control` of type `slider` has a numeric `recommended`
in the same units as the saved setting. Format it just like the current value: e.g. `0.9`
is **90%** for retention but **0.9×** for speech. `profile.get.recommended` has `recallShare`
and `categoryShares` keyed by category, in percentage points (50 means 50%). These use the
original preset or, for a custom session type, the balanced mix. Do not normalize them against
edited weights. Always show “Recommended: …” and keep the thumb on the saved value.
Recommendations are presentation fields, not part of `profile.save` or saved progress.

### Lessons for the selected script

`browse` and `decks` accept an optional `script` (`kanji`, `hiragana` or `katakana`), defaulting to
`study.script`. Cards and Lessons share the same browsing choice and pass it explicitly, including
when searching. Changing the study script resets the browsing choice, not the other way around.
The lesson list, search and “Up next” use the requested script. A detail takes its script from the
lesson ID. None of these requests changes settings.

For an unsearched kana `browse`, `kanaRows` accompanies the usual `tiles`. Each row has
`{ name, groupName, symbols }`, for example `{ name: "Kya", groupName: "Combined", symbols:
["きゃ", "きゅ", "きょ"] }`. Use each string as one tile key, not individual code points.
Show each row on a separate line. The engine removes filtered symbols and empty rows, preserving
the original row names and order. An empty result has `kanaRows: []`; kanji and cross-script
text searches omit the field and use a flat grid.

The built-in kanji levels run from JLPT N5 to N1, then Advanced. Their lessons come from
`content/decks.json` (`npm run decks`). A kanji's lesson state follows Strong in Cards.
For hiragana and katakana:

- `decks` (including search), each summary, and `deck` have `isKana: true`. Missing means false.
  The two `levels` are Basic (6, including voiced rows) and Combined (8). These numbers are **picker IDs only**,
  never a JLPT level for `session.start` or a saved kanji preference.
  Search matches kana, row names, groups and romaji. One family has one ID such as `kana-katakana-kya`.
  Older voiced row IDs resolve to the corresponding family in the same alphabet.
- Summaries and details supply `countText` (e.g. “3 kana”) and a preview that never cuts a sound in two.
  `learnedCount` counts sounds with a recorded `learnedAt`, including those marked known; `learningCount`
  counts the rest already introduced. `isNext` marks the family containing the next enabled row.
- The existing `kanji` array holds one tile per **sound**. `meaning` is romaji, the two readings are empty
  and `mostStars` is 2 or 3 depending on the words available. In the detail, `kanaRowLengths`
  splits those tiles into lines, e.g. `[3, 3]` for `["キャ", "キュ", "キョ", "ギャ", "ギュ", "ギョ"]`.
  Do not split a preview or a concatenated string. Only kanji lessons accept `deck.study`.
- Send **all** those tile symbols to `session.start` each time. The engine introduces at most one
  row in the lesson's own script, respecting the remaining daily allowance, and resumes from
  per-character progress. An exhausted allowance still permits reviews. If there is nothing
  to review, show the returned empty summary's title and explanation. Do not estimate question
  counts from the lesson size: voiced rows have shorter plans and retries may extend them.

### Custom lessons

The library (including search) and lesson detail supply `editor: { label, placeholder, hint }`
for the symbols field. Use the library's `script` for creation and the detail's `script` when
editing. Populate the editor by joining the detail's `kanji[].symbol` strings. Send the edited
text, not an array. Spaces, punctuation, unsupported characters, other scripts and repeats are
ignored. A name is required (1–40 characters); the description (up to 120 characters) and list
can be empty. Omitted fields on save are unchanged. An empty lesson can be edited, not started.

For example, `deck.create` with `{ "script": "hiragana", "name": "Morning", "symbols": "きゃ き 日 キャ きゃ" }`
returns two tiles in order: `きゃ`, `き`. The kana preview fits at most three glyphs without
cutting a pair in half. A new line in the detail starts when the chart row changes. Send
`session.start` the array `["きゃ", "き"]` as `symbols`: the first unseen sound chooses the
row; new sounds from that row follow the entered order within the daily allowance. The other
alphabet never supplies cards or answer choices, even if already learned.

Custom lessons appear only under their own script, including search by name, description and
symbols or romaji. They do not add to level totals or change the automatic plan. Removing a
sound or a whole lesson never removes progress. Version 4 backups and sync keep the script
alongside each lesson's compact `symbols` text in `general.decks`. Missing `script` means
kanji, regardless of the device's current study script. Invalid or mixed-script saved lessons
are rejected before replacing progress.

### The learner's data

| Command | Arguments | Result |
| --- | --- | --- |
| `backup.export` | | `{ fileName, text, characterCount }` |
| `backup.inspect` | `text` | what the backup holds, and the question to ask before restoring |
| `backup.import` | `text` | home; reports `replace-everything` |
| `progress.erase` | | home; reports `replace-everything` |
| `sync.merge` | `texts`: the other devices' sync files | `{ hasChanges, deviceFileText, … }`; write `deviceFileText` as this device's file |

Inspection and restore validate the same file contents. An invalid backup returns `invalid-backup`
without interrupting the current session or replacing progress. Sync skips invalid files and reports
their number in `unreadableFileCount`. A file with no new progress does not trigger a replacement.

The optional version 4 `general.wordRepeatMarks` and `general.savedMarks` use the same
`{isMarked, changedAt}` records as `general.repeatMarks`. The first is keyed by canonical word
text; the second by typed ID (`word:<text>` or `character:<symbol>`). Character difficulty continues
to use `repeatMarks` keyed by symbol. Merge each field and key separately: newest time wins,
removal wins an exact tie, and false entries survive future exports. An absent field in an older
file is not a deletion. Multiple edits of a key within one millisecond advance its clock.

Version 4 files may include `general.deckChangedAt` and `general.profileChangedAt` (milliseconds by
ID). An ID with a timestamp but no corresponding entry records a deletion. The latest edit wins;
deletion wins a tie. My list uses `general.listChanges` per character: a null position means removal,
and an optional `orderedAt` records a reorder without re-adding a removed character. Older files
without these fields contribute entries but cannot undo a newer edit. Settings, built-in session
preferences and the active session selection are local to each device during sync.
