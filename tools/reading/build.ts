/**
 * Builds the reading pack, content-packs/reading/akarui-reading.sqlite, from every source:
 *
 *   1. acquire     npm run reading:acquire fetches remote sources once (Aozora Bunko)
 *   2–4.           the source adapters extract, decode, clean and normalise each text
 *   5. duplicates  the same text twice (by content, or by author, title and near-identical content)
 *   6. metadata    provenance and licence travel with every text from its adapter
 *   7. validation  length, Japanese share, unreadable characters (see the report for every rejection)
 *   8. analysis    kuromoji with IPADIC, checked against JMdict (pipeline/analyzer.ts)
 *   9. difficulty  pipeline/difficulty.ts
 *   10–12.         the pack with its indexes, a manifest of every text, and a report
 *
 *   npm run reading            builds from what is in the cache and in content-sources/reading
 *
 * Texts keep their uid from build to build, so reading history survives a rebuild; the manifest
 * says which texts were added, changed or removed since the last build.
 */
import { createHash } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { toRomaji } from '../../engine/core/kana.ts';
import { loadAkaruiContent, type AkaruiContent } from './pipeline/akaruiContent.ts';
import { ANALYZER_VERSION, TextAnalyzer, hashBody } from './pipeline/analyzer.ts';
import { assignCategories, CATEGORIES, type CategoryAssignment } from './pipeline/categories.ts';
import { DIFFICULTY_VERSION, estimateDifficulty, estimateReadingMinutes, type DifficultyEstimate } from './pipeline/difficulty.ts';
import { hiraganaEdition, type HiraganaEdition } from './pipeline/hiragana.ts';
import { Jmdict } from './pipeline/jmdict.ts';
import { compress, createPack, PACK_FORMAT_VERSION, VarintWriter } from './pipeline/pack.ts';
import { LEVEL_NAMES, type AnalyzedText, type FuriganaConfidence, type SourceText } from './pipeline/types.ts';
import { CACHE_DIRECTORY, PACK_DIRECTORY, PACK_FILE, PROJECT_DIRECTORY, SOURCES_DIRECTORY } from './paths.ts';
import { AOZORA_SOURCE, loadAozoraTexts, type Rejected } from './sources/aozoraSource.ts';
import { loadAllCollections } from './sources/collectionSource.ts';

/** Works longer than this wait for a pack of long works, read chapter by chapter. */
const LONGEST_TEXT = 30_000;
const SHORTEST_TEXT: Record<string, number> = { aozora: 200 };
const SHORTEST_COLLECTION_TEXT = 20;
const SMALLEST_JAPANESE_SHARE = 0.6;
const KEYWORD_COUNT = 8;
const EXCERPT_LENGTH = 120;
const CONFIDENCE_CODES: Record<FuriganaConfidence, number> = { source: 0, dictionary: 1, analyzer: 2 };
const KANA_ONLY = /^[ぁ-ゖァ-ヺー]+$/u;
const KATAKANA_ONLY = /^[ァ-ヺー]+$/u;
const KANJI = /[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\u{20000}-\u{3134f}]/gu;
/** Specific kinds of text first, the general "literature" last, for the one category a list shows. */
const PRIMARY_ORDER = ['kana-practice', 'dialogue', 'childrens', 'poetry', 'drama', 'essays', 'fiction', 'biography', 'history', 'science', 'technology', 'philosophy', 'religion', 'travel', 'education', 'work', 'society', 'culture', 'food', 'animals', 'nature', 'family', 'daily-life', 'arts', 'language', 'literature'];

interface Source {
  id: string;
  name: string;
  url: string;
  licence: string;
  licenceUrl?: string;
  attribution: string;
  notes?: string;
}

interface Overrides {
  [uid: string]: { titleEnglish?: string; categories?: string[]; tags?: string[] };
}

interface VocabularyRecord {
  lemma: string;
  reading: string | null;
  partOfSpeech: string;
  contentVotes: number;
  occurrences: number;
  textCount: number;
}

/** A written form of a word together with its furigana, kept once for the whole library. */
interface FormRecord {
  vocabulary: number;
  surface: string;
  ruby: string | null;
  confidence: number | null;
  pronunciation?: string;
  meaning?: string;
  romaji?: string;
  occurrences: number;
}

/** What is kept of each text between analysis and writing: compact, so thousands fit in memory. */
interface PreparedText {
  source: SourceText;
  analysis: Omit<AnalyzedText, 'tokens'>;
  /** start, length, temporary form index (-1 for none), per token. */
  tokens: Int32Array;
  vocabularyCounts: Map<number, number>;
  difficulty: DifficultyEstimate;
  categories: CategoryAssignment[];
  readingMinutes: number;
  hiragana?: HiraganaEdition;
}

function readJson<Value>(path: string, fallback: Value): Value {
  return existsSync(path) ? (JSON.parse(readFileSync(path, 'utf-8')) as Value) : fallback;
}

function normalizedTitle(title: string): string {
  return title.normalize('NFKC').replace(/[\s「」『』（）()・、。]/gu, '');
}

/** Sampled 8-character shingles, for telling a second copy from another text with the same title. */
function shingles(body: string): Set<string> {
  const compact = body.replace(/\s/gu, '');
  const set = new Set<string>();
  const step = Math.max(1, Math.floor(compact.length / 3000));

  for (let index = 0; index + 8 <= compact.length; index += step) {
    set.add(compact.slice(index, index + 8));
  }

  return set;
}

function similarity(first: Set<string>, second: Set<string>): number {
  let shared = 0;

  for (const item of first) {
    shared += second.has(item) ? 1 : 0;
  }

  return shared / Math.max(1, Math.min(first.size, second.size));
}

function validate(text: SourceText): string | null {
  const body = text.paragraphs.join('');
  const characters = body.replace(/\s/gu, '').length;
  const shortest = SHORTEST_TEXT[text.sourceId] ?? SHORTEST_COLLECTION_TEXT;

  if (characters < shortest) {
    return `shorter than ${shortest} characters`;
  }

  if (characters > LONGEST_TEXT) {
    return `longer than ${LONGEST_TEXT} characters: kept for a pack of long works`;
  }

  const japanese = body.match(/[ぁ-ゖァ-ヺー\u3400-\u9fff\uf900-\ufaff々]/gu)?.length ?? 0;

  if (japanese / characters < SMALLEST_JAPANESE_SHARE) {
    return 'mostly not Japanese';
  }

  return null;
}

function removeDuplicates(texts: SourceText[]): { kept: SourceText[]; duplicates: Rejected[] } {
  const byHash = new Map<string, SourceText>();
  const byAuthorAndTitle = new Map<string, { text: SourceText; shingles: Set<string> }[]>();
  const kept: SourceText[] = [];
  const duplicates: Rejected[] = [];

  for (const text of texts) {
    const hash = hashBody(text.paragraphs);
    const sameContent = byHash.get(hash);

    if (sameContent) {
      duplicates.push({ uid: text.uid, title: text.title, reason: `the same text as ${sameContent.uid}` });
      continue;
    }

    const author = text.contributors.find(person => person.role === 'author')?.name ?? '';
    const key = `${author}\u0000${normalizedTitle(text.title)}`;
    const ownShingles = shingles(text.paragraphs.join('\n'));
    const sameTitle = byAuthorAndTitle.get(key) ?? [];
    const copyOf = sameTitle.find(other => similarity(other.shingles, ownShingles) > 0.8);

    if (copyOf) {
      duplicates.push({ uid: text.uid, title: text.title, reason: `another edition of ${copyOf.text.uid}` });
      continue;
    }

    byHash.set(hash, text);
    sameTitle.push({ text, shingles: ownShingles });
    byAuthorAndTitle.set(key, sameTitle);
    kept.push(text);
  }

  return { kept, duplicates };
}

function kanjiStepOf(symbol: string, content: AkaruiContent): number {
  const level = content.kanjiLevels.get(symbol);

  return level === undefined ? 7 : level === 0 ? 6 : 6 - level;
}

function chooseKeywords(prepared: PreparedText, vocabulary: VocabularyRecord[], documentFrequency: Map<number, number>, textCount: number): string[] {
  const scored: { lemma: string; score: number }[] = [];

  for (const [index, count] of prepared.vocabularyCounts) {
    const word = vocabulary[index];
    const frequency = documentFrequency.get(index) ?? 1;
    const isNoun = word.partOfSpeech === '名詞' && word.contentVotes > word.occurrences / 2;
    const isTooShort = word.lemma.length < 2 && !/[\u4e00-\u9fff]/u.test(word.lemma);

    if (isNoun && !isTooShort && frequency / textCount < 0.25 && count >= 2) {
      scored.push({ lemma: word.lemma, score: count * Math.log(textCount / frequency) });
    }
  }

  return scored.sort((first, second) => second.score - first.score).slice(0, KEYWORD_COUNT).map(({ lemma }) => lemma);
}

/** What a text without kanji is written in: hiragana alone, or hiragana and katakana. Null when it has kanji. */
function scriptOf(analysis: Pick<AnalyzedText, 'statistics' | 'body'>): 'hiragana' | 'kana' | null {
  if (analysis.statistics.kanjiCharacters > 0 || /[\u3400-\u9fff\uf900-\ufaff々〆ヶ]/u.test(analysis.body)) {
    return null;
  }

  return /[ァ-ヺ]/u.test(analysis.body) ? 'kana' : 'hiragana';
}

function buildExcerpt(text: SourceText): string {
  const headings = new Set(text.headingIndexes);
  const body = text.paragraphs.filter((paragraph, index) => paragraph && !headings.has(index)).join(' ');

  return body.length > EXCERPT_LENGTH ? `${body.slice(0, EXCERPT_LENGTH)}…` : body;
}

/** N, then N × (id gap, count), ids rising. */
function encodeCounts(pairs: [number, number][]): Buffer {
  const writer = new VarintWriter();
  const sorted = pairs.toSorted((first, second) => first[0] - second[0]);
  let previous = 0;
  writer.write(sorted.length);

  for (const [id, count] of sorted) {
    writer.write(id - previous);
    writer.write(count);
    previous = id;
  }

  return writer.toBuffer();
}

function addPostings(postings: Map<number, number[]>, profile: [number, number][], textId: number): void {
  for (const [itemId, count] of profile) {
    const entries = postings.get(itemId) ?? [];
    entries.push(textId, count);
    postings.set(itemId, entries);
  }
}

function encodeStructure(prepared: PreparedText, formIds: Int32Array): { structure: Buffer; readings: string } {
  const writer = new VarintWriter();
  const { analysis, tokens } = prepared;
  writer.write(PACK_FORMAT_VERSION);
  writer.write(analysis.paragraphs.length);

  for (const paragraph of analysis.paragraphs) {
    writer.write(paragraph.length * 2 + (paragraph.isHeading ? 1 : 0));
  }

  let end = 0;
  writer.write(analysis.sentences.length);

  for (const sentence of analysis.sentences) {
    writer.write(sentence.start - end);
    writer.write(sentence.length);
    end = sentence.start + sentence.length;
  }

  end = 0;
  writer.write(tokens.length / 3);

  for (let index = 0; index < tokens.length; index += 3) {
    writer.write(tokens[index] - end);
    writer.write(tokens[index + 1]);
    writer.write(tokens[index + 2] < 0 ? 0 : formIds[tokens[index + 2]] + 1);
    end = tokens[index] + tokens[index + 1];
  }

  end = 0;
  const ruby = analysis.ruby.filter(annotation => {
    const isClear = annotation.start >= end;
    end = isClear ? annotation.start + annotation.length : end;
    return isClear;
  });
  end = 0;
  writer.write(ruby.length);

  for (const annotation of ruby) {
    writer.write(annotation.start - end);
    writer.write(annotation.length);
    writer.write(CONFIDENCE_CODES[annotation.confidence]);
    end = annotation.start + annotation.length;
  }

  return { structure: writer.toBuffer(), readings: ruby.map(annotation => annotation.reading).join('\u001f') };
}

function countBy<Item>(items: Item[], key: (item: Item) => string[]): Record<string, number> {
  const counts: Record<string, number> = {};

  for (const item of items) {
    for (const value of key(item)) {
      counts[value] = (counts[value] ?? 0) + 1;
    }
  }

  return Object.fromEntries(Object.entries(counts).sort((first, second) => second[1] - first[1]));
}

async function build(): Promise<void> {
  const startedAt = Date.now();
  const importDate = new Date().toISOString().slice(0, 10);
  const content = loadAkaruiContent();
  const exclusions = readJson<Record<string, string>>(join(SOURCES_DIRECTORY, 'exclusions.json'), {});
  const overrides = readJson<Overrides>(join(SOURCES_DIRECTORY, 'overrides.json'), {});

  console.log('Reading the sources');
  const aozora = loadAozoraTexts(importDate);
  const collections = loadAllCollections(SOURCES_DIRECTORY, importDate);
  const sources: Source[] = [AOZORA_SOURCE, ...collections.map(({ manifest }) => manifest)];
  const rejected: Rejected[] = [...aozora.rejected];
  const candidates = [...collections.flatMap(collection => collection.texts), ...aozora.texts];

  for (const problem of collections.flatMap(collection => collection.problems)) {
    console.warn(`  ${problem}`);
  }

  const valid = candidates.filter(text => {
    const reason = exclusions[text.uid] ? `excluded: ${exclusions[text.uid]}` : validate(text);

    if (reason) {
      rejected.push({ uid: text.uid, title: text.title, reason });
    }

    return reason === null;
  });

  const { kept, duplicates } = removeDuplicates(valid);
  rejected.push(...duplicates);
  console.log(`  ${candidates.length} texts read, ${kept.length} kept, ${rejected.length} left out`);

  console.log('Analysing');
  const jmdict = await Jmdict.load(join(PROJECT_DIRECTORY, 'tools', '.cache'));
  const analyzer = await TextAnalyzer.create(jmdict);
  const vocabulary: VocabularyRecord[] = [];
  const vocabularyIndex = new Map<string, number>();
  const forms: FormRecord[] = [];
  const formIndex = new Map<string, number>();
  const prepared: PreparedText[] = [];

  for (const [position, source] of kept.entries()) {
    const override = overrides[source.uid];

    if (override) {
      source.titleEnglish = override.titleEnglish ?? source.titleEnglish;
      source.statedCategories = override.categories ?? source.statedCategories;
      source.tags = override.tags ?? source.tags;
    }

    const analysis = analyzer.analyze(source);
    const tokens = new Int32Array(analysis.tokens.length * 3);
    const vocabularyCounts = new Map<number, number>();

    analysis.tokens.forEach((token, index) => {
      let vocabularyNumber = -1;
      let formNumber = -1;

      if (token.vocabulary) {
        const { lemma, reading, partOfSpeech } = token.vocabulary;
        const key = `${lemma}\u0000${reading ?? ''}\u0000${partOfSpeech}`;
        vocabularyNumber = vocabularyIndex.get(key) ?? -1;

        if (vocabularyNumber < 0) {
          vocabularyNumber = vocabulary.length;
          vocabularyIndex.set(key, vocabularyNumber);
          vocabulary.push({ lemma, reading, partOfSpeech, contentVotes: 0, occurrences: 0, textCount: 0 });
        }

        const record = vocabulary[vocabularyNumber];
        record.occurrences += 1;
        record.contentVotes += token.isContentWord ? 1 : 0;
        vocabularyCounts.set(vocabularyNumber, (vocabularyCounts.get(vocabularyNumber) ?? 0) + 1);

        const surface = analysis.body.slice(token.start, token.start + token.length);
        const ruby = token.ruby ? token.ruby.map(part => `${part.offset},${part.length},${part.reading}`).join(';') : null;
        const confidence = token.rubyConfidence ? CONFIDENCE_CODES[token.rubyConfidence] : null;
        const formKey = `${vocabularyNumber}\u0000${surface}\u0000${ruby ?? ''}\u0000${confidence ?? ''}\u0000${token.pronunciation ?? ''}\u0000${token.meaning ?? ''}`;
        formNumber = formIndex.get(formKey) ?? -1;

        if (formNumber < 0) {
          formNumber = forms.length;
          formIndex.set(formKey, formNumber);
          forms.push({ vocabulary: vocabularyNumber, surface, ruby, confidence, pronunciation: token.pronunciation, meaning: token.meaning, romaji: token.romaji, occurrences: 0 });
        }

        forms[formNumber].occurrences += 1;
      }

      tokens[index * 3] = token.start;
      tokens[index * 3 + 1] = token.length;
      tokens[index * 3 + 2] = formNumber;
    });

    for (const vocabularyNumber of vocabularyCounts.keys()) {
      vocabulary[vocabularyNumber].textCount += 1;
    }

    const difficulty = estimateDifficulty(analysis, content);
    const categories = assignCategories(source.statedCategories, source.sourceClassification, analysis);
    const { tokens: _, ...rest } = analysis;
    // Spaces separate words in graded kana prose; they must not turn a short story into a Long.
    const gradedKana = source.origin === 'original' && source.assignedLevel === 6;
    const readingMinutes = estimateReadingMinutes(
      gradedKana ? analysis.statistics.japaneseCharacters : analysis.statistics.characters, difficulty.level,
    );
    const hiragana = hiraganaEdition(source, analysis, difficulty, analyzer);
    prepared.push({ source, analysis: rest, tokens, vocabularyCounts, difficulty, categories, readingMinutes, hiragana });

    if ((position + 1) % 500 === 0) {
      console.log(`  ${position + 1} of ${kept.length}`);
    }
  }

  console.log('Writing the pack');
  // The commonest words get the smallest ids, so the token lists stay short.
  const byFrequency = vocabulary.map((_, index) => index).sort((first, second) => vocabulary[second].occurrences - vocabulary[first].occurrences);
  const vocabularyIds = new Int32Array(vocabulary.length);
  byFrequency.forEach((index, rank) => (vocabularyIds[index] = rank));

  const kanjiTotals = new Map<string, { texts: number; occurrences: number }>();

  for (const text of prepared) {
    for (const [symbol, count] of Object.entries(text.analysis.kanjiCounts)) {
      const total = kanjiTotals.get(symbol) ?? { texts: 0, occurrences: 0 };
      total.texts += 1;
      total.occurrences += count;
      kanjiTotals.set(symbol, total);
    }
  }

  const kanjiSymbols = [...kanjiTotals.keys()].sort((first, second) => {
    const firstOrder = content.kanjiOrder.get(first) ?? Number.MAX_SAFE_INTEGER;
    const secondOrder = content.kanjiOrder.get(second) ?? Number.MAX_SAFE_INTEGER;
    return firstOrder - secondOrder || kanjiTotals.get(second)!.occurrences - kanjiTotals.get(first)!.occurrences;
  });
  const kanjiIds = new Map(kanjiSymbols.map((symbol, index) => [symbol, index]));

  const { database, finish } = createPack(PACK_FILE);
  const insertKanji = database.prepare('INSERT INTO kanji (id, symbol, akarui_level, text_count, occurrences) VALUES (?, ?, ?, ?, ?)');

  for (const symbol of kanjiSymbols) {
    const totals = kanjiTotals.get(symbol)!;
    insertKanji.run(kanjiIds.get(symbol)!, symbol, content.kanjiLevels.get(symbol) ?? null, totals.texts, totals.occurrences);
  }

  const insertWord = database.prepare(`INSERT INTO vocabulary (id, lemma, reading, part_of_speech, is_content_word, is_kana_only, is_katakana,
    is_akarui_word, kanji, kanji_step, is_common, rarity, gloss, text_count, occurrences) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`);

  for (const index of byFrequency) {
    const word = vocabulary[index];
    const entry = jmdict.findEntry(word.lemma, word.reading);
    const kanji = [...word.lemma.matchAll(KANJI)].map(([symbol]) => symbol);
    const kanjiStep = kanji.reduce((hardest, symbol) => Math.max(hardest, kanjiStepOf(symbol, content)), 0);
    const id = vocabularyIds[index];
    insertWord.run(
      id, word.lemma, word.reading, word.partOfSpeech, word.contentVotes * 2 > word.occurrences ? 1 : 0,
      KANA_ONLY.test(word.lemma) ? 1 : 0, KATAKANA_ONLY.test(word.lemma) ? 1 : 0, content.wordTexts.has(word.lemma) ? 1 : 0,
      [...new Set(kanji)].join(''), kanjiStep, entry?.isCommon ? 1 : 0, entry?.rarity ?? 99, jmdict.glossFor(word.lemma, word.reading, word.partOfSpeech),
      word.textCount, word.occurrences,
    );
  }

  const formOrder = forms.map((_, index) => index).sort((first, second) => forms[second].occurrences - forms[first].occurrences);
  const formIds = new Int32Array(forms.length);
  formOrder.forEach((index, rank) => (formIds[index] = rank));
  const insertForm = database.prepare('INSERT INTO forms (id, vocabulary_id, surface, ruby, confidence, pronunciation, romaji, meaning) VALUES (?, ?, ?, ?, ?, ?, ?, ?)');

  for (const index of formOrder) {
    const form = forms[index];
    insertForm.run(formIds[index], vocabularyIds[form.vocabulary], form.surface, form.ruby, form.confidence,
      form.pronunciation ?? null, form.romaji ?? (form.pronunciation ? toRomaji(form.pronunciation) : null), form.meaning ?? null);
  }

  const insertSource = database.prepare('INSERT INTO sources (id, name, url, licence, licence_url, attribution, notes, text_count) VALUES (?, ?, ?, ?, ?, ?, ?, ?)');

  for (const source of sources) {
    const count = prepared.filter(text => text.source.sourceId === source.id).length;
    insertSource.run(source.id, source.name, source.url, source.licence, source.licenceUrl ?? null, source.attribution, source.notes ?? null, count);
  }

  const documentFrequency = new Map(vocabulary.map((word, index) => [index, word.textCount]));
  const insertText = database.prepare(`INSERT INTO texts (id, uid, source_id, source_reference, source_url, source_revision, title,
    title_reading, subtitle, title_english, author, author_reading, contributors, origin, licence, attribution, publication,
    processing_notes, imported_at, content_hash, source_level, assigned_level, estimated_level, difficulty, difficulty_version,
    difficulty_features, kanji_needed, characters, kanji_characters, unique_kanji, unique_words, content_words, sentence_count,
    paragraph_count, average_sentence_length, kana_share, reading_minutes, primary_category, keywords, excerpt, furigana_counts, script)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`);
  const insertCategory = database.prepare('INSERT INTO text_categories (category, text_id, evidence) VALUES (?, ?, ?)');
  const insertTag = database.prepare('INSERT OR IGNORE INTO text_tags (tag, text_id) VALUES (?, ?)');
  const insertProfile = database.prepare('INSERT INTO text_profiles (text_id, kanji, vocabulary) VALUES (?, ?, ?)');
  const kanjiPostings = new Map<number, number[]>();
  const vocabularyPostings = new Map<number, number[]>();
  const insertHiragana = database.prepare('INSERT INTO hiragana_readings (text_id, level, minutes, title, excerpt, projection) VALUES (?, ?, ?, ?, ?, ?)');
  const insertContent = database.prepare('INSERT INTO text_content (text_id, body, body_bytes, structure, structure_bytes, readings, readings_bytes, translation, alignments) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)');
  const manifest: Record<string, string> = {};

  // Easiest first, so that ids follow difficulty and a plain scan is already in a useful order.
  prepared.sort((first, second) => first.difficulty.score - second.difficulty.score || first.source.uid.localeCompare(second.source.uid));

  prepared.forEach((text, id) => {
    const { source, analysis, difficulty } = text;
    const authors = source.contributors.filter(person => person.role === 'author');
    const categoryIds = text.categories.map(({ category }) => category);
    const primary = PRIMARY_ORDER.find(category => categoryIds.includes(category)) ?? null;
    const keywords = chooseKeywords(text, vocabulary, documentFrequency, prepared.length);

    insertText.run(
      id, source.uid, source.sourceId, source.sourceReference, source.sourceUrl, source.sourceRevision, source.title,
      source.titleReading ?? null, source.subtitle ?? null, source.titleEnglish ?? null,
      authors.map(person => person.name).join('、') || source.contributors[0]?.name || 'Unknown',
      authors.map(person => person.nameReading).filter(Boolean).join('、') || null,
      JSON.stringify(source.contributors), source.origin, source.licence, source.attribution, JSON.stringify(source.publication),
      JSON.stringify([...source.processingNotes, `Analysed with ${ANALYZER_VERSION}; difficulty estimate version ${DIFFICULTY_VERSION}.`]),
      importDate, analysis.contentHash, source.sourceLevel ?? null, source.assignedLevel ?? null, difficulty.level, difficulty.score,
      DIFFICULTY_VERSION, JSON.stringify(difficulty.features), difficulty.kanjiNeeded, analysis.statistics.characters,
      analysis.statistics.kanjiCharacters, Object.keys(analysis.kanjiCounts).length, text.vocabularyCounts.size,
      analysis.statistics.contentTokens, analysis.sentences.length, analysis.paragraphs.filter(paragraph => paragraph.length > 0).length,
      Math.round(analysis.statistics.averageSentenceLength * 10) / 10, Math.round(analysis.statistics.kanaOnlyShare * 1000) / 1000,
      text.readingMinutes, primary, keywords.join(' '), buildExcerpt(source), JSON.stringify({ ...analysis.statistics.furiganaBySource, unread: analysis.statistics.unreadKanji }),
      scriptOf(analysis),
    );

    for (const { category, evidence } of text.categories) {
      insertCategory.run(category, id, evidence);
    }

    for (const tag of new Set([...source.tags, ...keywords])) {
      insertTag.run(tag, id);
    }

    const kanjiProfile = Object.entries(analysis.kanjiCounts).map(([symbol, count]) => [kanjiIds.get(symbol)!, count] as [number, number]);
    const vocabularyProfile = [...text.vocabularyCounts].map(([index, count]) => [vocabularyIds[index], count] as [number, number]);
    insertProfile.run(id, compress(encodeCounts(kanjiProfile)), compress(encodeCounts(vocabularyProfile)));
    addPostings(kanjiPostings, kanjiProfile, id);
    addPostings(vocabularyPostings, vocabularyProfile, id);

    const body = Buffer.from(analysis.body, 'utf-8');
    const { structure, readings } = encodeStructure(text, formIds);
    const readingBytes = Buffer.from(readings, 'utf-8');
    insertContent.run(id, compress(body), body.length, compress(structure), structure.length, compress(readingBytes), readingBytes.length, source.translation ?? null, source.alignments ? JSON.stringify(source.alignments) : null);
    const edition = text.hiragana;
    if (edition) insertHiragana.run(id, edition.level, edition.minutes, edition.title, edition.excerpt, JSON.stringify(edition.projection));
    manifest[source.uid] = analysis.contentHash;
  });

  for (const [table, column, postings] of [['kanji_postings', 'kanji_id', kanjiPostings], ['vocabulary_postings', 'vocabulary_id', vocabularyPostings]] as const) {
    const insertPosting = database.prepare(`INSERT INTO ${table} (${column}, texts) VALUES (?, ?)`);

    for (const [itemId, entries] of postings) {
      const pairs: [number, number][] = [];

      for (let index = 0; index < entries.length; index += 2) {
        pairs.push([entries[index], entries[index + 1]]);
      }

      insertPosting.run(itemId, compress(encodeCounts(pairs)));
    }
  }

  const categoryCounts = countBy(prepared, text => text.categories.map(({ category }) => category));
  const insertCategoryName = database.prepare('INSERT INTO categories (id, name, text_count) VALUES (?, ?, ?)');

  for (const [category, name] of Object.entries(CATEGORIES)) {
    insertCategoryName.run(category, name, categoryCounts[category] ?? 0);
  }

  const packVersion = `${importDate}.${prepared.length}`;
  const insertMeta = database.prepare('INSERT INTO meta (key, value) VALUES (?, ?)');
  const meta: Record<string, string> = {
    format_version: String(PACK_FORMAT_VERSION),
    pack_version: packVersion,
    built_at: new Date().toISOString(),
    analyzer: ANALYZER_VERSION,
    dictionary: 'IPADIC (via kuromoji) for segmentation and readings; JMdict (EDRDG, CC BY-SA 4.0) for confirmation and glosses',
    difficulty_version: String(DIFFICULTY_VERSION),
    text_count: String(prepared.length),
    level_names: JSON.stringify(LEVEL_NAMES),
  };

  for (const [key, value] of Object.entries(meta)) {
    insertMeta.run(key, value);
  }

  finish();

  // The manifest and the report.
  const manifestPath = join(PACK_DIRECTORY, 'manifest.json');
  const previous = readJson<{ texts?: Record<string, string> }>(manifestPath, {}).texts ?? {};
  const added = Object.keys(manifest).filter(uid => !(uid in previous));
  const changed = Object.keys(manifest).filter(uid => uid in previous && previous[uid] !== manifest[uid]);
  const removed = Object.keys(previous).filter(uid => !(uid in manifest));
  writeFileSync(manifestPath, `${JSON.stringify({ packVersion, formatVersion: PACK_FORMAT_VERSION, texts: manifest }, null, 1)}\n`);

  const authors = new Set(prepared.flatMap(text => text.source.contributors.filter(person => person.role === 'author').map(person => `${text.source.sourceId}:${person.name}`)));
  const furigana = prepared.reduce((totals, text) => {
    for (const [kind, count] of Object.entries(text.analysis.statistics.furiganaBySource)) {
      totals[kind] = (totals[kind] ?? 0) + count;
    }

    totals.unreadKanji = (totals.unreadKanji ?? 0) + text.analysis.statistics.unreadKanji;
    return totals;
  }, {} as Record<string, number>);
  const levelsOf = (filter: (text: PreparedText) => boolean) => countBy(prepared.filter(filter), text => [LEVEL_NAMES[text.difficulty.level]]);
  const assignedAgreement = prepared.filter(text => text.source.assignedLevel !== undefined).map(text => ({
    uid: text.source.uid, assigned: LEVEL_NAMES[text.source.assignedLevel!], estimated: LEVEL_NAMES[text.difficulty.level], score: text.difficulty.score,
  }));

  const report = {
    packVersion,
    packSha256: createHash('sha256').update(readFileSync(PACK_FILE)).digest('hex'),
    builtAt: meta.built_at,
    seconds: Math.round((Date.now() - startedAt) / 1000),
    texts: prepared.length,
    bySource: countBy(prepared, text => [text.source.sourceId]),
    uniqueAuthors: authors.size,
    uniqueAuthorsBySource: countBy([...authors], author => [author.split(':')[0]]),
    byEstimatedLevel: levelsOf(() => true),
    byEstimatedLevelAndSource: Object.fromEntries(sources.map(source => [source.id, levelsOf(text => text.source.sourceId === source.id)])),
    byCategory: Object.fromEntries(Object.entries(categoryCounts).map(([category, count]) => [CATEGORIES[category], count])),
    categoryEvidence: countBy(prepared.flatMap(text => text.categories), ({ evidence }) => [evidence]),
    characters: prepared.reduce((total, text) => total + text.analysis.statistics.characters, 0),
    hiraganaEditions: prepared.filter(text => text.hiragana).length,
    beginnerLongHiragana: prepared.filter(({ hiragana }) => hiragana?.level === 6 && hiragana.minutes >= 15 && hiragana.minutes <= 45).length,
    translatedTexts: prepared.filter(text => text.source.alignments).length,
    vocabularyItems: vocabulary.length,
    kanji: kanjiSymbols.length,
    kanjiOutsideAkarui: kanjiSymbols.filter(symbol => !content.kanjiLevels.has(symbol)).length,
    furigana,
    changesSinceLastBuild: { added: added.length, changed: changed.length, removed: removed.length },
    aozoraCatalogueLeftOut: aozora.catalogueRejections,
    leftOut: countBy(rejected, ({ reason }) => [reason.replace(/ (aozora|akarui)[^ ]*$/u, '').replace(/[:(].*$/u, '').trim()]),
    assignedVersusEstimated: assignedAgreement,
  };

  writeFileSync(join(PACK_DIRECTORY, 'build-report.json'), `${JSON.stringify(report, null, 1)}\n`);
  writeFileSync(join(CACHE_DIRECTORY, 'left-out.json'), JSON.stringify(rejected, null, 1));
  console.log(JSON.stringify({ ...report, assignedVersusEstimated: undefined }, null, 1));
}

if (import.meta.main) {
  await build();
}

