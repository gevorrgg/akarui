import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Word } from '../content/types.ts';
import { isKanji, toRomaji } from '../core/kana.ts';

/**
 * The characters to learn that a word is written with. For a word with kanji only the kanji count. In a
 * kana word きゃ is one character, a small っ requires つ and a long vowel requires its underlying vowel.
 */
export function listSymbolsInWord(library: ContentLibrary, word: Word): string[] {
  const letters = [...word.text];
  const kanji = letters.filter(isKanji);

  if (kanji.length > 0) {
    return [...new Set(kanji)].filter(symbol => library.has(symbol));
  }

  return listSpellingSymbols(library, word.text);
}

/** Unlike scheduling, readability also requires the kana in a mixed spelling, including contracted sounds. */
export function listSpellingSymbols(library: ContentLibrary, spelling: string): string[] {
  const letters = [...spelling];
  const symbols: string[] = [];

  for (let index = 0; index < letters.length; index++) {
    const pair = letters[index] + (letters[index + 1] ?? '');

    if (letters[index] === 'ー') {
      // Use the whole preceding sound: ジュ in ジュース ends in u, whereas the isolated
      // small ュ has no reading of its own. Keep invalid sequences unavailable.
      const previous = symbols.at(-1) ?? '';
      const vowel = toRomaji(previous).at(-1);
      const alphabet = /[ァ-ヺ]/u.test(previous) ? 'アイウエオ' : 'あいうえお';
      symbols.push(vowel ? alphabet['aiueo'.indexOf(vowel)] ?? 'ー' : 'ー');
    } else if (pair.length === 2 && library.has(pair)) {
      symbols.push(pair);
      index += 1;
    } else {
      symbols.push(LARGE_FORMS[letters[index]] ?? letters[index]);
    }
  }

  return [...new Set(symbols)].filter(symbol => symbol !== '々');
}

const LARGE_FORMS: Record<string, string> = {
  ゃ: 'や', ゅ: 'ゆ', ょ: 'よ', ャ: 'ヤ', ュ: 'ユ', ョ: 'ヨ',
  っ: 'つ', ッ: 'ツ', ぁ: 'あ', ぃ: 'い', ぅ: 'う', ぇ: 'え', ぉ: 'お', ァ: 'ア', ィ: 'イ', ゥ: 'ウ', ェ: 'エ', ォ: 'オ',
};
