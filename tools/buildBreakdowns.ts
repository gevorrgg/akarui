/**
 * Writes public/content/breakdowns.json: the simpler parts each kanji is made of, and a sentence that joins them.
 * The parts come from KanjiVG and, for N5 to N3, from tools/data/kanjiStories.ts. Run after `npm run data`: `npm run breakdowns`.
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import type { BreakdownsFile, Character, IndexFile, KanjiBreakdown, KanjiLevelFile, KanjiPartName } from '../engine/content/types.ts';
import { KANJI_STORIES } from './data/kanjiStories.ts';
import { BARE_STROKES, COMMON_SHAPES, NAMES_BY_RADICAL_SHAPE, PART_NAMES } from './data/partNames.ts';

const CONTENT_DIRECTORY = 'public/content';
const readContent = <Content>(fileName: string) => JSON.parse(readFileSync(join(CONTENT_DIRECTORY, fileName), 'utf8')) as Content;

const allKanji = [5, 4, 3, 2, 1, 0].flatMap(level => readContent<KanjiLevelFile>(`kanji-level-${level}.json`).characters);
const kanjiBySymbol = new Map(allKanji.map(kanji => [kanji.symbol, kanji]));
const { componentNames } = readContent<IndexFile>('index.json');

function namePart(shape: string, chosenName?: string): KanjiPartName {
  const symbol = COMMON_SHAPES[shape] ?? shape;
  const name = chosenName ?? NAMES_BY_RADICAL_SHAPE[shape] ?? PART_NAMES[symbol] ?? componentNames[symbol] ?? '';

  return { symbol, name };
}

/** Many kanji borrow the sound of a part: 泳 is read エイ because 永 is. */
function describeSharedReading(kanji: Character, parts: KanjiPartName[]): string {
  for (const { symbol } of parts) {
    const readingsOfPart = kanjiBySymbol.get(symbol)?.onReadings ?? [];
    const sharedReading = kanji.onReadings.find(reading => readingsOfPart.includes(reading));

    if (sharedReading) {
      return `${symbol} is read ${sharedReading} too.`;
    }
  }

  return '';
}

/** In the levels with stories a kanji without one was left out on purpose: its parts explain nothing. */
function breakDown(kanji: Character): KanjiBreakdown | null {
  const story = KANJI_STORIES.get(kanji.symbol);
  const hasLevelWithStories = kanji.level >= 3;
  const isDividedCleanly = !hasLevelWithStories && kanji.parts.length > 1 && kanji.parts.every(({ component }) => !BARE_STROKES.includes(component));

  if (!story && !isDividedCleanly) {
    return null;
  }

  const parts = story
    ? story.parts.map(({ symbol, name }) => namePart(symbol, name))
    : kanji.parts.map(({ component }) => namePart(component));
  const explanation = [story?.sentence ?? '', describeSharedReading(kanji, parts)].filter(sentence => sentence !== '').join(' ');

  return { parts, explanation };
}

const breakdowns = Object.fromEntries(allKanji.flatMap(kanji => {
  const breakdown = breakDown(kanji);

  return breakdown ? [[kanji.symbol, breakdown]] : [];
}));
const breakdownsFile: BreakdownsFile = { breakdowns };

writeFileSync(join(CONTENT_DIRECTORY, 'breakdowns.json'), JSON.stringify(breakdownsFile));
console.log(`Wrote ${Object.keys(breakdowns).length} breakdowns, ${KANJI_STORIES.size} with a sentence written by hand.`);
