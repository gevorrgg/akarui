/**
 * Builds public/content/kana-words.json, the everyday words written in kana, from the same dictionary and
 * sentences as the rest of the content. It leaves every other content file as it is.
 *
 *   npm run data:everyday
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import type { KanjiLevelFile } from '../engine/content/types.ts';
import { buildEverydayKanaWords } from './data/everydayKanaWords.ts';
import { SourceFiles } from './data/sources.ts';

const projectDirectory = resolve(import.meta.dirname, '..');
const contentDirectory = join(projectDirectory, 'public', 'content');

const sources = new SourceFiles(join(projectDirectory, 'tools', '.cache'));
await sources.downloadMissingFiles(['JMdict_e.gz', 'examples.utf.gz']);

const levelFiles = [5, 4, 3, 2, 1, 0].map(level => {
  return JSON.parse(readFileSync(join(contentDirectory, `kanji-level-${level}.json`), 'utf8')) as KanjiLevelFile;
});
const kanji = new Map(levelFiles.flatMap(file => file.characters).map(character => [character.symbol, character]));
const words = buildEverydayKanaWords(sources, levelFiles.flatMap(file => file.words), kanji);

writeFileSync(join(contentDirectory, 'kana-words.json'), JSON.stringify({ words }));
console.log(`${words.length} everyday kana words, ${words.filter(({ sentences }) => sentences.length > 0).length} with a sentence`);
