/**
 * Writes public/content/decks.json: the lessons, which divide every kanji of each level into small groups
 * (see tools/data/lessons.ts), and the meanings of every kanji, kept once, for searching lessons by them.
 *
 * The lessons are the learning plan, so this also puts the kanji of index.json in the order of the
 * lessons, which is the order in which the engine introduces them. Widget answers and sources
 * are built from the same content, without bundling the full course in the widget.
 *
 *   npm run decks     (after npm run data, or after changing the lessons or topics)
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { findEnglishStem } from '../engine/core/englishStem.ts';
import { normalizeReading, toRomaji, withoutOkuriganaDot } from '../engine/core/kana.ts';
import { ALL_LEVELS, ContentLibrary, getLevelFileName } from '../engine/content/ContentLibrary.ts';
import { DECK_TOPICS } from '../engine/content/deckTopics.ts';
import type { EverydayWordsFile, IndexFile, KanaFile, KanjiLevel, KanjiLevelFile, Lesson } from '../engine/content/types.ts';
import { createLessons } from './data/lessons.ts';
import { createWidgetCatalog } from './data/widgetCards.ts';

const CONTENT = 'public/content';
const LEVEL_NAMES: Record<KanjiLevel, string> = { 5: 'JLPT N5', 4: 'JLPT N4', 3: 'JLPT N3', 2: 'JLPT N2', 1: 'JLPT N1', 0: 'Advanced' };
const LEVEL_DESCRIPTIONS: Record<KanjiLevel, string> = {
  5: 'The first kanji, for everyday basics',
  4: 'Kanji of daily life and simple texts',
  3: 'Kanji for everyday reading and conversation',
  2: 'Kanji of newspapers, work and general writing',
  1: 'The full set for advanced reading',
  0: 'Kanji beyond the JLPT lists: names, literature and rarer words',
};

function readContent(fileName: string): unknown {
  return JSON.parse(readFileSync(`${CONTENT}/${fileName}`, 'utf8'));
}

const index = readContent('index.json') as IndexFile;
const course = new ContentLibrary(async fileName => readContent(fileName));
// Neither pictures nor breakdowns are needed for pronunciation. They may not be built yet.
course.addBasics(readContent('kana.json') as KanaFile, index, readContent('kana-words.json') as EverydayWordsFile, { pictures: {} }, { breakdowns: {} });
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

for (const level of ALL_LEVELS) {
  const levelFile = readContent(getLevelFileName(level)) as KanjiLevelFile;
  const { characters, words } = levelFile;
  words.forEach(word => wordSpellings.add(word.text));
  const lessonsOfLevel = createLessons(level, characters);
  lessons.push(...lessonsOfLevel);
  index.symbolsByLevel[level] = lessonsOfLevel.map(({ symbols }) => symbols).join('');
  course.addLevel(level, levelFile);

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

// Keep examples, stroke models and level files out of the searchable vocabulary catalogue.
const vocabulary = course.getAllWords().map(({ text, reading, otherReadings, meanings }) => {
  const pronunciations = [reading, ...otherReadings ?? []].flatMap(sound => [normalizeReading(sound), toRomaji(sound)]);
  return [text, reading, meanings[0], [text, ...pronunciations, ...meanings].join(' ').toLowerCase()];
});
index.wordSearchFile = 'word-index.json';
writeFileSync(`${CONTENT}/${index.wordSearchFile}`, JSON.stringify(vocabulary));
console.log('Indexed ' + vocabulary.length + ' dictionary words');
index.wordSpellings = [...new Set([...wordSpellings, ...vocabulary.map(row => row[0])])];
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
  levels: ALL_LEVELS.map(level => ({ level, name: LEVEL_NAMES[level], description: LEVEL_DESCRIPTIONS[level] })),
  topics: DECK_TOPICS.map(({ id, description, related }) => ({ id, description, related })),
  lessons,
  meanings,
};

// The Lessons header needs the boundaries, not the names, search terms and glosses.
index.kanjiLessonSizes = lessons.map(lesson => [...lesson.symbols].length);
writeFileSync(`${CONTENT}/decks.json`, JSON.stringify(library));
writeFileSync(`${CONTENT}/widget-cards.json`, JSON.stringify(createWidgetCatalog(course, library.levels)));
index.dictionaryFile = 'dictionary.json';
writeFileSync(`${CONTENT}/index.json`, JSON.stringify(index));
console.log(`Wrote ${lessons.length} lessons of ${Object.keys(meanings).length} kanji`);
