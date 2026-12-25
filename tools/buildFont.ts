/**
 * Cuts Klee One down to the characters the app teaches: one TrueType file with every character, which
 * the apps' font systems read.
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
  const subset = await subsetFont(font, [...characters].join(''), { targetFormat: 'sfnt' });
  writeFileSync(join(nativeFontDirectory, fileName), subset);
  console.log(`${fileName}: ${Math.round(subset.length / 1024)} KB`);
}

const allKana = Array.from({ length: 0x3100 - 0x3041 }, (_, index) => String.fromCharCode(0x3041 + index));
const characters = new Set([
  ...PUNCTUATION,
  ...allKana,
  ...collectCharacters([
    'kana.json', 'kana-words.json', 'index.json', 'breakdowns.json',
    'kanji-level-5.json', 'kanji-level-4.json', 'kanji-level-3.json', 'kanji-level-2.json', 'kanji-level-1.json', 'kanji-level-0.json',
  ]),
]);

const sourceFont = await readSourceFont();
mkdirSync(nativeFontDirectory, { recursive: true });
await writeSubset(sourceFont, characters, 'klee-one.ttf');
