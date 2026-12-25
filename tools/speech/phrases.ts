/**
 * Everything the app says aloud that is known before it runs, as the exact strings the engine hands
 * to the speaker: the kana by themselves (in katakana, see getKanaSpeech), every reading of every
 * character as a card speaks it (without the okurigana dot or the affix dash), and the reading of
 * every word. Sentences and the reading library's texts are left to the device's voice.
 */
import { readFileSync } from 'node:fs';
import { toKatakana, withoutOkuriganaDot } from '../../engine/core/kana.ts';
import { writeWithOkurigana } from '../../engine/core/speech.ts';
import type { KanjiLevelFile } from '../../engine/content/types.ts';

const CONTENT = 'public/content';
/** The most common words come first: where words share a reading, the first one's accent is used. */
const CONTENT_FILES = ['kana.json', 'kana-words.json', ...[5, 4, 3, 2, 1, 0].map(level => `kanji-level-${level}.json`)];

export interface SpokenPhrase {
  /** What the app asks for: the reading, or "かみ|神" for a word with a recording of its own. */
  name: string;
  /** The kana that are said. */
  reading: string;
  /** How the words with this reading are written (橋, 箸), which tells their accent. */
  writtenForms: string[];
}

export function listSpokenPhrases(): SpokenPhrase[] {
  const wordForms = new Map<string, Set<string>>();
  const characterForms = new Map<string, Set<string>>();
  const phrases = new Set<string>();

  function addPhrase(text: string, writtenForm: string, forms: Map<string, Set<string>>): void {
    phrases.add(text);
    const formsOfPhrase = forms.get(text) ?? new Set();
    formsOfPhrase.add(writtenForm);
    forms.set(text, formsOfPhrase);
  }

  for (const fileName of CONTENT_FILES) {
    const file = JSON.parse(readFileSync(`${CONTENT}/${fileName}`, 'utf8')) as Partial<KanjiLevelFile> & Pick<KanjiLevelFile, 'words'>;

    for (const character of file.characters ?? []) {
      if (character.script !== 'kanji') {
        phrases.add(toKatakana(character.symbol));
        continue;
      }

      const readings = [...character.onReadings, ...character.kunReadings, ...character.rareOnReadings, ...character.rareKunReadings];

      for (const reading of readings) {
        const writtenForm = writeWithOkurigana(character.symbol, reading);
        addPhrase(withoutOkuriganaDot(reading), writtenForm, characterForms);
      }
    }

    for (const word of file.words) {
      addPhrase(word.reading, word.text, wordForms);
    }
  }

  const spokenTexts = [...phrases].filter(text => text.trim() !== '').sort();

  return spokenTexts.map(text => {
    const formsOfWords = wordForms.get(text) ?? [];
    const formsOfCharacters = characterForms.get(text) ?? [];

    return { name: text, reading: text, writtenForms: [...new Set([...formsOfWords, ...formsOfCharacters])] };
  });
}
