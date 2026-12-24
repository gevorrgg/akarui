/**
 * AKARUI's own study content (public/content, built by `npm run data`): the level of each of its 5,000
 * kanji and the words it teaches. The reading library refers to these by symbol and by written form
 * and never copies their meanings or readings.
 */
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { IndexFile, KanjiLevel, KanjiLevelFile } from '../../../engine/content/types.ts';
import { AKARUI_CONTENT_DIRECTORY } from '../paths.ts';

export interface AkaruiContent {
  kanjiLevels: Map<string, KanjiLevel>;
  /** Position in AKARUI's recommended order within all levels, easiest first. */
  kanjiOrder: Map<string, number>;
  wordTexts: Set<string>;
}

const LEVELS: KanjiLevel[] = [5, 4, 3, 2, 1, 0];

export function loadAkaruiContent(): AkaruiContent {
  const index = JSON.parse(readFileSync(join(AKARUI_CONTENT_DIRECTORY, 'index.json'), 'utf-8')) as IndexFile;
  const kanjiLevels = new Map<string, KanjiLevel>();
  const kanjiOrder = new Map<string, number>();
  const wordTexts = new Set<string>();

  for (const level of LEVELS) {
    for (const symbol of index.symbolsByLevel[level]) {
      kanjiLevels.set(symbol, level);
      kanjiOrder.set(symbol, kanjiOrder.size);
    }

    const levelFile = join(AKARUI_CONTENT_DIRECTORY, `kanji-level-${level}.json`);

    if (existsSync(levelFile)) {
      const content = JSON.parse(readFileSync(levelFile, 'utf-8')) as KanjiLevelFile;
      content.words.forEach(word => wordTexts.add(word.text));
    }
  }

  const kanaFile = join(AKARUI_CONTENT_DIRECTORY, 'kana.json');

  if (existsSync(kanaFile)) {
    (JSON.parse(readFileSync(kanaFile, 'utf-8')) as KanjiLevelFile).words.forEach(word => wordTexts.add(word.text));
  }

  return { kanjiLevels, kanjiOrder, wordTexts };
}
