/**
 * The commonest words that are normally written in kana, such as これ, とても and テレビ. The dictionary has
 * no useful frequency for them, so they are counted in the example sentences.
 */
import { parseFurigana } from '../../engine/content/furiganaMarkup.ts';
import type { Character, Word } from '../../engine/content/types.ts';
import { EVERYDAY_WORD_SENSES, UNSUITABLE_EVERYDAY_WORDS } from './curated.ts';
import { findKanaWordSentences, listIndexedWords } from './sentences.ts';
import { readTags, splitElements, type SourceFiles } from './sources.ts';
import { getWordClass, LONGEST_MEANING, UNSUITABLE_TOPIC, UNSUITABLE_USAGE, type DictionaryWord } from './words.ts';

const HIRAGANA_WORD_COUNT = 200;
const KATAKANA_WORD_COUNT = 100;
/** Loanwords are often guessed from English, so two hiragana words come before each of them. */
const HIRAGANA_WORDS_PER_KATAKANA_WORD = 2;

const HIRAGANA_WORD = /^[ぁ-ゖー]{2,7}$/;
const KATAKANA_WORD = /^[ァ-ヶー]{2,8}$/;
/** Particles, endings and set phrases are grammar. Asking for their "meaning" would teach little. */
const GRAMMAR = /<pos>&(prt|aux|aux-v|aux-adj|cop|exp|suf|pref|n-suf|n-pref|ctr);/;

interface DictionaryEntry {
  kanjiForms: string[];
  word: Word;
  isGrammar: boolean;
}

function readEntry(entry: string): DictionaryEntry | null {
  const kanjiForms = splitElements(entry, 'k_ele').flatMap(element => readTags(element, 'keb'));
  const [firstReading] = splitElements(entry, 'r_ele');
  const [firstSense, ...otherSenses] = splitElements(entry, 'sense');
  const [text] = readTags(firstReading, 'reb');
  const usualSense = [firstSense, ...otherSenses][EVERYDAY_WORD_SENSES[text] ?? 0] ?? firstSense;

  const isWrittenInKana = kanjiForms.length === 0 || firstSense.includes('&uk;');
  const isCommon = readTags(firstReading, 're_pri').length > 0;
  const isKanaOnly = HIRAGANA_WORD.test(text) || KATAKANA_WORD.test(text);
  const meanings = readTags(usualSense, 'gloss').filter(gloss => gloss.length < LONGEST_MEANING).slice(0, 3);
  const isProperName = /^[A-Z]/.test(meanings[0] ?? '');
  const isSuitable = !UNSUITABLE_EVERYDAY_WORDS.has(text) && !UNSUITABLE_USAGE.test(firstSense) && !UNSUITABLE_TOPIC.test(meanings.join(' ')) && !isProperName;

  if (!isWrittenInKana || !isCommon || !isKanaOnly || !isSuitable || meanings.length === 0) {
    return null;
  }

  const word: Word = { text, reading: text, meanings, wordClass: getWordClass(usualSense), markup: text, kanjiReadings: {}, sentences: [] };

  return { kanjiForms, word, isGrammar: GRAMMAR.test(firstSense) };
}

/** Counts each entry by how often the sentences use it in kana. */
function countUses(sources: SourceFiles, entries: DictionaryEntry[]): Map<DictionaryEntry, number> {
  const entriesByForm = new Map<string, DictionaryEntry[]>();

  for (const entry of entries) {
    for (const form of [entry.word.text, ...entry.kanjiForms]) {
      entriesByForm.set(form, [...entriesByForm.get(form) ?? [], entry]);
    }
  }

  const uses = new Map<DictionaryEntry, number>();

  for (const { headword, reading, form } of listIndexedWords(sources)) {
    const isWrittenInKana = /^[ぁ-ヿ]+$/.test(form);
    const matching = (entriesByForm.get(headword) ?? []).filter(({ word }) => reading === null || word.text === reading);
    // A kana headword that is also a particle, such as でも or から, cannot be told apart.
    const isUnclear = matching.some(entry => entry.isGrammar);

    if (isWrittenInKana && matching.length > 0 && !isUnclear) {
      uses.set(matching[0], (uses.get(matching[0]) ?? 0) + 1);
    }
  }

  return uses;
}

function interleave(hiragana: Word[], katakana: Word[]): Word[] {
  const ordered: Word[] = [];

  for (let index = 0; index < Math.max(hiragana.length / HIRAGANA_WORDS_PER_KATAKANA_WORD, katakana.length); index++) {
    const start = index * HIRAGANA_WORDS_PER_KATAKANA_WORD;
    ordered.push(...hiragana.slice(start, start + HIRAGANA_WORDS_PER_KATAKANA_WORD), ...katakana.slice(index, index + 1));
  }

  return ordered;
}

/**
 * @param kanjiWords The words the app already has, for the furigana of the sentences.
 * @returns The words in the order to learn them, with example sentences.
 */
export function buildEverydayKanaWords(sources: SourceFiles, kanjiWords: Word[], kanji: Map<string, Character>): Word[] {
  const entries = splitElements(sources.readCompressedText('JMdict_e.gz'), 'entry').flatMap(entry => readEntry(entry) ?? []);
  const commonestFirst = [...countUses(sources, entries)].sort(([, first], [, second]) => second - first).map(([{ word }]) => word);
  const words = [...new Map(commonestFirst.toReversed().map(word => [word.text, word])).values()].toReversed();

  const hiraganaWords = words.filter(({ text }) => HIRAGANA_WORD.test(text)).slice(0, HIRAGANA_WORD_COUNT);
  const katakanaWords = words.filter(({ text }) => KATAKANA_WORD.test(text)).slice(0, KATAKANA_WORD_COUNT);
  const chosen = interleave(hiraganaWords, katakanaWords);

  const sentences = findKanaWordSentences(sources, new Map(kanjiWords.map(word => [word.text, toDictionaryWord(word)])), chosen, kanji);

  return chosen.map(word => ({ ...word, sentences: sentences.get(word.text) ?? [] }));
}

function toDictionaryWord(word: Word): DictionaryWord {
  const segments = parseFurigana(word.markup).map(({ text, reading }) => ({ text, reading, kind: null, source: null }));

  return { ...word, segments, rarity: 0 };
}
