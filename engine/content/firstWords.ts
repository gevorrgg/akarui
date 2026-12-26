/** Dictionary spellings for Words before the second row. These are not extra characters or example sentences. */
import type { Word } from './types.ts';

function noun(text: string, ...meanings: string[]): Word {
  return { text, reading: text, markup: text, wordClass: 'noun', meanings, kanjiReadings: {}, sentences: [] };
}

/**
 * Hiragana spellings use the readings and glosses of 愛, 家, 上 and 青 in the bundled JMdict vocabulary.
 * Katakana: JMdict entries 1980120, 1027090, 1001130 and 2154850. These are genuine katakana
 * words, not the same hiragana nouns mechanically converted to the other alphabet.
 */
export const FIRST_WORDS = [
  noun('あい', 'love', 'affection', 'care'),
  noun('いえ', 'house', 'residence', 'dwelling'),
  noun('うえ', 'above', 'over', 'up'),
  noun('あお', 'blue', 'azure'),
  noun('アイ', 'eye'),
  noun('エア', 'air'),
  noun('エイ', 'ray (fish)'),
  noun('アイウエア', 'eyewear'),
];
