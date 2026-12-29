# The reading library

Reading and Quick Reading work offline on iPhone, iPad, Mac, Android, Windows and Linux. All use
the same SQLite pack, built ahead of time by [tools/reading/](../tools/reading/). The apps open it
read-only. None of them downloads, generates or tokenizes texts at run time.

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
                                                │   bundled in each native app
                     ReadingLibrary (SQLite read-only) ── Reading page, reader, Quick Reading
                     engine `reading.profile` ── Cards strengths and words recalled in study
                     engine `reading.practice` ── which words from one text can be practised
                     ReadingHistory (local SQLite) ── what the learner has read on this device
```

## Building it

**The published `reading-1` pack predates contextual word forms, aligned passage translations,
inline hiragana editions and the long hiragana stories.** Until an updated pack is published, a clean checkout (including a
packaging runner) needs a source build for those features. Before building the native apps:

    npm run reading:acquire   once: the Aozora Bunko catalogue and ~3,900 text archives (about 100 MB)
    npm run reading           the pack, from the cache and content-sources/reading (about 3 minutes)
    npm run packs             verifies the local reading build and downloads the voices

`npm run packs` and `npm run packs -- --reading-only` preserve an exact match for the SHA-256
in the adjacent build report. If the file is absent or does not match, the downloader warns and
uses the verified public `reading-1` instead. Rebuild after changing sources or analysis rules.
Without a reading pack the rest of the app works, but the library is unavailable.

`npm run reading` also downloads JMdict into `tools/.cache` if `npm run data` has not. It needs the
study content in `public/content` (kanji levels and AKARUI's words), which is in the repository. The
pack (about 96 MB) is a build output, like the engine bundle, and is not kept in git; the manifest and
the build report beside it are.

Every build writes:

- `content-packs/reading/akarui-reading.sqlite`, the pack, moved into place only when complete;
- `content-packs/reading/manifest.json`, every text's uid and content hash. The next build compares
  against it and reports texts added, changed and removed;
- `content-packs/reading/build-report.json`, the pack's SHA-256 and counts: texts by source, level and category,
  authors, furigana by origin, and every reason a text was left out;
- `tools/.cache/reading/left-out.json`, every text left out, with its reason.

## Sources and licences

Only content that may be redistributed inside a paid app on the App Store and Google Play is used.

| Source | Imported | Licence and rule |
| --- | --- | --- |
| Aozora Bunko (青空文庫), aozora.gr.jp | 3,111 texts, 269 authors | Public domain. Every contributor (author, translator, editor) must be marked out of copyright by Aozora Bunko and must have died in or before 1945: out of copyright in Japan, under life + 70 years, and not restored in the United States by the URAA. Modern orthography (新字新仮名) only. Aozora Bunko permits free use of out-of-copyright files, commercial use included ([収録ファイルの取り扱い規準](https://www.aozora.gr.jp/guide/kijyunn.html)); each text keeps its base edition, input and proofreading credits, and its source page |
| AKARUI originals, `content-sources/reading/akarui-originals` | 93 texts | Written for AKARUI in December 2026 (beginner to N3), AI-assisted drafts; to be reviewed by a native speaker before release |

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

### Taps and passage translations

The analyzer keeps a tap target's spelling, pronunciation, Hepburn romaji and contextual gloss
apart from the lemma and dictionary reading. In a request such as これ を ください, the reader
shows and speaks ください (kudasai, “please give me …”); the link to くださる still owns its
marks and study history. Phrases explicitly aligned to that occurrence can override a generic
gloss. Otherwise the builder checks lemma, reading, part of speech and JMdict frequency.
A part-of-speech label is not itself a translation. Ambiguous and unconfirmed meanings can
remain unavailable. Verbs can have a dictionary gloss rather than a translated conjugation.

[Counter rules](../tools/reading/pipeline/counters.ts) join prices such as さんびゃくえん,
三百円 and 300円 into one target (sanbyaku en, 300 yen). The rules cover common counters and
sound changes such as 一本, 三匹, 六個, 一冊, 二人 and 四人. They are deliberately bounded:
ordinary integer amounts through 9,999, with a smaller set of spoken counts and no attempt
to guess arbitrary measurements, decimal prices or the meaning of every homophone.
Context distinguishes 十分ぐらい (about ten minutes) from 十分有益 (sufficiently useful),
and おなか が いっぱい (full) from a count of drinks.
A numeric target does not create a study card. Deliberately spaced kana originals can also
recover an entire common noun that IPADIC split into unrelated pieces, such as たまご.

Hold a word to select its sentence, then tap the other endpoint to select a shorter or longer
passage. On Windows and Linux use **Select text** or right-click. The range is anchored to the
held word, not to the first occurrence of a matching string. It uses absolute UTF-16 offsets
in the original body, unaffected by visual line endings, type size or whether ruby is visible.
Outer spaces and punctuation are ignored for translation lookup, not removed from the body.

[English translations](../content-sources/reading/akarui-originals/translations/) belong to
the original Akarui texts under the same licence. Each JSON file contains ordered pairs of
Japanese and English sentences, optionally followed by an array of shorter phrase pairs.
The [source adapter](../tools/reading/sources/translationSource.ts) checks the complete edition
and rejects missing, reordered or ambiguous quotes. Only an exact aligned range or consecutive
whole sentences are translated. Unsupported selections explicitly say so; the reader never
substitutes a document translation, a string of dictionary glosses or a network service.

### Furigana

The original text is never changed; readings are stored apart from it. In order of trust:

1. **Source**: the base edition's own ruby (Aozora's 《》), exactly as given (329,121 readings).
2. **Dictionary**: IPADIC's reading of the word in context, confirmed by JMdict for that written form
   or for the word's dictionary form (3,802,063).
3. **Analyzer**: IPADIC's reading where JMdict has no entry to confirm it (123,920).

Readings are split over the word so that okurigana stay bare (取[と]り扱[あつか]い); where the kana
could sit in more than one place, one reading covers the whole word. Numbers and counters, which
IPADIC splits and reads without sound changes (三百 さんひゃく, 一冊 いちさつ), are read as one
compound from counter rules or JMdict (さんびゃく, いっさつ), or joined where no sound change can occur. A prefix
and the noun after it, which IPADIC also splits (小 しょう + 狐), are one word with JMdict's reading
when JMdict has the whole (小狐 こぎつね, 小舟 こぶね, 大雨 おおあめ); names and unknown words are
not joined. Approximate numbers (二、三日, two or three days) take the short readings used in them and
count the days (にさんにち, never the date みっか); where the reading is in doubt (八 はち or はっ, 九
く or きゅう) they get none. A one-kana reading IPADIC gives a kanji it takes for a suffix after a
number (三日雨: 雨 read う) is kept only when JMdict has it. When a
reading cannot be confirmed (personal names, unknown words, number compounds JMdict does not have and
whose sound may change) the word gets no furigana: 282,272 kanji were left without one rather than
given a guess.

Each written form of a word with its furigana is stored once (`forms`, 168,812 of them), and a text's
words point to their forms: readings are not repeated for every occurrence.

## The pack

The [pack schema](../tools/reading/pipeline/pack.ts) is the same on every platform. Apple opens the
bundled file with SQLite's `immutable` option. Windows and Linux use the copy in the app's Content
folder. Android first copies the asset out of the APK into app-private storage so SQLite can open it.

| Table | Holds |
| --- | --- |
| `texts` | one row per text: title, author, provenance (source, URL, licence, attribution, edition, processing), estimated level, difficulty and its measurements, length, reading time, counts, primary category, keywords, excerpt, and for texts without kanji their script (`hiragana`, or `kana` with katakana too: 18 and 13 texts). Indexed by level, difficulty, length and author |
| `text_categories`, `text_tags`, `categories` | categories with their evidence (`source` or `content`), tags and keywords |
| `kanji` | every kanji used, by symbol, with its AKARUI level (null for the 1,607 AKARUI does not teach). The character itself is AKARUI's: the app asks the engine for its meanings and readings |
| `vocabulary` | 96,596 words by dictionary form, reading and part of speech, whether AKARUI teaches it, its kanji, how common JMdict says it is and a short JMdict gloss. Indexed by form and reading |
| `hiragana_readings` | one optional reading-practice edition per source text, with a searchable title, excerpt, duration, practice band and a sparse JSON map from original UTF-16 starts to visible kana and romaji. Only the reader opens the map |
| `forms` | written forms with furigana and optional pronunciation, romaji and local meaning, indexed by surface |
| `text_profiles` | per text, every kanji and word it uses with counts (compact, see below) |
| `kanji_postings`, `vocabulary_postings` | per kanji and per word, the texts that use it, with counts |
| `text_content` | compressed body, structure and ruby; optional translation and JSON alignments (UTF-16 start inclusive, end exclusive); read only when a text is opened |

Profiles, postings and structure are runs of unsigned LEB128 numbers after raw DEFLATE, ids as gaps
from the previous id, so that the 4.3 million text–kanji and text–word pairs take about 13 MB rather than
the 86 MB of indexed tables they first took. Text ids follow difficulty, easiest first, so the library's default order is
the table's own.

Lists, filters and Quick Reading use metadata, profiles and vocabulary facts without opening text
bodies. Search looks in titles, authors and English titles, then in the words (by dictionary
form, reading or written form) and kanji of every text through the postings, and ranks by how often
they occur. The app never holds the whole library in memory.

## Difficulty

`tools/reading/pipeline/difficulty.ts`, version 1. Three things are kept apart:

- `source_level`: a level the source states. No imported source states one, so it is empty;
- `assigned_level`: the level AKARUI's own texts were written for;
- `estimated_level` and `difficulty` (0 to 100): AKARUI's estimate for every text, never presented as
  an official JLPT classification.

For kana readers written at Beginner level, duration counts Japanese characters, not spacing
or punctuation, at the existing 70 characters per minute. The estimate is not a timer.

The score weighs the AKARUI level by which 90% of a text's kanji are covered (35), kanji density (10),
words JMdict does not mark as common (15), average sentence length (15), classical auxiliaries such as
ぬ, ず, べし and ごとし (12), passive, causative and conditional forms (5) and length (8). A text cannot
be estimated more than one level easier than its kanji. Every measurement is stored with the text
(`difficulty_features`), so a better estimate can be computed later without analysing anything again.

The bands were fitted to AKARUI's own texts: 56 of the 93 fall into the level they were written for,
and all but one of the others one level away (mostly one level harder, as some of the N3 and N4 texts
use words beyond their level; one N5 text is estimated N3). Children's stories in kana come out as N5 and N4 (新美南吉 「がちょうのたんじょうび」, 「くまのこ」);
most pre-war literature as N1 or beyond, as expected.

| Level | Aozora Bunko | AKARUI | All |
| --- | ---: | ---: | ---: |
| Beginner | 0 | 25 | 25 |
| N5 | 3 | 26 | 29 |
| N4 | 5 | 18 | 23 |
| N3 | 19 | 16 | 35 |
| N2 | 268 | 8 | 276 |
| N1 | 1,527 | 0 | 1,527 |
| Advanced | 1,289 | 0 | 1,289 |

## Categories

From evidence only. Aozora Bunko's own subject classification (NDC) gives the kind of text and its
field (913 fiction, 914 essays, 911 poetry, K… children's literature, 4… science, 2… history…: 6,564
assignments). Topic words used often in the text itself add topics such as animals, food, nature or
travel (691 assignments). AKARUI's own texts state theirs. A text can have several categories.
The [build report](../content-packs/reading/build-report.json) lists the counts by category, level
and source for the current pack.

## Hiragana Only

This is a **display mode**, not a claim that the original words are normally spelled in kana.
The [pack builder](../tools/reading/pipeline/hiragana.ts) considers every source. It uses the
edition's own ruby, contextual readings confirmed against the dictionary, and supported counter
rules. It applies replacements once to whole spans, keeps trailing kana outside each reading,
and converts katakana too. For example 学校 → がっこう, 食べる → たべる, 三百円 → さんびゃくえん,
コーヒー → こーひー. The prolonged sound mark and punctuation remain. Missing readings,
analyzer-only guesses, unsupported digits and unconverted letters exclude an edition, rather
than leaving a mixed paragraph or guessing a pronunciation based on individual kanji.

Of the 3,204 originals, 105 have a complete edition (74 with kanji, 13 with katakana and
18 originally in hiragana). Fifty qualify for Beginner practice, four for Beginner Long.
A learner can read the existing Aozora story *ひよりげた* (`aozora:055356`) this way.
Its source estimate remains N4. The practice edition measures 25 minutes at Beginner speed.
The practice band removes the kanji and density scores and measures length separately. Rare words,
long sentences and grammar still count, and it may be at most two bands easier than the original.
The source level stays visible and still contributes to ranking, so a simpler original can
come before a more difficult story even if both are available in the same practice band.
The difficulty warning, unlike ranking, considers the edition actually being read and its vocabulary. Selection accepts the source or practice level and uses the
duration of the displayed edition. In the legacy pack, only originally hiragana texts qualify.

Taps, excerpts, translated selections and speech use the visible spelling; original offsets,
vocabulary IDs, dictionary links and marks are preserved. The UID and reading history are shared.
Continue Reading remembers the script locally. Opening an edition neither changes Words nor awards
knowledge of any hidden kanji.

## Quick Reading

**Find a Text** picks from the local library, without generating anything. The same pack, learner
profile, history, settings and previously shown texts give the same result. The native implementations
are [Swift](../apps/apple/Sources/Reading/QuickReading.swift),
[Kotlin](../apps/android/app/src/main/java/app/akarui/android/reading/QuickReading.kt) and
[C#](../apps/dotnet/Akarui.Shared/Reading/QuickReading.cs) (shared by Windows and Linux).

1. **Estimate a level.** The engine's read-only `reading.profile` supplies the character strengths used
   in Cards. Fewer than 20 strong kanji suggests Beginner; the next bands start at 20 (N5), 100 (N4),
   300 (N3), 650 (N2), 1,000 (N1) and 2,000 (Advanced).
2. **Apply the filters.** Explicit topic, difficulty, length and script are mandatory. **Long**
   means 15–45 minutes inclusive, also for Beginner. **Hiragana Only** selects complete inline editions;
   **Hiragana and Katakana** also allows hiragana-only texts. An automatic level accepts the
   estimated level and one easier. Automatic length prefers its level's usual reading time but can
   consider other lengths within the other filters.
3. **Find candidates.** If there is no match, offer alternatives such as Any Topic or Automatic
   length without changing the settings or substituting a shorter or harder text. Up to 300 unseen
   candidates nearest the target difficulty are scored; previously shown texts do not use up that limit.
4. **Score without opening the text.** Known kanji account for 45% (occurrences weighted by strength,
   aiming for 95% familiarity), estimated familiar words 25%, level 15%, length 10% and topics of
   recently opened, finished texts 5%. A text without kanji or shown in hiragana gets full decoding credit for ranking only. A previously
   opened text loses 0.15 points, a finished one 0.6 instead. Ties go to the lower id (the easier text).
5. **Another Text** skips earlier suggestions by stable text UID. After all eligible suggestions
   have been shown, the same filtered cycle starts again. Going into the reader and back preserves
   the suggestion; recording an opening does not re-rank it. Changing a filter starts a new cycle,
   discarding outstanding results from the previous one. A warning identifies challenging texts.

## Reading after study

A non-exam summary with new characters or words can offer **one short text** from the offline pack.
This is separate from **Find a Text**: it does not change Quick Reading preferences, consume a
suggestion there or open the text until the learner chooses it.

1. Look at up to 60 texts of 1–5 minutes closest to the estimated difficulty, from the current
   estimated level, one level easier or Beginner. There is no topic or script restriction.
2. Skip every uid in this device's history, even if the learner only opened the text once.
   Batch the existing reader profiles. Pass only excerpts and whole-text weighted kanji shares
   to the shared engine's `reading.suggest` command, not the library or the full text.
   The excerpt must contain at least one newly introduced symbol or word as written.
3. At least 90% of the Japanese signs counted in the excerpt must have been introduced. The check
   counts occurrences in the ranges ぁ–ん, ァ–ン and 一–龯, not punctuation or spaces. It does not
   require mastery of each sign. A combined sound such as きゃ counts once, not as two signs.
   The whole text must also have at least 85% weighted kanji
   familiarity, using the same measure as Quick Reading (100% for a text without kanji).
4. Prefer the most distinct matches with the session, then an excerpt containing a word
   already recalled on separate days. Otherwise keep the original difficulty order. If none
   qualifies or the pack is unavailable, leave the suggestion out. There is no unrelated
   fallback. The summary does not wait for a text body.

Only the excerpt is searched, not inflections, translations or the full body. A relevant text beyond
that excerpt or the candidate limit can be missed; a literal match is not a guarantee that the
learner understands the sentence. See [Swift](../apps/apple/Sources/Reading/ReadingPractice.swift),
[Kotlin](../apps/android/app/src/main/java/app/akarui/android/reading/StudyReading.kt) and
[C#](../apps/dotnet/Akarui.Shared/Reading/QuickReading.cs).

## The reader and local history

Reading shows Quick Reading, Continue Reading and a searchable, paged library. Each row shows the
level, reading time and estimated share of known kanji. The reader offers adjustable text size and
furigana over all kanji, only those not yet strong, or none. Tap or click a word to see its dictionary
entry when available. For kanji taught by Akarui, open the character page or use **Add to My List**
(`character.toggle-list`), which updates ordinary study progress.

In an open text the reader counts **strong kanji** and **words recalled** separately. The first
compares the text's distinct kanji with the strength threshold from Cards. The second compares its
content-word dictionary forms with `reading.profile.knownWords`, using the engine's
[word recall rule](../engine/training/learningPlan.ts). These are not the estimated familiarity
percentages used in Quick Reading. Nor is recall the same as **words you can read** in Progress:
the latter checks whether the taught characters in a spelling have been learned. Opening or
finishing a text does not award reviews or mark its words as learned.

**Practise words from this text** uses the selected text's vocabulary profile, not the whole pack.
The app resolves its content-word ids to dictionary forms locally and sends candidate strings to
[`reading.practice`](../engine/interface/commands/reading.ts). The engine removes duplicates and
keeps only study-dictionary words with the required characters already introduced, in the script
of the first eligible word. A combined kana sound such as きゃ is one study unit. This can leave
only a subset of the text's vocabulary, and the order of candidates can differ between clients.
With no eligible words the reader offers no practice button. Otherwise `session.start { words }`
starts ordinary word practice, with word reviews separate from character reviews. No text body,
reading history or pack database is sent to the engine.

On Apple and Android an eligible single word can also be practised from its details. On Windows and
Linux the action is for the text as a whole. **My List** saves kanji, not word bookmarks.
An unambiguous dictionary lemma shares its bookmark, flag and skill memories with
[Cards → Words](WORDS.md). Unknown or ambiguous text is not silently attached to
a similar spelling. Spelling coverage remains separate from recall statistics.

Reading history is separate. Each device keeps its own SQLite database: `reading-history.sqlite` on
Apple, Windows and Linux, and `reading-history.db` on Android. A row keyed by the text's stable uid
records first and last opening, open count, the paragraph to resume at and whether the text was marked
as read. Continue Reading stores the last display mode per UID. Apple adds a `hiragana_only`
column (default off for existing rows); Android and .NET store the preference separately on
the device. Neither creates another history entry for the alternate spelling. Akarui does
**not** include this history in progress backups or folder sync.

The apps load the full history in reverse opening order and index it by uid. Reading shows totals
for texts in progress (opened, not marked read) and finished (marked read); Android also shows
these totals on Progress. Marking a text unread moves it back to the first count without removing
its history. Only the number of unfinished texts displayed in Continue Reading is limited.
The library's read badges and Quick
Reading's scoring use the whole index, even after hundreds of newer texts have been opened.

## Tests

[Apple](../apps/apple/Tests/QuickReadingTests.swift) and
[.NET](../apps/dotnet/Akarui.Shared.Tests/QuickReadingTests.cs) use small SQLite fixtures to check
that exact matches win, explicit criteria remain fixed even with zero results, and a finished
text still gets a lower score after 200 newer texts.
[Android unit tests](../apps/android/app/src/test/java/app/akarui/android/reading/QuickReadingTest.kt)
exercise the filter search and history index in memory, including a match beyond 300 skipped texts.
Android and .NET also check the post-study suggestion against prior openings, exact matches and
familiarity thresholds. [Word practice tests](../tests/unit/wordPractice.test.ts) check the engine's
filtering of selected words, including combined kana.
These tests do not require the full pack. The [iOS UI tests](../apps/apple/UITests/StudyFlowUITests.swift)
and [Android device tests](../apps/android/app/src/androidTest/java/app/akarui/android/StudyFlowTest.kt)
that open Quick Reading and the reader do require a bundled pack; see [BUILDING.md](BUILDING.md).

[Reader tests](../tests/unit/readingPassages.test.ts) use the real Japanese tokenizer and
the Shopping text. [Long story checks](../tests/unit/longHiragana.test.ts) enforce full sentence
coverage, script and minimum duration. [Android interaction checks](../apps/android/app/src/androidTest/java/app/akarui/android/ReaderPassageTest.kt)
use the bundled database, including a second occurrence, a soft wrap, an enlarged price with
furigana and a phrase shorter than a sentence. The [pack test](../apps/android/app/src/androidTest/java/app/akarui/android/QuickReadingPackTest.kt)
opens every eligible edition and compares source spellings, spans and vocabulary IDs with the
original. [The end-to-end test](../apps/android/app/src/androidTest/java/app/akarui/android/HiraganaReadingTest.kt)
opens *ひよりげた* from a beginner recommendation, resumes the same edition, and switches back
to the original through search.

## Limitations

- 19 of the 3,204 texts have aligned English translations (472 sentences and 404 shorter spans).
  These include all 16 hiragana-only Akarui originals, the café dialogue, the N5 bakery story
  and an [Akarui translation of ひよりげた](../content-sources/reading/aozora-translations/055356.json)
  aligned to the public-domain Aozora edition. All four Beginner Long hiragana choices are covered. For
  other texts, a word can have a dictionary gloss without its sentence having a translation.
  No document is uploaded. A missing translation is not a selection failure.

- The beginner to N3 range has 112 texts, 85 of them AKARUI's own; public-domain literature is almost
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
- The pack is about 96 MB and is bundled whole. The apps do not download updates or extra texts at run time.
