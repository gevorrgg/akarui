/** Common dictionary entries missed by the per-character and example-sentence cutoffs. */
import type { Word } from './types.ts';

/** Greetings use the usually-kana sense (not the written form of a homophone). */
function kana(text: string, ...meanings: string[]): Word {
  return { text, reading: text, markup: text, wordClass: 'noun', meanings, kanjiReadings: {}, sentences: [] };
}

/** Do not guess per-character readings for irregular compounds such as 大人. */
function noun(text: string, reading: string, ...meanings: string[]): Word {
  return { ...kana(text, ...meanings), reading, markup: '{' + text + '|' + reading + '}' };
}

export const FIRST_WORDS = [
  // JMdict 1013100, 1289400, 1612680 (good-night sense), 1612820, 1289480, 1291050, 1270700.
  kana('ようこそ', 'welcome'),
  kana('こんにちは', 'hello', 'good afternoon'),
  kana('おやすみ', 'good night'),
  kana('おはよう', 'good morning'),
  kana('こんばんは', 'good evening'),
  kana('さようなら', 'goodbye', 'farewell'),
  kana('おめでとう', 'congratulations!'),
  // JMdict 1980120, 1027090, 1001130, 2154850.
  kana('アイ', 'eye'),
  kana('エア', 'air'),
  kana('エイ', 'ray (fish)'),
  kana('アイウエア', 'eyewear'),
  // JMdict 1582710, 1414170, 1580640. These are not additional character readings.
  { ...noun('日本', 'にほん', 'Japan'), otherReadings: ['にっぽん'] },
  noun('大人', 'おとな', 'adult', 'grown-up'),
  noun('人', 'ひと', 'person', 'someone'),
];
