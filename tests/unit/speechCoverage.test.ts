import { existsSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { FIRST_WORDS } from '../../engine/content/firstWords.ts';
import { listSpokenPhrases } from '../../tools/speech/phrases.ts';

function clipKeys(indexPath: string): Set<string> {
  const index = JSON.parse(readFileSync(indexPath, 'utf8'));
  return new Set(Object.keys(index.clips));
}

describe('one recorded speaker throughout early vocabulary lessons', () => {
  const original = new Set(listSpokenPhrases(false).map(phrase => phrase.text));
  const readings = FIRST_WORDS.flatMap(word => [word.reading, ...word.otherReadings ?? []]);
  const supplement = new Set(readings.filter(reading => !original.has(reading)));

  it('records both readings of 日本 alongside the original kana and words', () => {
    const prepared = new Set(listSpokenPhrases().map(phrase => phrase.text));
    for (const key of ['ア', 'キャ', 'エア', 'アイウエア', 'こんにちは', 'おとな', 'にほん', 'にっぽん']) {
      expect(prepared.has(key), key).toBe(true);
    }
  });

  for (const voice of ['female', 'male']) {
    const index = 'akarui-speech-' + voice + '-index.json';
    it('includes exactly the added readings in the ' + voice + ' supplement', () => {
      expect(clipKeys('tools/speech/starter/' + index)).toEqual(supplement);
    });

    // CI without the optional voice packs still checks both committed supplements.
    const installed = 'content-packs/speech/' + index;
    it.skipIf(!existsSync(installed))('covers every primary word and kana key in the installed ' + voice + ' pack', () => {
      const keys = clipKeys(installed);
      const words: string[][] = JSON.parse(readFileSync('public/content/word-index.json', 'utf8'));
      expect(words.filter(([, reading]) => !keys.has(reading))).toEqual([]);
      expect(listSpokenPhrases().filter(phrase => !keys.has(phrase.text))).toEqual([]);
    });
  }
});
