import type { Character, Word } from '../content/types.ts';
import { identifyReadingTrap } from '../core/kana.ts';
import type { AnswerOption } from '../questions/types.ts';

export function describeMeaning(meanings: string[], count: number = 2): string {
  return meanings.slice(0, count).join(', ');
}

export function createCharacterOption(character: Character): AnswerOption {
  const { symbol, script, meanings, romaji } = character;

  return {
    value: symbol,
    symbol,
    label: symbol,
    explanation: script === 'kanji' ? meanings[0] : romaji,
    style: 'character',
    trap: 'look-alike',
  };
}

export function createMeaningOption(character: Character): AnswerOption {
  const { symbol, meanings } = character;

  return { value: symbol, symbol, label: describeMeaning(meanings), explanation: symbol, style: 'text', trap: 'look-alike' };
}

export function createReadingOption(reading: string, correctReading: string): AnswerOption {
  const trap = identifyReadingTrap(correctReading, reading) ?? undefined;

  return { value: reading, label: reading, style: 'kana', trap };
}

export function createWordOption(word: Word): AnswerOption {
  return { value: word.text, label: word.text, explanation: word.reading, style: 'word' };
}

export function createWordMeaningOption(word: Word): AnswerOption {
  return { value: word.text, label: describeMeaning(word.meanings), explanation: word.text, style: 'text' };
}
