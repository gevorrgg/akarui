/**
 * What the apps are asked to say aloud. Words read alike may differ only in pitch: 神 and 紙 are both
 * かみ, and only the first one falls after か. So a word is named by its reading and its spelling,
 * "かみ|神". The apps look for the recording of that very word first, then for the one of the reading
 * alone, and a voice of the device is given only the reading.
 */
import type { Character, ReadingKind, Word } from '../content/types.ts';
import { withoutOkuriganaDot } from './kana.ts';

const SPELLING_MARK = '|';

/** "かみ" of 神 → "かみ|神". A word written in kana is its own reading. */
export function nameSpeech(reading: string, spelling: string): string {
  return spelling === reading ? reading : reading + SPELLING_MARK + spelling;
}

export function getWordSpeech(word: Word): string {
  return nameSpeech(word.reading, word.text);
}

/** "た.べる" of 食 → "食べる" */
export function writeWithOkurigana(kanji: string, reading: string): string {
  const okurigana = reading.replaceAll('-', '').split('.')[1] ?? '';

  return kanji + okurigana;
}

/** A kun'yomi is a word of its own (かみ of 神); an on'yomi is only a part of words, and is said alike everywhere. */
export function getReadingSpeech(kanji: string, reading: string, kind: ReadingKind): string {
  const spokenReading = withoutOkuriganaDot(reading);

  return kind === 'on' ? spokenReading : nameSpeech(spokenReading, writeWithOkurigana(kanji, reading));
}

/** The main sound of a kanji: one of its readings, or the word written with it alone. */
export function getMainSoundSpeech(character: Character, mainSound: string): string {
  const isOnReading = [...character.onReadings, ...character.rareOnReadings].includes(mainSound);

  if (isOnReading) {
    return mainSound;
  }

  const kunReadings = [...character.kunReadings, ...character.rareKunReadings];
  const kunReading = kunReadings.find(reading => withoutOkuriganaDot(reading) === mainSound);

  return getReadingSpeech(character.symbol, kunReading ?? mainSound, 'kun');
}
