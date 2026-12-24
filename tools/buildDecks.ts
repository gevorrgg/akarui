/**
 * Writes public/content/decks.json: the built-in decks of the deck library, by topic within each JLPT
 * level, made from the kanji content itself (see engine/content/deckTopics.ts). A topic with many kanji
 * in a level is split into parts of about the same size, none larger than LARGEST_DECK, so that a
 * deck stays small enough to take in at a glance; a whole level is practised from Exercises instead.
 * A deck holds only symbols, so a kanji in many decks is still one character with one progress.
 * The meanings of every kanji are kept once, for searching decks by what their kanji mean.
 *
 *   npm run decks     (after npm run data, or after changing the topics)
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { DECK_TOPICS, LARGEST_DECK, SMALLEST_DECK } from '../engine/content/deckTopics.ts';
import type { Character, IndexFile, KanjiLevel, KanjiLevelFile } from '../engine/content/types.ts';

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

function normalize(meaning: string): string {
  return meaning.toLowerCase().replace(/\(.*?\)/gu, '').replace(/^to /u, '').trim();
}

/**
 * A kanji is in a topic when one of its meanings is a keyword, as a whole: "rice field" makes 田 a
 * field, not food. Only "to " and remarks in brackets are left out.
 */
function isInTopic(character: Character, keywords: Set<string>): boolean {
  return character.meanings.some(meaning => keywords.has(normalize(meaning)));
}

const index = JSON.parse(readFileSync(`${CONTENT}/index.json`, 'utf8')) as IndexFile;
const meanings: Record<string, string> = {};
const decks: { id: string; level: KanjiLevel; topic: string; part: number; parts: number; symbols: string }[] = [];

for (const level of LEVELS) {
  const file = JSON.parse(readFileSync(`${CONTENT}/kanji-level-${level}.json`, 'utf8')) as KanjiLevelFile;
  const bySymbol = new Map(file.characters.map(character => [character.symbol, character]));
  // The recommended order of the level, which is also the order of the deck.
  const characters = [...index.symbolsByLevel[level]].flatMap(symbol => bySymbol.get(symbol) ?? []);

  for (const character of characters) {
    meanings[character.symbol] = character.meanings.join('; ');
  }

  for (const topic of DECK_TOPICS) {
    const keywords = new Set(topic.keywords);
    const symbols = characters.filter(character => isInTopic(character, keywords)).map(character => character.symbol);

    if (symbols.length < SMALLEST_DECK) {
      continue;
    }

    const parts = Math.ceil(symbols.length / LARGEST_DECK);
    const size = Math.ceil(symbols.length / parts);

    for (let part = 1; part <= parts; part += 1) {
      const partSymbols = symbols.slice((part - 1) * size, part * size).join('');
      const id = parts === 1 ? `level-${level}-${topic.id}` : `level-${level}-${topic.id}-${part}`;
      decks.push({ id, level, topic: topic.id, part, parts, symbols: partSymbols });
    }
  }
}

const library = {
  levels: LEVELS.map(level => ({ level, name: LEVEL_NAMES[level], description: LEVEL_DESCRIPTIONS[level] })),
  topics: DECK_TOPICS.map(({ id, name, description, related }) => ({ id, name, description, related })),
  decks,
  meanings,
};

writeFileSync(`${CONTENT}/decks.json`, JSON.stringify(library));
console.log(`Wrote ${CONTENT}/decks.json: ${decks.length} decks of ${Object.keys(meanings).length} kanji`);
