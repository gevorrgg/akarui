# The Akarui engine protocol

Load `engine-dist/akarui-engine.js` into a JavaScript engine. It defines one global:

```js
const engine = AkaruiEngine.create({
  readContent(fileName) { /* the text of public/content/<fileName> */ },
  readReviews() { /* every saved review as a JSON array, oldest first */ },
});
const responseJson = engine.handle(requestJson);
```

Both host functions are called synchronously. `AkaruiEngine.protocolVersion` is `1`.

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
| `save-general` `{ general }` | replace the general row |
| `add-reviews` `{ reviews }` | append the reviews |
| `replace-everything` `{ file }` | delete everything, then save `file.general`, `file.reviews`, `file.characters` |

## Commands

The types of every result are in `src/engine/presentation.ts`, `src/engine/commands/` and the native
protocol models (`Akarui.Shared/Protocol`, `protocol/*.kt`, `Sources/Protocol`).

### Opening and home

| Command | Arguments | Result |
| --- | --- | --- |
| `engine.describe` | | `{ protocolVersion, dataVersion }` |
| `open` | `characters`, `general` (saved rows, or nothing), `hasAudio` | home |
| `audio.set` | `hasAudio` | nothing |
| `home` | | what is due, the next character, today, the activity squares |

`open` must come first. After it, the engine may report a `save-general` change: a first start, or
data from an earlier version brought up to date.

### Sessions

| Command | Arguments | Result |
| --- | --- | --- |
| `session.start` | `symbols` (optional: only these), `seed` (optional) | a step |
| `session.continue` | | the step after an introduction |
| `session.mark-known` | | the step after an introduction, the character counted as known |
| `session.answer` | `answer`, `hasGivenUp`, `milliseconds` | feedback, with the suggested rating |
| `session.rate` | `rating`: `again`, `hard`, `good` or `easy` | the next step |
| `session.close` | | `{ kind: "summary" }` or `{ kind: "closed" }` |

A step's `kind` is `introduction`, `question` or `summary`. Questions are told apart by their own
`kind`: `choice`, `selection`, `typing`, `drawing`, `stroke-order`, `pairing`, `tiles`, `card-recall`,
`proofreading`, `passage`, `word-sprint`. The shape of each answer is in `Answers` of every app.

### Drawing

| Command | Arguments | Result |
| --- | --- | --- |
| `drawing.start` | `symbol` for free practice, or nothing for the current question | the drawing to show |
| `drawing.stroke` | `points` `[{x, y}]` in the 109-unit KanjiVG box | the verdict on that stroke |
| `drawing.hint` | `freehandStrokeCount` | `{ hintStrokeIndex }` |
| `drawing.check` | `strokes` (free mode: all strokes at the end) | `{ drawing, acceptedStrokes }` |
| `drawing.restart` | | `{ nextStrokeIndex }` |

Strokes are judged by order, direction and shape against KanjiVG stroke data, never by pixels.

### Characters, statistics, settings

| Command | Arguments | Result |
| --- | --- | --- |
| `character` | `symbol` | everything about one character |
| `character.mark-known`, `character.forget`, `character.toggle-list` | `symbol` | the character |
| `character.note` | `symbol`, `text` | nothing |
| `character.prefer-reading` | `symbol`, `kind` (`on` or `kun`), `reading` | the character |
| `browse` | `script`, `level`, `filter`, `search` | tiles of characters |
| `statistics` | `metric` (`time`, `answers`, `learned`), `range` (`week`, `month`, `year`) | statistics |
| `settings` | | `{ values, sections }`: the values and how to show each setting |
| `settings.change` | `group`, `key`, `value` | `{ values }` |
| `profiles`, `profile.activate` `{id}`, `profile.get` `{id}`, `profile.save` `{profile}`, `profile.delete` `{id}` | | session types |
| `exercises` | | every exercise, and whether it can be used now |
| `text.to-kana` | `text`, `isFinished` | `{ kana, reading }`: romaji typed so far as kana |

### The learner's data

| Command | Arguments | Result |
| --- | --- | --- |
| `backup.export` | | `{ fileName, text, characterCount }` |
| `backup.inspect` | `text` | what the backup holds, and the question to ask before restoring |
| `backup.import` | `text` | home; reports `replace-everything` |
| `progress.erase` | | home; reports `replace-everything` |
| `sync.merge` | `texts`: the other devices' sync files | `{ hasChanges, deviceFileText, … }`; write `deviceFileText` as this device's file |
