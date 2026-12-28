/** Select a small, learnable set before generating any questions or changing progress. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { FIRST_WORDS } from '../content/firstWords.ts';
import { findKanaRow } from '../content/kanaRows.ts';
import type { Script, Word } from '../content/types.ts';
import { isKanji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordReview } from '../core/LearnedWords.ts';
import { isDue } from '../core/memory.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { listSpellingSymbols } from './wordSymbols.ts';

export type WordSkill = WordReview['tested'];
export const WORD_SKILLS: WordSkill[] = ['meaning', 'reading', 'listening', 'recall', 'writing'];
const MISSED_WORD_PRIORITY = 3;

export interface PracticeWord {
  word: Word;
  script: Script;
  /** In spelling order, including repetitions. A combined sound is never split into two tiles. */
  parts: string[];
  /** The distinct characters that must be familiar before the word can be shown. */
  symbols: string[];
}

/** The dictionary sense still has its own reading and memory. Seeing the
 * bare sign again, however, is not an introduction to using it in context.
 */
export function isStandaloneKanji(target: PracticeWord): boolean {
  return target.script === 'kanji' && target.parts.length === 1;
}

function splitSpelling(text: string): string[] {
  const parts: string[] = [];
  for (let index = 0; index < text.length; index++) {
    const pair = text.slice(index, index + 2);
    if (pair.length === 2 && findKanaRow(pair)) {
      parts.push(pair);
      index++;
    } else {
      parts.push(text[index]);
    }
  }

  return parts;
}

/** Do not silently drop an unknown kanji, an unfamiliar ending, or the second half of a glide. */
export function asPracticeWord(library: ContentLibrary, learner: Learner, word: Word, explicit = false): PracticeWord | undefined {
  const { text, reading, meanings } = word;
  if (!text || !reading || !meanings[0]) {
    return undefined;
  }

  const script: Script = [...text].some(isKanji) ? 'kanji' : /[ァ-ヺ]/u.test(text) ? 'katakana' : 'hiragana';
  const inScript = script === 'katakana' ? /^[ァ-ヺー]+$/u : /^[ぁ-ゖー]+$/u;
  const parts = splitSpelling(text);
  if (script !== 'kanji' && (!inScript.test(text) || !inScript.test(reading))) {
    return undefined;
  }

  const symbols = listSpellingSymbols(library, text);
  const familiar = symbols.every(symbol => {
    const character = library.find(symbol);
    return character && learner.isIntroduced(symbol) && (character.script === script || (script === 'kanji' && character.script === 'hiragana'));
  });

  // A deliberate collection drill may introduce an unfamiliar word. Its card is still
  // mandatory, and the word-only answer path never creates memories for its spelling.
  const anchor = symbols.find(isKanji) ?? symbols[0];
  const hasAnchor = Boolean(anchor && library.has(anchor));
  if (!hasAnchor || (!explicit && !familiar)) {
    return undefined;
  }

  return { word, script, symbols, parts };
}

/** Reading and corrections may name their own words. Keep one script and the supplied order. */
export function requestedPracticeWords(library: ContentLibrary, learner: Learner, texts: string[]): PracticeWord[] {
  const chosen: PracticeWord[] = [];
  for (const text of new Set(texts)) {
    const entry = library.findWord(text);
    const candidate = entry && asPracticeWord(library, learner, entry);
    if (candidate && (!chosen.length || candidate.script === chosen[0].script)) {
      chosen.push(candidate);
    }
  }

  return chosen;
}

/** An example from the dictionary is optional. Never show a foreign alphabet or a new sign in it. */
export function introductoryWord({ word, script }: PracticeWord, learner: Learner): Word {
  const sentence = word.sentences.find(({ markup, translation }) => {
    const written = markup.replace(/\{([^|]+)\|[^}]+\}/gu, '$1').replace(/[^ぁ-ゖァ-ヺ一-鿿ー]/gu, '');
    const foreign = script === 'katakana' ? /[ぁ-ゖ一-鿿]/u : script === 'hiragana' ? /[ァ-ヺ一-鿿]/u : /[ァ-ヺ]/u;
    return !foreign.test(markup + translation) && splitSpelling(written).every(symbol => symbol === 'ー' || learner.isIntroduced(symbol));
  });

  return { ...word, sentences: sentence ? [sentence] : [] };
}

/** Per-character word lists and the everyday list are already ordered by dictionary frequency. */
export function vocabulary(library: ContentLibrary, learner: Learner, script: Script, options: TrainingOptions): Map<string, number> {
  const ranks = new Map<string, number>();
  const add = (text: string, rank: number) => ranks.set(text, Math.min(rank, ranks.get(text) ?? Infinity));
  const levels = options.onlyLevel === undefined ? learner.settings.study.levels : [options.onlyLevel];
  if (script !== 'kanji') {
    FIRST_WORDS.forEach((word, order) => add(word.text, order));
    library.everydayWords.forEach((word, order) => add(word.text, 10 + order));
  }

  for (const symbol of learner.introducedSymbols) {
    const character = library.find(symbol);
    if (!character || character.script !== script || (options.onlyLevel !== undefined && !levels.includes(character.level))) {
      continue;
    }
    library.getWordsFor(symbol).forEach((word, order) => add(word.text, 5 + order));
  }

  return ranks;
}

/** Return the weakest skill with an outstanding review first. The caller can remove unavailable modes. */
export function reviewPriority({ word, symbols }: PracticeWord, skill: WordSkill, options: TrainingOptions, now: number): number {
  const { learner, hasAudio } = options;
  const memory = learner.getWordProgress(word.text)?.[skill];
  if (!memory || (skill === 'listening' && !hasAudio)) {
    return 0;
  }

  const due = isDue(memory, learner.getReviewPolicy(symbols, word.text), now);
  return (due ? 4 : 0) + (memory.wasLastAnswerCorrect ? 0 : MISSED_WORD_PRIORITY) + memory.lapseCount / memory.reviewCount;
}

/** A personal collection may span scripts. Each prompt draws distractors only from its own
 * script. Prefer real outstanding work and rotate equal-priority targets across short drills.
 */
export function collectionWords(options: TrainingOptions, texts: string[], count: number): PracticeWord[] {
  const { learner, library, random } = options;
  const now = (options.getNow ?? Date.now)();
  const ranked = random.shuffle(texts).flatMap(text => {
    const word = library.findWord(text);
    const target = word && asPracticeWord(library, learner, word, true);
    if (!target) return [];
    const priority = Math.max(...WORD_SKILLS.map(skill => reviewPriority(target, skill, options, now)));
    return [{ target, priority }];
  });
  return ranked.sort((first, second) => second.priority - first.priority).slice(0, count).map(({ target }) => target);
}

/** Due and missed words outweigh new material. Among new words prefer recently met signs and common words. */
export function choosePracticeWords(options: TrainingOptions, count: number, texts?: string[]): PracticeWord[] {
  const { library, learner } = options;
  if (texts) {
    return requestedPracticeWords(library, learner, texts);
  }

  const { script, levels } = learner.settings.study;
  const selectedScript = options.onlyLevel === undefined ? script : 'kanji';
  const now = (options.getNow ?? Date.now)();
  const activeLevels = options.onlyLevel === undefined ? levels : [options.onlyLevel];
  const ranks = vocabulary(library, learner, selectedScript, options);
  const recent = learner.introducedSymbols.filter(symbol => library.find(symbol)?.script === selectedScript)
    .sort((first, second) => learner.getProgress(second)!.introducedAt - learner.getProgress(first)!.introducedAt);
  const mostRecent = new Set(recent.slice(0, 10));
  const candidates: { candidate: PracticeWord; tier: number; score: number }[] = [];

  for (const [text, rank] of ranks) {
    const word = library.findWord(text);
    const candidate = word && asPracticeWord(library, learner, word);
    if (!candidate || candidate.script !== selectedScript) {
      continue;
    }
    if (selectedScript === 'kanji' && candidate.symbols.some(symbol => isKanji(symbol) && !activeLevels.includes(library.get(symbol).level))) {
      continue;
    }

    const priority = Math.max(...WORD_SKILLS.map(skill => reviewPriority(candidate, skill, options, now)));
    const studySigns = selectedScript === 'kanji' ? candidate.symbols.filter(isKanji) : candidate.symbols;
    const recentShare = studySigns.filter(symbol => mostRecent.has(symbol)).length / studySigns.length;
    const isNew = !learner.isWordShown(text);
    // Count spelling parts, not distinct signs: 九九 is a compound too.
    const teachesKanjiInContext = isNew && selectedScript === 'kanji' && candidate.parts.length > 1;
    const tier = priority >= MISSED_WORD_PRIORITY ? 2 : teachesKanjiInContext ? 1 : 0;
    candidates.push({ candidate, tier, score: priority + (isNew ? 0.75 : 0) + recentShare + 1 / (rank + 1) });
  }

  // A deliberate one-word request was handled above. In a general rotation
  // use a lone sign only as a reading fallback or a real outstanding review.
  const hasContext = candidates.some(({ candidate }) => !isStandaloneKanji(candidate));
  const eligible = candidates.filter(({ candidate }) => !hasContext || !isStandaloneKanji(candidate)
    || learner.isWordShown(candidate.word.text));
  const batchSize = Math.min(count, Math.max(4, Math.min(8, Math.ceil(count / 4))));
  const ranked = eligible.sort((first, second) => second.tier - first.tier || second.score - first.score);
  // The earlier due date is the only boost. With alternatives, reserve at least half
  // the rotation for ordinary words and space marked words around the cycle.
  const selected: PracticeWord[] = [];
  let marked = 0;
  const isMarked = (target: PracticeWord) => learner.isDifficultWord(target.word.text);
  if (!learner.difficultWordTexts.length) return ranked.slice(0, batchSize).map(({ candidate }) => candidate);
  const normal = ranked.filter(({ candidate }) => !isMarked(candidate));
  const limit = Math.max(Math.floor(batchSize / 2), batchSize - normal.length);
  for (const { candidate } of ranked) {
    if (isMarked(candidate)) {
      if (marked >= limit) continue;
      marked++;
    }
    selected.push(candidate);
    if (selected.length >= batchSize) break;
  }
  const difficult = selected.filter(isMarked);
  if (difficult.length < 2) return selected;
  const regular = selected.filter(target => !isMarked(target));
  return difficult.flatMap((target, index) => regular[index] ? [target, regular[index]] : [target])
    .concat(regular.slice(difficult.length));
}
