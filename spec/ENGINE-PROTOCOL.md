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
| `home` | | what is due, the next character, today, the activity squares, and `kanaToConfirm`: while kana are studied and some are unseen, `{ script, buttonLabel, title, question, confirmLabel }` for the button that marks the alphabet as known; otherwise null |
| `kana.mark-known` | `script`: `hiragana` or `katakana` | home. Every character of the script counts as known; what was practised keeps its memory. Ask with the texts of `kanaToConfirm` first |

`open` must come first. After it, the engine may report a `save-general` change: a first start, or
data from an earlier version brought up to date.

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
| `drawing.restart` | | `{ nextStrokeIndex }` |

Strokes are judged by order, direction and shape against KanjiVG stroke data, never by pixels.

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
| `statistics` | `metric` (`time`, `answers`, `learned`), `range` (`week`, `month`, `year`) | statistics |
| `settings` | | `{ values, sections }`: the values and how to show each setting. Each section has a `scope`: `application` (shown in the app's settings) or `learning` (shown with the exercises). The `voice` control's `choices` are the recorded voices (`female`, `male`); a value names the voice's files in the speech pack, `akarui-speech-<value>.caf` and `akarui-speech-<value>-index.json`, and the app lists the device's Japanese voices after them |
| `settings.change` | `group`, `key`, `value` | `{ values }` |
| `profiles` | | `{ activeProfileId, profiles }`: the session types; Start Learning uses the active one |
| `profile.activate` | `id` | as `profiles` |
| `profile.get` | `id` | `{ profile, isBuiltIn, categories, skills, choices }`: one session type, with the names of its skills, the names and descriptions of its categories, and the labelled choices for `difficulty`, `source`, `order` and an exercise's `frequency` |
| `profile.save` | `profile`: a whole session type that exists | `{ profile }`. Values no session could follow are refused with `invalid-request`; only kanji are kept in `customSymbols` |
| `profile.copy` | `id` | as `profiles`, and `profile`: a copy named "… copy", which becomes the active one |
| `profile.delete` | `id` (not a built-in one) | as `profiles` |
| `exercises` | | every exercise: `id`, `name`, `category`, `categoryName`, `description`, `trains`, `answerMode`, `needsAudio`, `suitsScript` (used for the script studied), `canBeHeard` (needs no sound, or the device can speak), `isCore` (part of the learning plan for the script studied; the others are extra), `isAvailable` (both), and `preference` (`like`, `dislike` or `neutral`) |
| `decks` | `search` (optional) | the page Lessons, whose lessons are called decks here and in saved progress. Without a search: `levels` (JLPT N5 to N1, then Advanced, each with `decks`, the lessons in the order of the learning plan) and `custom` (the learner's own); with one: `results`, best first, each with `matches` (the kanji whose meaning matched). A searched word matches the start of a word, or another form of it, as in `browse`. A deck: `id`, `name`, `description`, `isCustom`, `levelName`, `count`, `learnedCount`, `learningCount`, `studyCount` (in My list), `isNext` (the next new kanji of the plan is in it), `preview`. The lessons of the plan come from content/decks.json (`npm run decks`) |
| `deck` | `id` | a deck, and `kanji`: each `symbol`, `meaning`, `kunReading`, `onReading` `state` (`new`, `learning`, or `learned` as Strong in Cards), and its stars `starCount` of `mostStars`; `words`, common words that use them, as on a card; and `starsExplanation`, one line that says what the stars of a kanji stand for |
| `deck.study` | `id`, `add` (false to take out) | as `deck`; adds the kanji to My list once each, or takes them out. Unseen kanji of My list are the next new ones in ordinary sessions, whatever their level. Progress is not touched |
| `deck.create` | `name`, `description` (optional), `symbols` (optional) | as `deck`; only known kanji are kept, each once |
| `deck.save` | `id`, and any of `name`, `description`, `symbols` | as `deck`; built-in decks are refused |
| `deck.delete` | `id` | null; built-in decks are refused |
| `exercise.prefer` | `id`, `preference` (`like`, `dislike` or `neutral`) | as `exercises` |
| `exercises.preferences` | `dislikedHandling` (`less` or `exclude`, optional), `favorsLiked` (optional) | `values`: all settings. Likes and dislikes live in `values.exercises` and are backed up with the settings. Liked exercises come up more often in automatic sessions when `favorsLiked`; disliked ones less often, or never when `exclude`, unless the session type always includes them. Extra exercises come up automatically only when liked. Switched-off exercises never do. |
| `text.to-kana` | `text`, `isFinished` | `{ kana, reading }`: romaji typed so far as kana |
| `reading.profile` | | `{ characters, studyScript, studyLevels, strongStrength }`: every character the learner has met, each `symbol`, `strength` (0 to 1) and `isStrong` (as Strong in Cards). Read only; used by readers to choose a text from the app's reading pack, which the engine does not hold |

### The learner's data

| Command | Arguments | Result |
| --- | --- | --- |
| `backup.export` | | `{ fileName, text, characterCount }` |
| `backup.inspect` | `text` | what the backup holds, and the question to ask before restoring |
| `backup.import` | `text` | home; reports `replace-everything` |
| `progress.erase` | | home; reports `replace-everything` |
| `sync.merge` | `texts`: the other devices' sync files | `{ hasChanges, deviceFileText, … }`; write `deviceFileText` as this device's file |
