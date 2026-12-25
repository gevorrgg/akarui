/** Everyday words made of two easy kanji, such as 火山 and 水力: the shortest way from single kanji to real words. */
import type { Character, KanjiLevel } from '../../engine/content/types.ts';
import { isKanji } from '../../engine/core/kana.ts';
import type { DictionaryWord } from './words.ts';

/** N5 and N4. */
const HARDEST_ELEMENTARY_LEVEL: KanjiLevel = 4;
/** On the rarity scale of words.ts. Beyond it come words such as 力水, which a beginner hardly meets. */
const RAREST_ELEMENTARY_COMPOUND = 5;
const EXTRA_COMPOUNDS_PER_KANJI = 6;

/** Each kanji in it has a regular reading there, so the word also teaches how they are read. */
function isElementaryCompound(word: DictionaryWord, kanji: Map<string, Character>): boolean {
  const letters = [...word.text];
  const consistsOfTwoKanji = letters.length === 2 && letters.every(isKanji) && letters[0] !== letters[1];
  const hasOnlyEasyKanji = letters.every(letter => (kanji.get(letter)?.level ?? 0) >= HARDEST_ELEMENTARY_LEVEL);
  const hasRegularReadings = word.segments.every(({ kind }) => kind === 'on' || kind === 'kun');

  return consistsOfTwoKanji && hasOnlyEasyKanji && hasRegularReadings && word.rarity <= RAREST_ELEMENTARY_COMPOUND;
}

/** The commonest elementary compounds of a kanji that are not among its words yet, commonest first. */
export function chooseExtraCompounds(candidates: DictionaryWord[], chosen: DictionaryWord[], kanji: Map<string, Character>): DictionaryWord[] {
  const extraCompounds = candidates.filter(word => isElementaryCompound(word, kanji) && !chosen.includes(word));

  return extraCompounds.toSorted((first, second) => first.rarity - second.rarity).slice(0, EXTRA_COMPOUNDS_PER_KANJI);
}
