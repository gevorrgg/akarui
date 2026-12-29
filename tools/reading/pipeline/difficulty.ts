/**
 * AKARUI's difficulty estimate, version 1. Kanji matter most, but not alone: how rare the words are,
 * how long the sentences run, classical grammar, and length all count. Every measurement is stored
 * with the text, so a later version can re-weigh them without analysing anything again; the version
 * is stored too, and is never presented as an official JLPT classification.
 *
 *   kanji needed      the AKARUI level by which 90% of the kanji in the text are covered   35
 *   kanji density     kanji among Japanese characters                                      10
 *   rare words        content words JMdict does not mark as common                          15
 *   sentence length   average characters per sentence                                       15
 *   literary grammar  classical auxiliaries (ぬ, ず, べし, ごとし…) per 100 content words     12
 *   other grammar     passive, causative, conditional and similar per 100 content words      5
 *   length            from 200 to 30,000 characters, on a log scale                         8
 */
import type { AkaruiContent } from './akaruiContent.ts';
import type { AnalyzedText, ReadingLevel } from './types.ts';

export const DIFFICULTY_VERSION = 1;
const KANJI_COVERAGE = 0.9;

export interface DifficultyEstimate {
  score: number;
  level: ReadingLevel;
  /** 0 no kanji; 1 to 6 the AKARUI levels N5 to beyond N1; 7 kanji AKARUI does not teach. */
  kanjiNeeded: number;
  features: Record<string, number>;
}

function clamp(value: number): number {
  return Math.max(0, Math.min(1, value));
}

/** N5 kanji → 1 … beyond N1 → 6, kanji outside AKARUI's 5,000 → 7. */
function kanjiStep(symbol: string, content: AkaruiContent): number {
  const level = content.kanjiLevels.get(symbol);

  return level === undefined ? 7 : level === 0 ? 6 : 6 - level;
}

export function measureKanjiNeeded(kanjiCounts: Record<string, number>, content: AkaruiContent): number {
  const occurrences = Object.entries(kanjiCounts).map(([symbol, count]) => ({ step: kanjiStep(symbol, content), count }));
  const total = occurrences.reduce((sum, { count }) => sum + count, 0);

  if (total === 0) {
    return 0;
  }

  occurrences.sort((first, second) => first.step - second.step);
  let covered = 0;

  for (const { step, count } of occurrences) {
    covered += count;

    if (covered / total >= KANJI_COVERAGE) {
      return step;
    }
  }

  return occurrences.at(-1)!.step;
}

/** Score bands, fitted so that AKARUI's own texts written for each level mostly fall into it (see the report). */
const LEVEL_BANDS: { below: number; level: ReadingLevel }[] = [
  { below: 12, level: 6 },
  { below: 24, level: 5 },
  { below: 33, level: 4 },
  { below: 42, level: 3 },
  { below: 52, level: 2 },
  { below: 62, level: 1 },
  { below: Infinity, level: 0 },
];

/**
 * A text cannot be much easier than its kanji: with 90% of them at N1, it is not an N5 text. Every
 * text has furigana, so the floor is one level below the kanji rather than the kanji level itself.
 */
const EASIEST_LEVEL_FOR_KANJI: Record<number, ReadingLevel> = { 0: 6, 1: 6, 2: 5, 3: 4, 4: 3, 5: 2, 6: 1, 7: 1 };

export function estimateDifficulty(text: AnalyzedText, content: AkaruiContent): DifficultyEstimate {
  const { statistics } = text;
  const kanjiNeeded = measureKanjiNeeded(text.kanjiCounts, content);
  const density = statistics.japaneseCharacters ? statistics.kanjiCharacters / statistics.japaneseCharacters : 0;
  const per100 = (count: number) => (statistics.contentTokens ? (count * 100) / statistics.contentTokens : 0);
  const literary = per100(statistics.grammar.literary);
  const intermediate = per100(statistics.grammar.intermediate);

  const parts = {
    kanji: 35 * (kanjiNeeded / 7),
    density: 10 * clamp(density / 0.4),
    rareWords: 15 * clamp(statistics.rareWordShare / 0.3),
    sentenceLength: 15 * clamp((statistics.averageSentenceLength - 10) / 50),
    literaryGrammar: 12 * clamp(literary / 4),
    otherGrammar: 5 * clamp(intermediate / 12),
    length: 8 * clamp(Math.log10(Math.max(1, statistics.characters / 200)) / Math.log10(150)),
  };
  const score = Math.round(Object.values(parts).reduce((sum, part) => sum + part, 0) * 10) / 10;
  const byScore = LEVEL_BANDS.find(band => score < band.below)!.level;
  const easiestAllowed = EASIEST_LEVEL_FOR_KANJI[kanjiNeeded];
  // Lower numbers are harder, except that 6 (kana only) is the easiest of all.
  const harder = (first: ReadingLevel, second: ReadingLevel): ReadingLevel => (first === 6 ? second : second === 6 ? first : (Math.min(first, second) as ReadingLevel));

  return {
    score,
    level: harder(byScore, easiestAllowed),
    kanjiNeeded,
    features: {
      kanjiNeeded,
      kanjiDensity: Math.round(density * 1000) / 1000,
      rareWordShare: Math.round(statistics.rareWordShare * 1000) / 1000,
      unknownWordShare: Math.round(statistics.unknownWordShare * 1000) / 1000,
      averageSentenceLength: Math.round(statistics.averageSentenceLength * 10) / 10,
      longSentenceShare: Math.round(statistics.longSentenceShare * 1000) / 1000,
      literaryGrammarPer100: Math.round(literary * 10) / 10,
      otherGrammarPer100: Math.round(intermediate * 10) / 10,
      characters: statistics.characters,
      ...Object.fromEntries(Object.entries(parts).map(([name, value]) => [`part.${name}`, Math.round(value * 10) / 10])),
    },
  };
}

/** Characters a learner at each level reads in a minute, for the reading-time estimate. */
const CHARACTERS_PER_MINUTE: Record<ReadingLevel, number> = { 6: 70, 5: 90, 4: 120, 3: 160, 2: 210, 1: 260, 0: 300 };

export function estimateReadingMinutes(characters: number, level: ReadingLevel): number {
  return Math.max(1, Math.round(characters / CHARACTERS_PER_MINUTE[level]));
}

/**
 * Kana practice removes the cost of decoding kanji. Keep vocabulary, sentence complexity and
 * grammar; the explicit time filter already accounts for the length of the actual kana edition.
 * Never move a work more than two bands, even if its difficulty is dominated by its spelling.
 * The original text's estimate is not changed or presented as a JLPT rating for this edition.
 */
export function practiceLevel(source: DifficultyEstimate): ReadingLevel {
  const burden = ['rareWords', 'sentenceLength', 'literaryGrammar', 'otherGrammar']
    .reduce((sum, name) => sum + source.features['part.' + name], 0);
  const band = LEVEL_BANDS.find(candidate => burden < candidate.below)!.level;
  return Math.min(band, source.level + 2) as ReadingLevel;
}
