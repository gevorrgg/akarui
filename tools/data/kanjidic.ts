import type { Character, KanjiLevel } from '../../engine/content/types.ts';
import { readTags, splitElements, type SourceFiles } from './sources.ts';
import { CLEARER_MEANINGS, MISSING_JLPT_LEVELS } from './curated.ts';

export interface DictionaryKanji extends Character {
  shapePattern: string;
}

const UNHELPFUL_MEANING = /radical|\(kokuji\)|counter for/;
const NO_FREQUENCY_RANK = 9999;

function readReadings(entry: string, type: string): string[] {
  const matches = entry.matchAll(new RegExp(`<reading r_type="${type}"[^>]*>([^<]+)</reading>`, 'g'));
  const readings = [...matches].map(match => match[1].replace(/^-|-$/g, ''));

  return [...new Set(readings)];
}

function readMeanings(symbol: string, entry: string): string[] {
  const clearerMeaning = CLEARER_MEANINGS.get(symbol);

  if (clearerMeaning) {
    return clearerMeaning.split('/');
  }

  const englishMeanings = [...entry.matchAll(/<meaning>([^<]+)<\/meaning>/g)].map(match => match[1]);
  const helpfulMeanings = englishMeanings.filter(meaning => !UNHELPFUL_MEANING.test(meaning));
  const meanings = helpfulMeanings.length > 0 ? helpfulMeanings : englishMeanings;

  return meanings.slice(0, 4);
}

/** Unicode lists the 214 classical radicals in order; normalising gives the everyday character. */
function getRadicalSymbol(radicalNumber: number): string {
  const firstRadicalCodePoint = 0x2f00;

  return String.fromCodePoint(firstRadicalCodePoint + radicalNumber - 1).normalize('NFKC');
}

export function readKanjiDictionary(sources: SourceFiles): DictionaryKanji[] {
  const jlptLevels = JSON.parse(sources.readBytes('kanji.json').toString('utf8')) as Record<string, { jlpt_new: KanjiLevel | null }>;
  const entries = splitElements(sources.readCompressedText('kanjidic2.xml.gz'), 'character');

  return entries.map(entry => {
    const [symbol] = readTags(entry, 'literal');
    const radicalNumber = Number(entry.match(/rad_type="classical">(\d+)</)?.[1] ?? 1);
    const listedLevel = jlptLevels[symbol]?.jlpt_new;
    const addedLevel = Number(MISSING_JLPT_LEVELS.get(symbol) ?? 0) as KanjiLevel;
    const [grade] = readTags(entry, 'grade');
    const [frequency] = readTags(entry, 'freq');
    const [strokeCount] = readTags(entry, 'stroke_count');

    return {
      symbol,
      script: 'kanji',
      meanings: readMeanings(symbol, entry),
      onReadings: readReadings(entry, 'ja_on'),
      kunReadings: readReadings(entry, 'ja_kun'),
      rareOnReadings: [],
      rareKunReadings: [],
      strokeCount: Number(strokeCount),
      similar: [],
      wordTexts: [],
      level: listedLevel ?? addedLevel,
      schoolGrade: Number(grade ?? 0),
      frequencyRank: Number(frequency ?? NO_FREQUENCY_RANK),
      radical: getRadicalSymbol(radicalNumber),
      components: [],
      parts: [],
      phoneticComponent: '',
      romaji: '',
      kanaGroup: 'basic',
      shapePattern: entry.match(/qc_type="skip">([\d-]+)</)?.[1] ?? '',
    };
  });
}

/** JLPT kanji first, then school and name kanji, then by how often they are printed or used in words. */
export function selectKanji(dictionary: DictionaryKanji[], usesInWords: Map<string, number>, totalCount: number): DictionaryKanji[] {
  const teachable = dictionary.filter(kanji => {
    const hasReading = kanji.onReadings.length + kanji.kunReadings.length > 0;
    const hasMeaning = kanji.meanings.length > 0;

    return hasReading && hasMeaning;
  });

  function getPriorityGroup(kanji: DictionaryKanji): number {
    if (kanji.level > 0) {
      return 0;
    }

    if (kanji.schoolGrade > 0) {
      return 1;
    }

    return 2;
  }

  const byPriority = teachable.toSorted((first, second) => {
    const groupDifference = getPriorityGroup(first) - getPriorityGroup(second);

    if (groupDifference !== 0) {
      return groupDifference;
    }

    const useDifference = (usesInWords.get(second.symbol) ?? 0) - (usesInWords.get(first.symbol) ?? 0);

    return useDifference || first.frequencyRank - second.frequencyRank;
  });

  return byPriority.slice(0, totalCount);
}
