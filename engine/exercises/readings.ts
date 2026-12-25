import { getDisplayedReadings, getMainPronunciation } from '../content/ContentLibrary.ts';
import type { Character, Word } from '../content/types.ts';
import { readingStem, toHiragana, toKatakana, withoutOkuriganaDot } from '../core/kana.ts';
import { getMainSoundSpeech } from '../core/speech.ts';
import type { ExerciseContext } from './types.ts';

export function getAllOnReadings(character: Character): string[] {
  return [...character.onReadings, ...character.rareOnReadings];
}

export function getAllKunReadings(character: Character): string[] {
  return [...character.kunReadings, ...character.rareKunReadings];
}

/** "た.べる" can be answered with たべる or with た. */
export function getAcceptedForms(reading: string): string[] {
  return [withoutOkuriganaDot(reading), readingStem(reading)];
}

/** Every valid reading in hiragana, rare ones included. None may be offered as a wrong answer. */
export function getAllReadings(character: Character): Set<string> {
  const onReadings = getAllOnReadings(character).map(toHiragana);
  const kunReadings = getAllKunReadings(character).flatMap(getAcceptedForms);

  return new Set([...onReadings, ...kunReadings]);
}

/**
 * 日 alone can be read ひ or にち, and nothing around it says which. So every reading of the kanji is right
 * for it, while 毎日 has only one. Empty for a word of more than one letter.
 */
export function listReadingsOfLoneKanji(character: Character, word: Word): string[] {
  return word.text === character.symbol ? [...getAllReadings(character)] : [];
}

/** The readings shown on this learner's card. */
export function getCardReadings(context: ExerciseContext, character: Character): { on: string | null; kun: string | null } {
  return getDisplayedReadings(character, context.preferredReadings[character.symbol]);
}

export function describeCardReadings(context: ExerciseContext, character: Character): string {
  const { on, kun } = getCardReadings(context, character);
  const readings = [on, kun && withoutOkuriganaDot(kun)].filter(reading => reading !== null);

  return readings.join(' · ');
}

export function getMainSound(context: ExerciseContext, character: Character): string {
  if (character.script !== 'kanji') {
    return getKanaSpeech(character.symbol);
  }

  const mainSound = getMainPronunciation(context.library, character, context.preferredReadings[character.symbol]);

  return getMainSoundSpeech(character, mainSound);
}

/** In katakana, は and へ are never mistaken for the particles "wa" and "e". */
export function getKanaSpeech(kana: string): string {
  return toKatakana(kana);
}
