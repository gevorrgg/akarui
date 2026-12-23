/**
 * Cuts Klee One down to the characters the app teaches. For the web app, the first file covers
 * everyday characters and loads at once; the second is only fetched when a rarer kanji appears.
 * The native apps get one TrueType file with every character, which their font systems read.
 *
 *   node tools/buildFont.ts [--source path/to/KleeOne-SemiBold.ttf]
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import subsetFont from 'subset-font';

const FONT_ADDRESS = 'https://github.com/google/fonts/raw/main/ofl/kleeone/KleeOne-SemiBold.ttf';
const PUNCTUATION = '、。「」『』・ー〜！？（）…々〆0123456789 ';

const projectDirectory = resolve(import.meta.dirname, '..');
const contentDirectory = join(projectDirectory, 'public', 'content');
const fontDirectory = join(projectDirectory, 'public', 'fonts');
/** Outside public/, so that the web app does not ship it. */
const nativeFontDirectory = join(projectDirectory, 'apps', 'shared', 'fonts');

async function readSourceFont(): Promise<Buffer> {
  const optionIndex = process.argv.indexOf('--source');

  if (optionIndex >= 0) {
    return readFileSync(process.argv[optionIndex + 1]);
  }

  const cachedFile = join(projectDirectory, 'tools', '.cache', 'KleeOne-SemiBold.ttf');

  if (existsSync(cachedFile)) {
    return readFileSync(cachedFile);
  }

  const response = await fetch(FONT_ADDRESS);

  if (!response.ok) {
    throw new Error(`Could not download the font: ${response.status}`);
  }

  const font = Buffer.from(await response.arrayBuffer());
  mkdirSync(join(projectDirectory, 'tools', '.cache'), { recursive: true });
  writeFileSync(cachedFile, font);

  return font;
}

function collectCharacters(fileNames: string[]): Set<string> {
  const text = fileNames.map(fileName => readFileSync(join(contentDirectory, fileName), 'utf8')).join('');
  const japaneseCharacters = [...text].filter(letter => letter >= '\u2e80');

  return new Set(japaneseCharacters);
}

async function writeSubset(font: Buffer, characters: Iterable<string>, fileName: string): Promise<void> {
  const isForNativeApps = fileName.endsWith('.ttf');
  const targetFormat = isForNativeApps ? 'sfnt' : 'woff2';
  const subset = await subsetFont(font, [...characters].join(''), { targetFormat });
  const directory = isForNativeApps ? nativeFontDirectory : fontDirectory;
  writeFileSync(join(directory, fileName), subset);
  console.log(`${fileName}: ${Math.round(subset.length / 1024)} KB`);
}

const allKana = Array.from({ length: 0x3100 - 0x3041 }, (_, index) => String.fromCharCode(0x3041 + index));
const everyday = new Set([
  ...PUNCTUATION,
  ...allKana,
  ...collectCharacters(['kana.json', 'kanji-level-5.json', 'kanji-level-4.json', 'kanji-level-3.json']),
]);
const all = collectCharacters(['index.json', 'kanji-level-2.json', 'kanji-level-1.json', 'kanji-level-0.json']);
const rare = [...all].filter(character => !everyday.has(character));

const sourceFont = await readSourceFont();
mkdirSync(fontDirectory, { recursive: true });
mkdirSync(nativeFontDirectory, { recursive: true });
await Promise.all([
  writeSubset(sourceFont, everyday, 'klee-everyday.woff2'),
  writeSubset(sourceFont, rare, 'klee-rare.woff2'),
  writeSubset(sourceFont, [...everyday, ...rare], 'klee-one.ttf'),
]);
