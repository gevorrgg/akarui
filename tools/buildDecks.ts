/**
 * Writes public/content/decks.json: the lessons, which divide every kanji of each level into small groups
 * (see tools/data/lessons.ts), and the meanings of every kanji, kept once, for searching lessons by them.
 *
 * The lessons are the learning plan, so this also puts the kanji of index.json in the order of the
 * lessons, which is the order in which the engine introduces them.
 *
 *   npm run decks     (after npm run data, or after changing the lessons or topics)
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { DECK_TOPICS } from '../engine/content/deckTopics.ts';
import type { IndexFile, KanjiLevel, KanjiLevelFile, Lesson } from '../engine/content/types.ts';
import { createLessons } from './data/lessons.ts';

const CONTENT = 'public/content';
const LEVELS: KanjiLevel[] = [5, 4, 3, 2, 1, 0];
const LEVEL_NAMES: Record<KanjiLevel, string> = { 5: 'JLPT N5', 4: 'JLPT N4', 3: 'JLPT N3', 2: 'JLPT N2', 1: 'JLPT N1', 0: 'Advanced' };
const LEVEL_DESCRIPTIONS: Record<KanjiLevel, string> = {
  5: 'The first kanji, for everyday basics',
  4: 'Kanji of daily life and simple texts',
  3: 'Kanji for everyday reading and conversation',
  2: 'Kanji of newspapers, work and general writing',
  1: 'The full set for advanced reading',
  0: 'Kanji beyond the JLPT lists: names, literature and rarer words',
};

const index = JSON.parse(readFileSync(`${CONTENT}/index.json`, 'utf8')) as IndexFile;
const meanings: Record<string, string> = {};
const lessons: Lesson[] = [];

for (const level of LEVELS) {
  const { characters } = JSON.parse(readFileSync(`${CONTENT}/kanji-level-${level}.json`, 'utf8')) as KanjiLevelFile;
  const lessonsOfLevel = createLessons(level, characters);
  lessons.push(...lessonsOfLevel);
  index.symbolsByLevel[level] = lessonsOfLevel.map(({ symbols }) => symbols).join('');

  for (const character of characters) {
    meanings[character.symbol] = character.meanings.join('; ');
  }
}

const library = {
  levels: LEVELS.map(level => ({ level, name: LEVEL_NAMES[level], description: LEVEL_DESCRIPTIONS[level] })),
  topics: DECK_TOPICS.map(({ id, description, related }) => ({ id, description, related })),
  lessons,
  meanings,
};

writeFileSync(`${CONTENT}/decks.json`, JSON.stringify(library));
writeFileSync(`${CONTENT}/index.json`, JSON.stringify(index));
console.log(`Wrote ${lessons.length} lessons of ${Object.keys(meanings).length} kanji`);
