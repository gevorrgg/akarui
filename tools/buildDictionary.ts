/**
 * Build the offline lookup supplement from JMdict (EDRDG) without expanding the course.
 * Run `npm run data:dictionary` after the level files and word-index.json are built.
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { ALL_LEVELS, getLevelFileName } from '../engine/content/ContentLibrary.ts';
import type { DictionaryRow, KanjiLevelFile } from '../engine/content/types.ts';
import { toRomaji } from '../engine/core/kana.ts';
import { buildReadingTable, type ReadingTable, toMarkup } from './data/furigana.ts';
import { SourceFiles } from './data/sources.ts';
import { CommonWords } from './data/words.ts';

const projectDirectory = resolve(import.meta.dirname, '..');
const contentDirectory = join(projectDirectory, 'public', 'content');

/** Include the readings hidden from quizzes so they can still help align dictionary furigana. */
function dictionaryReadings(): Map<string, ReadingTable> {
  const tables = new Map<string, ReadingTable>();
  for (const level of ALL_LEVELS) {
    const path = join(contentDirectory, getLevelFileName(level));
    const { characters } = JSON.parse(readFileSync(path, 'utf8')) as KanjiLevelFile;
    for (const kanji of characters) {
      tables.set(kanji.symbol, buildReadingTable({
        ...kanji,
        onReadings: [...kanji.onReadings, ...kanji.rareOnReadings],
        kunReadings: [...kanji.kunReadings, ...kanji.rareKunReadings],
      }));
    }
  }
  return tables;
}

const sources = new SourceFiles(join(projectDirectory, 'tools', '.cache'));
await sources.downloadMissingFiles(['JMdict_e.gz']);
const dictionary = new CommonWords(sources, 'dictionary');
const kanjiWords = dictionary.getKanjiWords(dictionaryReadings());
const candidates = [...kanjiWords.values(), ...dictionary.getKanaWords()];

// A spelling is the persistent card ID. Course entries win, then the most common homograph.
const course = JSON.parse(readFileSync(join(contentDirectory, 'word-index.json'), 'utf8')) as string[][];
const spellings = new Set(course.map(([text]) => text));
const rows: DictionaryRow[] = [];
for (const word of candidates.sort((first, second) => first.rarity - second.rarity)) {
  if (spellings.has(word.text)) continue;
  spellings.add(word.text);
  const row: DictionaryRow = [word.text, word.reading, toRomaji(word.reading), word.meanings, word.wordClass,
    toMarkup(word.segments) || word.text];
  if (word.otherReadings) row[6] = word.otherReadings;
  rows.push(row);
}

writeFileSync(join(contentDirectory, 'dictionary.json'), JSON.stringify(rows));
console.log(`Wrote ${rows.length} supplemental words; ${spellings.size} distinct searchable spellings`);
