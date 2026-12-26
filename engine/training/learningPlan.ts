/**
 * The learning plan in numbers: which exercises belong to it, and when the next stage opens.
 * docs/LEARNING.md explains each choice; keep both the same.
 */
import type { Script } from '../content/types.ts';
import type { WordProgress } from '../core/learnerData.ts';
import type { Memory } from '../core/memory.ts';

/** In the order of the stages: meet, strengthen, in words, confident. */
const CORE_KANJI_EXERCISES = [
  'kanji-meaning', 'trace', 'type-meaning', 'write-meaning', 'type-reading', 'missing-kanji', 'reading-in-word', 'type-word',
  'listen-type', 'read-sentence', 'kakitori', 'write-in-japanese', 'everyday-word-meaning', 'everyday-word-recall',
];
const CORE_KANA_EXERCISES = ['kana-romaji', 'trace', 'type-romaji', 'write-kana-sound', 'read-kana-word'];
/** Takes the place of write-kana-sound when a kana cannot be asked by its sound. */
export const KANA_WRITING_WITHOUT_SOUND = 'write-meaning';

export const MOST_EXERCISE_TYPES = 3;
export const MOST_TRACES = 2;
export const WORDS_PER_KANJI = 12;
export const WORDS_PER_KANA = 3;
/** Words with kanji keep pace with the kanji: with fewer than this for each kanji met, words come before more kanji. */
export const KANJI_WORDS_PER_CHARACTER = 2;
/** One everyday word written in kana for every two characters met, and at most half of a day's new words. */
export const EVERYDAY_WORDS_PER_CHARACTER = 0.5;
export const MOST_EVERYDAY_SHARE_OF_NEW_WORDS = 0.5;
export const DAYS_UNTIL_CONFIDENT = 2;
/** A kanji without a word made only of familiar kanji waits this long before it gets another one. */
export const DAYS_BEFORE_UNFAMILIAR_KANJI = 3;

export const MOST_NEW_CHARACTERS_PER_SESSION = 5;
export const MOST_NEW_WORDS_PER_SESSION = 5;
/** A new character is asked by choosing its meaning, tracing it and recalling its meaning. */
export const QUESTIONS_PER_NEW_CHARACTER = 3;
export const QUESTIONS_PER_NEW_WORD = 2;
/** With this many characters waiting for their first word, words come before more characters. */
export const WORDLESS_CHARACTERS_BEFORE_WORDS = 3;

/** Writing takes at most this share of a session while reading is waiting, so trouble with it cannot crowd reading out. */
export function writingShareLimit(script: Script): number {
  return script === 'kanji' ? 0.35 : 0.40;
}
/** With this many writing reviews due, no further character starts to be written from memory. */
export const WRITING_REVIEWS_BEFORE_PAUSE = 20;

export const FAVOURITE_BLOCK_SHARE = 0.25;
/** How often a liked extra exercise joins when the learner does not want liked ones more often. */
export const UNFAVOURED_LIKED_CHANCE = 0.4;
/** Characters marked "Repeat more often" make up at most this share of a session while others are waiting. */
export const MOST_MARKED_SHARE = 0.5;

export const FEWEST_MISSES_TO_SUGGEST = 3;
export const LEAST_MISS_SHARE_TO_SUGGEST = 0.25;

export function listCoreExerciseIds(script: Script): string[] {
  return script === 'kanji' ? CORE_KANJI_EXERCISES : CORE_KANA_EXERCISES;
}

export function isCoreExercise(exerciseId: string, script: Script): boolean {
  return listCoreExerciseIds(script).includes(exerciseId);
}

/** Answered right at least once, in any way. */
export function wasEverRight(memory: Memory | undefined | null): boolean {
  return memory ? memory.reviewCount > memory.lapseCount : false;
}

/** Answered right at least once with nothing to choose from. */
export function hasBeenRecalled(memory: Memory | undefined | null): boolean {
  return (memory?.unaidedSuccessCount ?? 0) > 0;
}

/** Recalled before, and not missed since. */
export function isHeldInMemory(memory: Memory | undefined | null): boolean {
  return hasBeenRecalled(memory) && memory!.wasLastAnswerCorrect;
}

/** Tracing ends after one clean drawing, or after the most traces in any case. */
export function hasFinishedTracing(writing: Memory | undefined): boolean {
  return writing !== undefined && (writing.wasLastAnswerCorrect || writing.reviewCount >= MOST_TRACES);
}

/** The character was only traced so far. Writing it from memory is still to begin. */
export function isOnlyTraced(writing: Memory | undefined): boolean {
  return writing !== undefined && writing.lastExerciseId === 'trace' && writing.reviewCount <= MOST_TRACES;
}

/** The word may be met in sentences and written by hand. */
export function isConfidentlyRead(word: WordProgress): boolean {
  return word.unaidedDayCount >= DAYS_UNTIL_CONFIDENT && isHeldInMemory(word.reading);
}

/** Recalled without options on different days and not missed since: the meaning of an everyday word, the reading of any other. */
export function isWordKnown(word: WordProgress): boolean {
  return isConfidentlyRead(word) || (word.unaidedDayCount >= DAYS_UNTIL_CONFIDENT && isHeldInMemory(word.meaning));
}
