/**
 * Everything the app says aloud that is known before it runs, as the exact strings the engine hands
 * to the speaker: the kana by themselves (in katakana, see getKanaSpeech), every reading of every
 * character as a card speaks it (without the okurigana dot or the affix dash), and the reading of
 * every word. Sentences and the reading library's texts are left to the device's voice.
 */
import { readFileSync } from 'node:fs';
import { toKatakana, withoutOkuriganaDot } from '../../engine/core/kana.ts';
import type { KanjiLevelFile } from '../../engine/content/types.ts';

const CONTENT = 'public/content';
const CONTENT_FILES = ['kana.json', ...[0, 1, 2, 3, 4, 5].map(level => `kanji-level-${level}.json`)];

export function listSpokenPhrases(): string[] {
  const phrases = new Set<string>();

  for (const fileName of CONTENT_FILES) {
    const file = JSON.parse(readFileSync(`${CONTENT}/${fileName}`, 'utf8')) as KanjiLevelFile;

    for (const character of file.characters) {
      if (character.script !== 'kanji') {
        phrases.add(toKatakana(character.symbol));
        continue;
      }

      const readings = [...character.onReadings, ...character.kunReadings, ...character.rareOnReadings, ...character.rareKunReadings];

      for (const reading of readings) {
        phrases.add(withoutOkuriganaDot(reading));
      }
    }

    for (const word of file.words) {
      phrases.add(word.reading);
    }
  }

  return [...phrases].filter(phrase => phrase.trim() !== '').sort();
}
