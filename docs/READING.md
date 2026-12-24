# The reading library

A library of real Japanese texts for the Reading page and Quick Reading, available offline. It is
built ahead of time by `tools/reading/` into one SQLite file, the reading pack, which the Mac app
bundles and opens read-only. Nothing is tokenized, generated or downloaded while the app runs.

```
 Aozora Bunko catalogue + text archives          content-sources/reading/<collection>/
  (npm run reading:acquire → tools/.cache/reading)        (AKARUI's own texts, future collections)
                     │                                                │
                     └──────────── source adapters (tools/reading/sources) ──┘
                                     decode, clean, normalise, provenance
                                                │
                     validation · duplicates · kuromoji/IPADIC + JMdict analysis ·
                     furigana · kanji and word indexes · difficulty · categories
                                                │   npm run reading
                         content-packs/reading/akarui-reading.sqlite  (+ manifest, build report)
                                                │   bundled in Akarui-macOS
                     ReadingLibrary (actor, SQLite read-only) ── Reading page, reader, Quick Reading
                     engine `reading.profile` ── what the learner knows (the same strengths as Cards)
                     reading-history.sqlite ── what the learner has read (beside progress.sqlite)
```

## Building it

    npm run reading:acquire   once: the Aozora Bunko catalogue and ~3,900 text archives (about 100 MB)
    npm run reading           the pack, from the cache and content-sources/reading (about 3 minutes)

`npm run reading` also downloads JMdict into `tools/.cache` if `npm run data` has not. It needs the
study content in `public/content` (kanji levels and AKARUI's words), which is in the repository. The
pack (about 96 MB) is a build output, like the engine bundle, and is not kept in git; the manifest and
the build report beside it are.

Every build writes:

- `content-packs/reading/akarui-reading.sqlite`, the pack, moved into place only when complete;
- `content-packs/reading/manifest.json`, every text's uid and content hash. The next build compares
  against it and reports texts added, changed and removed;
- `content-packs/reading/build-report.json`, the real counts: texts by source, level and category,
  authors, furigana by origin, and every reason a text was left out;
- `tools/.cache/reading/left-out.json`, every text left out, with its reason.

## Sources and licences

Only content that may be redistributed inside a paid app on the App Store and Google Play is used.

| Source | Imported | Licence and rule |
| --- | --- | --- |
| Aozora Bunko (青空文庫), aozora.gr.jp | 3,111 texts, 269 authors | Public domain. Every contributor (author, translator, editor) must be marked out of copyright by Aozora Bunko and must have died in or before 1945: out of copyright in Japan, under life + 70 years, and not restored in the United States by the URAA. Modern orthography (新字新仮名) only. Aozora Bunko permits free use of out-of-copyright files, commercial use included ([収録ファイルの取り扱い規準](https://www.aozora.gr.jp/guide/kijyunn.html)); each text keeps its base edition, input and proofreading credits, and its source page |
| AKARUI originals, `content-sources/reading/akarui-originals` | 90 texts | Written for AKARUI in December 2026 (beginner to N3), drafted with Claude, an AI model; to be reviewed by a native speaker before release |

Considered and not imported (the licences of these were not re-checked online in this pass; check
them again before importing any):

| Source | Why not |
| --- | --- |
| Aozora Bunko works with a contributor who died after 1945 | 9,489 works. Many are free in Japan (life + 50 until 2018) but not under life + 70 or in the United States. A pack for Japan only could take those who died by 1967 |
| Aozora Bunko works in old orthography (旧字旧仮名, 新字旧仮名) | 3,862 works. Old kana spelling is a poor first read for learners, and changing the spelling would be an adaptation of our own |
| Aozora Bunko works still in copyright, published with the author's permission | 488 works. The permission covers Aozora Bunko, not redistribution by AKARUI |
| Works longer than 30,000 characters | 264 works: kept for a pack of long works read chapter by chapter, to keep this pack's size reasonable |
| Japanese Wikipedia, Wikinews | CC BY-SA and CC BY allow this use with attribution (and share-alike for Wikipedia, as JMdict already is). Not imported in this pass: they need dump processing and cleaning of encyclopedic markup. The best next source for science, technology and society articles |
| Tatoeba | Single sentences (CC BY 2.0 FR), already used for example sentences; joining them would be assembling texts, not reading real ones |
| NHK News Web Easy, commercial graded readers, learning sites | Copyrighted; their terms do not allow redistribution |
| NPO 多言語多読 free graded readers | Published under a non-commercial licence, which rules out a paid app |

## Japanese analysis

`tools/reading/pipeline/analyzer.ts`, with kuromoji 0.1.2 (Apache-2.0) and its IPADIC dictionary, run
only while building. kuromoji was chosen over Sudachi and MeCab with UniDic because it runs in Node
like the rest of `tools/`, needs no native build or Python, and is fast (about 500,000 characters a
second); its accuracy on modern prose is good, and its known weaknesses are handled as below.
JMdict (EDRDG, CC BY-SA 4.0, the dictionary AKARUI's words already come from) is used beside it.

For every text: paragraphs (one per line of the source, headings marked), sentences (at 。！？ and the
closing brackets after them, a quotation followed by と staying one sentence), and every word with its
dictionary form, reading, part of speech and written form. Kanji are counted per text.

### Furigana

The original text is never changed; readings are stored apart from it. In order of trust:

1. **Source**: the base edition's own ruby (Aozora's 《》), exactly as given (329,121 readings).
2. **Dictionary**: IPADIC's reading of the word in context, confirmed by JMdict for that written form
   or for the word's dictionary form (3,839,641).
3. **Analyzer**: IPADIC's reading where JMdict has no entry to confirm it (83,586).

Readings are split over the word so that okurigana stay bare (取[と]り扱[あつか]い); where the kana
could sit in more than one place, one reading covers the whole word. Numbers and counters, which
IPADIC splits and reads without sound changes (三百 さんひゃく, 一冊 いちさつ), are read as one
compound from JMdict (さんびゃく, いっさつ) or joined only where no sound change can occur. A prefix
and the noun after it, which IPADIC also splits (小 しょう + 狐), are one word with JMdict's reading
when JMdict has the whole (小狐 こぎつね, 小舟 こぶね, 大雨 おおあめ); names and unknown words are
not joined. Approximate numbers (二、三日, two or three days) take the short readings used in them and
count the days (にさんにち, never the date みっか); where the reading is in doubt (八 はち or はっ, 九
く or きゅう) they get none. A one-kana reading IPADIC gives a kanji it takes for a suffix after a
number (三日雨: 雨 read う) is kept only when JMdict has it. When a
reading cannot be confirmed (personal names, unknown words, number compounds JMdict does not have and
whose sound may change) the word gets no furigana: 289,526 kanji were left without one rather than
given a guess.

Each written form of a word with its furigana is stored once (`forms`, 148,801 of them), and a text's
words point to their forms: readings are not repeated for every occurrence.

## The pack

SQLite, opened read-only and `immutable`. The schema is in `tools/reading/pipeline/pack.ts`.

| Table | Holds |
| --- | --- |
| `texts` | one row per text: title, author, provenance (source, URL, licence, attribution, edition, processing), estimated level, difficulty and its measurements, length, reading time, counts, primary category, keywords, excerpt, and for texts without kanji their script (`hiragana`, or `kana` with katakana too: 15 and 13 texts). Indexed by level, difficulty, length and author |
| `text_categories`, `text_tags`, `categories` | categories with their evidence (`source` or `content`), tags and keywords |
| `kanji` | every kanji used, by symbol, with its AKARUI level (null for the 1,607 AKARUI does not teach). The character itself is AKARUI's: the app asks the engine for its meanings and readings |
| `vocabulary` | 95,966 words by dictionary form, reading and part of speech, whether AKARUI teaches it, its kanji, how common JMdict says it is and a short JMdict gloss. Indexed by form and reading |
| `forms` | written forms of words with their furigana, indexed by surface for search |
| `text_profiles` | per text, every kanji and word it uses with counts (compact, see below) |
| `kanji_postings`, `vocabulary_postings` | per kanji and per word, the texts that use it, with counts |
| `text_content` | the body, its structure (paragraphs, sentences, words and furigana) and translation, compressed; read only when a text is opened |

Profiles, postings and structure are runs of unsigned LEB128 numbers after raw DEFLATE, ids as gaps
from the previous id, so that the 4.3 million text–kanji and text–word pairs take about 13 MB rather than
the 86 MB of indexed tables they first took. Text ids follow difficulty, easiest first, so the library's default order is
the table's own.

Lists, filters and Quick Reading read only `texts` and the profiles; a page of the library is one
indexed query. Search looks in titles, authors and English titles, then in the words (by dictionary
form, reading or written form) and kanji of every text through the postings, and ranks by how often
they occur. The app never holds the whole library in memory.

## Difficulty

`tools/reading/pipeline/difficulty.ts`, version 1. Three things are kept apart:

- `source_level`: a level the source states. No imported source states one, so it is empty;
- `assigned_level`: the level AKARUI's own texts were written for;
- `estimated_level` and `difficulty` (0 to 100): AKARUI's estimate for every text, never presented as
  an official JLPT classification.

The score weighs the AKARUI level by which 90% of a text's kanji are covered (35), kanji density (10),
words JMdict does not mark as common (15), average sentence length (15), classical auxiliaries such as
ぬ, ず, べし and ごとし (12), passive, causative and conditional forms (5) and length (8). A text cannot
be estimated more than one level easier than its kanji. Every measurement is stored with the text
(`difficulty_features`), so a better estimate can be computed later without analysing anything again.

The bands were fitted to AKARUI's own texts: 46 of the 90 fall into the level they were written for,
and all but one of the others one level away (mostly one level harder, as some of the N3 and N4 texts
use words beyond their level; one N5 text is estimated N3). Children's stories in kana come out as N5 and N4 (新美南吉 「がちょうのたんじょうび」, 「くまのこ」);
most pre-war literature as N1 or beyond, as expected.

| Level | Aozora Bunko | AKARUI | All |
| --- | ---: | ---: | ---: |
| Beginner | 0 | 15 | 15 |
| N5 | 3 | 33 | 36 |
| N4 | 5 | 18 | 23 |
| N3 | 19 | 16 | 35 |
| N2 | 276 | 8 | 284 |
| N1 | 1,548 | 0 | 1,548 |
| Advanced | 1,260 | 0 | 1,260 |

## Categories

From evidence only. Aozora Bunko's own subject classification (NDC) gives the kind of text and its
field (913 fiction, 914 essays, 911 poetry, K… children's literature, 4… science, 2… history…: 6,553
assignments). Topic words used often in the text itself add topics such as animals, food, nature or
travel (707 assignments). AKARUI's own texts state theirs. A text can have several. Texts per
category: Literature 2,644, Fiction 1,539, Essays 809, Nature 397, Poetry 245, Children's Stories 232,
Arts 185, Family 141, Travel 135, Science 130, Society 126, Education 110, Drama 80, Philosophy 80,
Animals 64, History 62, Japanese Culture 57, Daily Life 45, Food 43, Work and Business 38, Biography
34, Kana Practice 20, Technology 18, Dialogues 12, Language 10, Religion and Myth 4.

## Quick Reading

`apps/apple/Sources/Reading/QuickReading.swift`. A deterministic choice from the local library: the
same library, progress, history and settings always give the same text. No generated text, no
network, no randomness.

1. **The learner.** The engine's `reading.profile` gives every character the learner has met with its
   strength, the same strengths Cards shows. The learner's level comes from how many kanji are strong
   (about 100 for N5, 300 for N4, 650 for N3, 1,000 for N2, 2,000 for N1).
2. **Settings, all optional.** Topic (Any Topic), difficulty (Automatic: the learner's level) and
   length (Automatic: a reading time that suits the level).
3. **Candidates.** Up to 300 texts of the wanted level and the one below, of that length and topic,
   nearest the level's target difficulty, from the indexed `texts` table. With too few, the length,
   then the level, then the topic are widened, and the result says so.
4. **Score**, from the candidates' profiles only, without opening any text: known kanji 45% (the share
   of kanji occurrences the learner knows, weighted by strength; about 95% is best, with furigana for
   the rest), known words 25% (AKARUI words and common words whose kanji the learner knows, and common
   kana words), level 15%, length 10%, topics of texts finished lately 5%; texts already finished
   lose most of their score, texts opened lose a little. A text in kana only counts as all known, so a
   learner who knows few kanji gets the kana texts.
5. The best score wins, ties to the easier text. Another Text skips the shown one and takes the next.
   When the best text is still harder than wanted, Quick Reading says it may be more challenging.

## On the Mac

`apps/apple/Sources/Reading/`, compiled for macOS only; the pack is a resource of the Akarui-macOS
target only. The iOS app and every other platform are unchanged, apart from the engine's new
read-only `reading.profile` command.

- **Reading** in the sidebar (⌘ and its number): Quick Reading with Find a Text (⌘G) first and its
  three optional settings (each further press, "Another Text", picks the next best text not shown yet), Continue Reading, then the library with level, category and script filters (Hiragana Only; Hiragana and Katakana, which includes the hiragana-only texts; Quick Reading has the same setting, never widened), a row
  per text with its level, reading time and the share of its kanji the learner knows, loaded page by
  page while scrolling. The search in the window's corner searches titles, authors, words and kanji.
- **The reader**: paragraphs with furigana (All, only over kanji not yet learned, or None), text size,
  Mark as Read, and the source, licence, edition and processing at the end. Clicking a word shows its
  dictionary form, reading, part of speech and JMdict gloss, whether AKARUI teaches it, and each of its
  kanji with meaning and readings from the engine, how well the learner knows it, Add to My List (the
  engine's `character.toggle-list`, the same list decks add to) and a link to its character page.
- **History**: `Application Support/Akarui/reading-history.sqlite`, by uid: first and last opened,
  times opened, the paragraph last in view (the reader returns there), finished. It is not part of the
  progress the platforms sync.

## Limitations

- The beginner to N3 range has 109 texts, 82 of them AKARUI's own; public-domain literature is almost
  all N2 and harder. More graded texts are the main content work left, and Japanese Wikipedia
  (CC BY-SA) the next source to add for informational articles.
- AKARUI's own texts were drafted with an AI model and have not yet been reviewed by a native speaker.
- Not every reading has been checked by a person. IPADIC can choose a wrong reading for a homograph
  (方 ほう or かた, 人気 にんき or ひとけ) where the source gives none; such readings are marked
  `dictionary` or `analyzer` in the pack, never `source`.
- The difficulty estimate is AKARUI's own and was fitted to 90 texts; it has not been compared with
  learners' judgements.
- Aozora Bunko texts are pre-war (all their people died by 1945), so their vocabulary and kanji are
  older than today's; topics like technology and modern society are thinly covered.
- The pack is about 96 MB and is bundled whole. Downloadable packs (and the long works) are future work.
- Only the Mac app has the Reading page.
- Nothing of this was covered by tests, and the Reading page has not been run and looked at yet.
