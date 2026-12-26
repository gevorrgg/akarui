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
import { findEnglishStem } from '../engine/core/englishStem.ts';
import { normalizeReading, withoutOkuriganaDot } from '../engine/core/kana.ts';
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
const wordSpellings = new Set<string>();
const matchesByTerm = new Map<string, string>();

/** Prefix keys to keep readings separate from literal glosses and handle words like "constructor". */
function indexTerms(symbol: string, terms: string[]) {
  for (const term of new Set(terms)) {
    matchesByTerm.set(term, (matchesByTerm.get(term) ?? '') + symbol);
  }
}

for (const level of LEVELS) {
  const { characters, words } = JSON.parse(readFileSync(`${CONTENT}/kanji-level-${level}.json`, 'utf8')) as KanjiLevelFile;
  words.forEach(word => wordSpellings.add(word.text));
  const lessonsOfLevel = createLessons(level, characters);
  lessons.push(...lessonsOfLevel);
  index.symbolsByLevel[level] = lessonsOfLevel.map(({ symbols }) => symbols).join('');

  for (const character of characters) {
    meanings[character.symbol] = character.meanings.join('; ');
    const readings = [...character.onReadings, ...character.kunReadings.map(withoutOkuriganaDot)];
    const stems = character.meanings.flatMap(meaning => meaning.toLowerCase().split(/[^a-z]+/).filter(Boolean));
    indexTerms(character.symbol, [
      ...readings.map(reading => 'r:' + normalizeReading(reading)),
      ...character.meanings.map(meaning => 'm:' + meaning),
      ...stems.map(word => 's:' + findEnglishStem(word)),
    ]);
  }
}

index.wordSpellings = [...wordSpellings];
index.characterSearchFile = 'character-search.json';
writeFileSync(`${CONTENT}/${index.characterSearchFile}`, JSON.stringify(Object.fromEntries(matchesByTerm)));

// Keep scoring and custom lessons dynamic. The three-letter index only rules out built-in
// lessons that cannot possibly match, before the much more expensive inflection search.
const searchPrefixes = new Map<string, number[]>();
for (const [order, lesson] of lessons.entries()) {
  const topic = DECK_TOPICS.find(candidate => candidate.id === lesson.topic);
  const fields = [lesson.name, LEVEL_NAMES[lesson.level], topic?.description, ...topic?.related ?? [],
    ...[...lesson.symbols].map(symbol => meanings[symbol])];
  const terms = fields.join(' ').toLowerCase().match(/[a-z]+/gu) ?? [];
  const prefixes = terms.flatMap(term => [term.slice(0, 3), findEnglishStem(term).slice(0, 3)]);
  for (const prefix of new Set(prefixes)) {
    if (prefix.length < 3) continue;
    const candidates = searchPrefixes.get(prefix) ?? [];
    candidates.push(order);
    searchPrefixes.set(prefix, candidates);
  }
}

const library = {
  searchPrefixes: Object.fromEntries(searchPrefixes),
  levels: LEVELS.map(level => ({ level, name: LEVEL_NAMES[level], description: LEVEL_DESCRIPTIONS[level] })),
  topics: DECK_TOPICS.map(({ id, description, related }) => ({ id, description, related })),
  lessons,
  meanings,
};

writeFileSync(`${CONTENT}/decks.json`, JSON.stringify(library));
writeFileSync(`${CONTENT}/index.json`, JSON.stringify(index));
console.log(`Wrote ${lessons.length} lessons of ${Object.keys(meanings).length} kanji`);
