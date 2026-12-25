/**
 * Words read alike but not said alike: 神 falls after か, 紙 does not. The recording of a reading has
 * the accent of its commonest word, and every word with another accent gets a recording of its own,
 * under the name the engine asks for it by (engine/core/speech.ts).
 */
import { toHiragana } from '../../engine/core/kana.ts';
import { nameSpeech } from '../../engine/core/speech.ts';
import type { SpokenPhrase } from './phrases.ts';
import { findAccentOfWord, findListedAccent, splitIntoMoras } from './pronunciation.ts';
import type { AccentList } from './pronunciation.ts';

/** In a word said alone, an accent on the last beat sounds the same as none. */
function getHeardAccent(accent: number, beatCount: number): number {
  return accent === 0 || accent >= beatCount ? beatCount : accent;
}

/** The phrases, each followed by its words that are said differently. */
export function separateHomophones(phrases: SpokenPhrase[], accents: AccentList): SpokenPhrase[] {
  return phrases.flatMap(phrase => {
    const isOnReading = toHiragana(phrase.reading) !== phrase.reading;

    if (isOnReading) {
      return [phrase];
    }

    const beatCount = splitIntoMoras(phrase.reading).length;
    const sharedAccent = findListedAccent(phrase, accents);

    const wordsSaidDifferently = phrase.writtenForms.filter(writtenForm => {
      const ownAccent = findAccentOfWord(writtenForm, phrase.reading, accents);
      const isListed = ownAccent !== undefined && sharedAccent !== undefined;

      return isListed && getHeardAccent(ownAccent, beatCount) !== getHeardAccent(sharedAccent, beatCount);
    });

    const ownPhrases = wordsSaidDifferently.map(writtenForm => {
      return { name: nameSpeech(phrase.reading, writtenForm), reading: phrase.reading, writtenForms: [writtenForm] };
    });

    return [phrase, ...ownPhrases];
  });
}
