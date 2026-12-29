/**
 * Builds the learning content from open datasets.
 *   npm run data                      downloads into tools/.cache on first use
 *   npm run data -- --sources DIR     uses files that are already there
 */
import { mkdirSync, statSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { ITEM_COUNTS } from '../engine/content/itemCounts.ts';
import type { Character, KanjiLevel, IndexFile, KanjiLevelFile, ReadingKind, Word } from '../engine/content/types.ts';
import { withoutOkuriganaDot } from '../engine/core/kana.ts';
import { COMPONENT_NAMES, LEADING_ON_READINGS, PRIMARY_KUN_READINGS } from './data/curated.ts';
import { chooseExtraCompounds } from './data/elementaryCompounds.ts';
import { buildReadingTable, toMarkup, voiceFirstKana } from './data/furigana.ts';
import { buildKanaContent } from './data/kanaContent.ts';
import { readKanjiDictionary, selectKanji, type DictionaryKanji } from './data/kanjidic.ts';
import { findSentences } from './data/sentences.ts';
import { assignSimilarKanji } from './data/similarity.ts';
import { SourceFiles } from './data/sources.ts';
import { getDrawingFileName, readDrawing } from './data/strokes.ts';
import { CommonWords, type DictionaryWord } from './data/words.ts';

const KANJI_COUNT = 5000;
const WORDS_PER_KANJI = 7;
const WORDS_PER_READING = 4;
const SMALLEST_READING_SHARE = 0.03;
/** On the rarity scale of words.ts, where the commonest words are negative. */
const RAREST_WELL_KNOWN_WORD = 0;
const LEVELS: KanjiLevel[] = [5, 4, 3, 2, 1, 0];

const projectDirectory = resolve(import.meta.dirname, '..');
const outputDirectory = join(projectDirectory, 'public', 'content');

function getSourceDirectory(): string {
  const optionIndex = process.argv.indexOf('--sources');

  return optionIndex >= 0 ? resolve(process.argv[optionIndex + 1]) : join(projectDirectory, 'tools', '.cache');
}

/** び next to ひ is only a sound change, not a reading to learn. */
function removeVoicedDuplicates(readings: string[]): string[] {
  return readings.filter(reading => !readings.some(other => voiceFirstKana(other) === reading));
}

type ReadingUse = Map<string, number>;

/** How much common vocabulary uses each reading of each kanji; frequent words weigh more. */
function measureReadingUse(words: Iterable<DictionaryWord>): Map<string, ReadingUse> {
  const useByKanji = new Map<string, ReadingUse>();

  for (const word of words) {
    const weight = 1 / (3 + Math.max(0, word.rarity + 14));

    for (const { text, source } of word.segments) {
      if (source === null) {
        continue;
      }

      const use = useByKanji.get(text) ?? new Map<string, number>();
      use.set(source, (use.get(source) ?? 0) + weight);
      useByKanji.set(text, use);
    }
  }

  return useByKanji;
}

/** Orders readings by real use and sets aside those that common words never use. */
function sortReadings(kanji: Character, use: ReadingUse, words: Map<string, DictionaryWord>): void {
  const totalUse = [...use.values()].reduce((total, weight) => total + weight, 0);
  const primaryKun = PRIMARY_KUN_READINGS.get(kanji.symbol);
  const leadingOn = LEADING_ON_READINGS.get(kanji.symbol);

  /** おお.きい stands for the word 大きい, and はな for the word 花. A bare おお is not a word. */
  function findWordForReading(reading: string): DictionaryWord | undefined {
    const [stem, okurigana = ''] = reading.split('.');
    const word = words.get(kanji.symbol + okurigana);

    return word?.reading === stem + okurigana ? word : undefined;
  }

  function isWellKnownWord(reading: string): boolean {
    const word = findWordForReading(reading);

    return word !== undefined && word.rarity <= RAREST_WELL_KNOWN_WORD;
  }

  function isChosenByHand(reading: string): boolean {
    return reading === primaryKun || reading === leadingOn;
  }

  function isTaughtReading(reading: string): boolean {
    const share = (use.get(reading) ?? 0) / totalUse;

    return share >= SMALLEST_READING_SHARE || isChosenByHand(reading) || isWellKnownWord(reading);
  }

  function getTeachingPriority(reading: string): number {
    if (isChosenByHand(reading)) {
      return 0;
    }

    return findWordForReading(reading) ? 1 : 2;
  }

  function split(readings: string[]): { common: string[]; rare: string[] } {
    const byUse = readings.toSorted((first, second) => (use.get(second) ?? 0) - (use.get(first) ?? 0));

    if (totalUse === 0) {
      return { common: byUse.slice(0, 3), rare: [] };
    }

    const common = byUse.filter(isTaughtReading);
    const primaryFirst = common.toSorted((first, second) => getTeachingPriority(first) - getTeachingPriority(second));
    const rare = byUse.filter(reading => !common.includes(reading));

    return { common: primaryFirst.slice(0, 6), rare: rare.slice(0, 4) };
  }

  const on = split(kanji.onReadings);
  const kun = split(kanji.kunReadings);
  const hasCommonReading = on.common.length + kun.common.length > 0;

  kanji.onReadings = hasCommonReading ? on.common : on.rare;
  kanji.kunReadings = hasCommonReading ? kun.common : kun.rare;
  kanji.rareOnReadings = hasCommonReading ? on.rare : [];
  kanji.rareKunReadings = hasCommonReading ? kun.rare : [];

  if (leadingOn) {
    kanji.leadingReading = 'on';
  } else if (primaryKun) {
    kanji.leadingReading = 'kun';
  }
}

function getWordLevel(text: string, kanji: Map<string, Character>): KanjiLevel {
  const levels = [...text].flatMap(letter => kanji.get(letter)?.level ?? []);

  return Math.min(...levels) as KanjiLevel;
}

/** The most useful words for a kanji: common, at its level, and spread over its readings. */
function chooseWords(kanji: Character, candidates: DictionaryWord[], allKanji: Map<string, Character>): DictionaryWord[] {
  function rank(word: DictionaryWord): number {
    const levelsAbove = Math.max(0, kanji.level - getWordLevel(word.text, allKanji));
    const isIrregular = word.segments.some(segment => segment.kind === 'irregular');
    const isLong = word.text.length > 3;

    return levelsAbove * 9 + word.rarity / 2 + (isIrregular ? 6 : 0) + (isLong ? 2 : 0);
  }

  const ranked = candidates.toSorted((first, second) => rank(first) - rank(second));
  const countByReading = new Map<string | null, number>();
  const chosen: DictionaryWord[] = [];

  for (const word of ranked) {
    const reading = word.segments.find(segment => segment.text === kanji.symbol)?.source ?? null;
    const readingCount = countByReading.get(reading) ?? 0;
    const hasRoom = chosen.length < WORDS_PER_KANJI && readingCount < WORDS_PER_READING;

    if (hasRoom) {
      countByReading.set(reading, readingCount + 1);
      chosen.push(word);
    }
  }

  return chosen;
}

function toContentWord(word: DictionaryWord, sentences: Word['sentences']): Word {
  const kanjiReadings: Word['kanjiReadings'] = {};
  const count = ITEM_COUNTS.find(entry => entry.text === word.text && entry.reading === word.reading);

  for (const { text, kind, source } of word.segments) {
    const isRegularReading = kind === 'on' || kind === 'kun';

    if (isRegularReading && source) {
      kanjiReadings[text] = { kind: kind as ReadingKind, reading: source };
    }
  }

  return {
    text: word.text,
    reading: word.reading,
    meanings: count ? [count.meaning] : word.meanings,
    markup: toMarkup(word.segments),
    wordClass: word.wordClass,
    kanjiReadings,
    sentences,
  };
}

function writeContent(fileName: string, content: unknown): void {
  const path = join(outputDirectory, fileName);
  writeFileSync(path, JSON.stringify(content));
  const sizeInKilobytes = Math.round(statSync(path).size / 1024);
  console.log(`${String(sizeInKilobytes).padStart(6)} KB  ${fileName}`);
}

function toPlainCharacter({ shapePattern: _, ...character }: DictionaryKanji): Character {
  return character;
}

async function buildContent(): Promise<void> {
  const sources = new SourceFiles(getSourceDirectory());
  await sources.downloadMissingFiles();

  const drawings = sources.readStrokeDrawings();
  const commonWords = new CommonWords(sources);
  const drawableKanji = readKanjiDictionary(sources).filter(kanji => drawings.has(getDrawingFileName(kanji.symbol)));
  const allKanji = selectKanji(drawableKanji, commonWords.countKanjiUses(), KANJI_COUNT);
  const kanjiBySymbol = new Map<string, Character>(allKanji.map(kanji => [kanji.symbol, kanji]));
  const strokes = new Map<string, string[]>();

  for (const kanji of allKanji) {
    const drawing = readDrawing(kanji.symbol, drawings.get(getDrawingFileName(kanji.symbol))!);
    strokes.set(kanji.symbol, drawing.strokePaths);
    kanji.strokeCount = drawing.strokePaths.length;
    kanji.components = drawing.components;
    kanji.parts = drawing.parts;
    kanji.phoneticComponent = drawing.phoneticComponent;
    kanji.kunReadings = removeVoicedDuplicates(kanji.kunReadings);
  }

  assignSimilarKanji(allKanji, sources);

  const readingTables = new Map(allKanji.map(kanji => [kanji.symbol, buildReadingTable(kanji)]));
  const kanjiWords = commonWords.getKanjiWords(readingTables);
  const readingUse = measureReadingUse(kanjiWords.values());
  const wordsByKanji = Map.groupBy(
    [...kanjiWords.values()].flatMap(word => [...new Set(word.text)].map(letter => ({ letter, word }))),
    ({ letter }) => letter,
  );
  const chosenWords = new Map<string, DictionaryWord>();

  for (const kanji of allKanji) {
    sortReadings(kanji, readingUse.get(kanji.symbol) ?? new Map(), kanjiWords);
    const candidates = (wordsByKanji.get(kanji.symbol) ?? []).map(({ word }) => word);
    const usefulWords = chooseWords(kanji, candidates, kanjiBySymbol);
    const words = [...usefulWords, ...chooseExtraCompounds(candidates, usefulWords, kanjiBySymbol)];
    kanji.wordTexts = words.map(word => word.text);
    words.forEach(word => chosenWords.set(word.text, word));
  }

  const sentences = findSentences(sources, kanjiWords, kanjiBySymbol);
  const contentWords = [...chosenWords.values()].map(word => toContentWord(word, sentences.get(word.text) ?? []));

  mkdirSync(outputDirectory, { recursive: true });

  const symbolsByLevel: Partial<IndexFile['symbolsByLevel']> = {};

  for (const level of LEVELS) {
    const levelKanji = allKanji.filter(kanji => kanji.level === level);
    const teachingOrder = levelKanji.toSorted((first, second) => {
      const gradeDifference = (first.schoolGrade || 99) - (second.schoolGrade || 99);
      return gradeDifference || first.frequencyRank - second.frequencyRank;
    });

    symbolsByLevel[level] = teachingOrder.map(kanji => kanji.symbol).join('');

    const file: KanjiLevelFile = {
      characters: teachingOrder.map(toPlainCharacter),
      strokes: Object.fromEntries(teachingOrder.map(kanji => [kanji.symbol, strokes.get(kanji.symbol)!])),
      words: contentWords.filter(word => getWordLevel(word.text, kanjiBySymbol) === level),
    };
    writeContent(`kanji-level-${level}.json`, file);
  }

  const kana = buildKanaContent(drawings, commonWords.getKanaWords());
  writeContent('kana.json', kana);

  const componentNames = Object.fromEntries(COMPONENT_NAMES);

  for (const component of allKanji.flatMap(kanji => [...kanji.components, kanji.radical])) {
    componentNames[component] ??= kanjiBySymbol.get(component)?.meanings[0] ?? '';
  }

  writeContent('index.json', { componentNames, symbolsByLevel });

  const sentenceCount = contentWords.reduce((total, word) => total + word.sentences.length, 0);
  console.log(`${allKanji.length} kanji, ${contentWords.length} words, ${sentenceCount} sentences`);
  console.log(`${kana.characters.length} kana, ${kana.words.length} kana words`);

  const withoutReading = allKanji.filter(kanji => [...kanji.onReadings, ...kanji.kunReadings].map(withoutOkuriganaDot).length === 0);

  if (withoutReading.length > 0) {
    throw new Error(`Kanji without a reading: ${withoutReading.map(kanji => kanji.symbol).join('')}`);
  }
}

await buildContent();
