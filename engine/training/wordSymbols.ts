import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Word } from '../content/types.ts';
import { isKanji } from '../core/kana.ts';

/**
 * The characters to learn that a word is written with. For a word with kanji only the kanji count. In a
 * kana word きゃ is one character, a small っ stands for つ, and ー, which only lengthens a vowel, is left out.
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

    if (pair.length === 2 && library.has(pair)) {
      symbols.push(pair);
      index += 1;
    } else {
      symbols.push(LARGE_FORMS[letters[index]] ?? letters[index]);
    }
  }

  return [...new Set(symbols)].filter(symbol => symbol !== 'ー' && symbol !== '々');
}

const LARGE_FORMS: Record<string, string> = {
  っ: 'つ', ッ: 'ツ', ぁ: 'あ', ぃ: 'い', ぅ: 'う', ぇ: 'え', ぉ: 'お', ァ: 'ア', ィ: 'イ', ゥ: 'ウ', ェ: 'エ', ォ: 'オ',
};
