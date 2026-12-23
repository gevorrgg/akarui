/** Chooses wrong options that are tempting but never defensible as right. */
import type { Character, Word } from '../content/types.ts';
import { getNearMisses, isKanji, readingStem, toHiragana, toKatakana, withoutOkuriganaDot } from '../core/kana.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import { getAllReadings } from './readings.ts';
import type { ExerciseContext } from './types.ts';

export const FEWEST_WRONG_OPTIONS = 2;

export function getWrongOptionCount(difficulty: number): number {
  if (difficulty < 0.25) {
    return 2;
  }

  return difficulty < 0.7 ? 3 : 5;
}

type CharacterFilter = (candidate: Character, alreadyChosen: Character[]) => boolean;

/** Allows only characters whose meaning differs from the target and from each other. */
export function hasDistinctMeaning(target: Character): CharacterFilter {
  return (candidate, alreadyChosen) => {
    const overlapsWithTarget = meaningsOverlap(candidate.meanings, target.meanings);
    const overlapsWithChosen = alreadyChosen.some(chosen => meaningsOverlap(chosen.meanings, candidate.meanings));

    return !overlapsWithTarget && !overlapsWithChosen;
  };
}

function getPastConfusions(context: ExerciseContext, symbol: string): string[] {
  const confusions = Object.entries(context.confusions[symbol] ?? {});
  const mostFrequentFirst = confusions.toSorted(([, firstCount], [, secondCount]) => secondCount - firstCount);

  return mostFrequentFirst.slice(0, 2).map(([confusedSymbol]) => confusedSymbol);
}

function getLookAlikes(context: ExerciseContext, character: Character): string[] {
  const { library, knownSymbols, levels } = context;
  const lookAlikes = character.similar.filter(symbol => library.has(symbol));

  if (character.script !== 'kanji') {
    return lookAlikes;
  }

  const hardestLevel = Math.min(...levels);
  const familiarLookAlikes = lookAlikes.filter(symbol => {
    const isWithinLevels = library.get(symbol).level >= hardestLevel;

    return knownSymbols.has(symbol) || isWithinLevels;
  });

  return familiarLookAlikes.length >= 2 ? familiarLookAlikes : lookAlikes;
}

function getKnownOfSameScript(context: ExerciseContext, character: Character): string[] {
  return [...context.knownSymbols].filter(symbol => context.library.find(symbol)?.script === character.script);
}

/** Characters this learner has mixed up before, then look-alikes, then others from the same level. */
export function chooseOtherCharacters(
  context: ExerciseContext,
  character: Character,
  count: number,
  difficulty: number,
  isAllowed: CharacterFilter = () => true,
): Character[] {
  const { library, random } = context;
  const lookAlikeCount = Math.round(count * (0.25 + difficulty * 0.75));
  const closestLookAlikes = getLookAlikes(context, character).slice(0, 7);
  const peerSymbols = library.getPeers(character).map(peer => peer.symbol);

  const candidates = new Set([
    ...getPastConfusions(context, character.symbol),
    ...random.shuffle(closestLookAlikes).slice(0, lookAlikeCount),
    ...random.shuffle([...getKnownOfSameScript(context, character), ...peerSymbols]),
  ]);
  candidates.delete(character.symbol);

  const chosen: Character[] = [];

  for (const symbol of candidates) {
    const candidate = library.find(symbol);

    if (candidate && candidate.script === character.script && isAllowed(candidate, chosen)) {
      chosen.push(candidate);
    }

    if (chosen.length === count) {
      break;
    }
  }

  return chosen;
}

interface OtherReadingsRequest {
  kind: 'on' | 'kun';
  correctReading: string;
  count: number;
  difficulty: number;
}

/** Real readings of similar kanji, plus near-misses of the right one. Never a valid reading of this kanji. */
export function chooseOtherReadings(context: ExerciseContext, character: Character, request: OtherReadingsRequest): string[] {
  const { library, random } = context;
  const { kind, count, difficulty } = request;
  const correctReading = toHiragana(request.correctReading);
  const isOnReading = kind === 'on';

  function getFirstReading(symbol: string): string[] {
    const candidate = library.find(symbol);
    const readings = isOnReading ? candidate?.onReadings : candidate?.kunReadings;

    return (readings ?? []).slice(0, 1).map(reading => toHiragana(withoutOkuriganaDot(reading)));
  }

  const nearMisses = random.shuffle([...getNearMisses(correctReading).keys()]);
  const nearMissCount = difficulty < 0.25 ? 0 : Math.round(count * difficulty * 0.7);
  const readingsOfLookAlikes = character.similar.flatMap(getFirstReading).slice(0, Math.ceil(count / 2));
  const peerSymbols = library.getPeers(character).map(peer => peer.symbol);
  const readingsOfPeers = random.shuffle([...context.knownSymbols, ...peerSymbols]).slice(0, 60).flatMap(getFirstReading);

  const candidates = new Set([
    ...nearMisses.slice(0, nearMissCount),
    ...readingsOfLookAlikes,
    ...readingsOfPeers,
    ...nearMisses,
  ]);
  const validReadings = getAllReadings(character);

  const wrongReadings = [...candidates].filter(reading => {
    const isValid = validReadings.has(reading) || reading === correctReading;
    const isImpossibleOnReading = isOnReading && reading.includes('っ');

    return !isValid && !isImpossibleOnReading;
  });

  const chosen = wrongReadings.slice(0, count);

  return isOnReading ? chosen.map(toKatakana) : chosen;
}

type WordFilter = (word: Word) => boolean;

/** Words for a character, most suitable first: made of known characters, common, not just used. */
export function rankWords(context: ExerciseContext, character: Character, isAllowed: WordFilter = () => true): Word[] {
  const { library, random, knownSymbols, recentWordTexts } = context;
  const chosenTexts = character.wordTexts;
  const isKana = character.script !== 'kanji';

  function getUnsuitability(word: Word): number {
    const relevantCharacters = [...word.text].filter(symbol => isKana || isKanji(symbol));
    const unknownCharacters = relevantCharacters.filter(symbol => symbol !== character.symbol && !knownSymbols.has(symbol));
    const position = chosenTexts.indexOf(word.text);
    const isChosenWord = position >= 0;

    const unknownCost = unknownCharacters.length * 2;
    const positionCost = isChosenWord ? position * 0.3 : 5;
    const repetitionCost = recentWordTexts.has(word.text) ? 6 : 0;
    const variation = random.next() * 1.5;

    return unknownCost + positionCost + repetitionCost + variation;
  }

  const allowedWords = library.getWordsFor(character.symbol).filter(isAllowed);
  const rankedWords = allowedWords.map(word => ({ word, unsuitability: getUnsuitability(word) }));
  rankedWords.sort((first, second) => first.unsuitability - second.unsuitability);

  return rankedWords.map(({ word }) => word);
}

export function chooseWord(context: ExerciseContext, character: Character, isAllowed?: WordFilter): Word | undefined {
  return rankWords(context, character, isAllowed)[0];
}

/** Other words with different meanings and readings, preferring those that share a kanji. */
export function chooseOtherWords(
  context: ExerciseContext,
  character: Character,
  word: Word,
  count: number,
  difficulty: number,
  isAllowed: WordFilter = () => true,
): Word[] {
  const { library, random } = context;
  const symbolsInWord = [...word.text].filter(symbol => library.has(symbol));
  const relatedWords = random.shuffle(symbolsInWord.flatMap(symbol => library.getWordsFor(symbol)));
  const relatedCount = Math.round(count * difficulty);

  const somePeers = random.shuffle(library.getPeers(character)).slice(0, 25).map(peer => peer.symbol);
  const knownPeers = getKnownOfSameScript(context, character);
  const peers = random.shuffle([...new Set([...knownPeers, ...somePeers])]).slice(0, 40);
  const peerWords = peers.flatMap(symbol => library.getWordsFor(symbol).slice(0, 4));

  const candidates = new Set([...relatedWords.slice(0, relatedCount), ...peerWords, ...relatedWords]);
  const chosen: Word[] = [];

  for (const candidate of candidates) {
    const comparedWords = [word, ...chosen];
    const isDistinct = comparedWords.every(compared => {
      const hasSameSpelling = compared.text === candidate.text;
      const hasSameReading = toHiragana(compared.reading) === toHiragana(candidate.reading);

      return !hasSameSpelling && !hasSameReading && !meaningsOverlap(compared.meanings, candidate.meanings);
    });

    if (isDistinct && isAllowed(candidate)) {
      chosen.push(candidate);
    }

    if (chosen.length === count) {
      break;
    }
  }

  return chosen;
}

export function getWordReadingStem(word: Word, symbol: string): string {
  return readingStem(word.kanjiReadings[symbol].reading);
}
