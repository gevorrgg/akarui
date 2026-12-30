/** Chooses wrong options that are tempting but never defensible as right. */
import type { Character, Word } from '../content/types.ts';
import { getNearMisses, isKanji, readingStem, toHiragana, toKatakana, toRomaji, withoutOkuriganaDot } from '../core/kana.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { AnswerOption, Trap } from '../questions/types.ts';
import { getAllReadings } from './readings.ts';
import type { ExerciseContext } from './types.ts';

/** Every single-answer choice has four options. Difficulty changes their similarity, not their number. */
export const WRONG_OPTION_COUNT = 3;
/** Enough to find a few that differ. A learner may have been shown thousands. */
const CONSIDERED_SHOWN_WORDS = 60;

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

/**
 * Characters the learner has met: the ones mixed up before, then look-alikes, then others. Only when
 * there are too few, characters not met yet fill in, look-alikes first.
 */
export function chooseOtherCharacters(
  context: ExerciseContext,
  character: Character,
  count: number,
  difficulty: number,
  isAllowed: CharacterFilter = () => true,
): Character[] {
  const { library, random, knownSymbols } = context;
  const lookAlikeCount = Math.round(count * (0.25 + difficulty * 0.75));
  const isKnown = (symbol: string) => knownSymbols.has(symbol);
  const lookAlikes = random.shuffle(getLookAlikes(context, character).slice(0, 7));
  const knownLookAlikes = random.shuffle(character.similar.filter(isKnown));
  const peerSymbols = library.getPeers(character).map(peer => peer.symbol);

  const candidates = new Set([
    ...(context.kanaContrast && isKnown(context.kanaContrast) ? [context.kanaContrast] : []),
    ...getPastConfusions(context, character.symbol).filter(isKnown),
    ...knownLookAlikes,
    ...random.shuffle(getKnownOfSameScript(context, character)),
    ...lookAlikes.slice(0, lookAlikeCount),
    ...random.shuffle(peerSymbols),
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
  stemsOnly?: boolean;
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

    return (readings ?? []).slice(0, 1).map(reading => {
      return toHiragana(request.stemsOnly ? readingStem(reading) : withoutOkuriganaDot(reading));
    });
  }

  const isKnown = (symbol: string) => context.knownSymbols.has(symbol);
  const nearMisses = random.shuffle([...getNearMisses(correctReading).keys()]);
  const nearMissCount = difficulty < 0.25 ? 0 : Math.round(count * difficulty * 0.7);
  const readingsOfLookAlikes = character.similar.filter(isKnown).flatMap(getFirstReading).slice(0, Math.ceil(count / 2));
  const peerSymbols = library.getPeers(character).map(peer => peer.symbol);
  const knownPeers = random.shuffle(getKnownOfSameScript(context, character));
  const knownPeersFirst = [...knownPeers, ...random.shuffle(peerSymbols)];
  const readingsOfPeers = knownPeersFirst.slice(0, 60).flatMap(getFirstReading);

  const candidates = new Set([
    ...nearMisses.slice(0, nearMissCount),
    ...readingsOfLookAlikes,
    ...readingsOfPeers,
    ...nearMisses,
  ]);
  const validReadings = getAllReadings(character);

  function isWrong(reading: string): boolean {
    const isValid = validReadings.has(reading) || reading === correctReading;
    const isImpossibleOnReading = isOnReading && reading.includes('っ');

    return reading !== '' && !isValid && !isImpossibleOnReading;
  }

  const wrongReadings = [...candidates].filter(isWrong);

  if (wrongReadings.length < count) {
    const rest = knownPeersFirst.slice(60).flatMap(getFirstReading).filter(isWrong);
    wrongReadings.push(...new Set(rest.filter(reading => !candidates.has(reading))));
  }

  const chosen = wrongReadings.slice(0, count);

  return isOnReading ? chosen.map(toKatakana) : chosen;
}

/** Short words can lack three near-misses. Fill in by changing just the first sound, keeping its vowel. */
export function chooseWrongWordReadings(
  context: ExerciseContext,
  reading: string,
  mistakes: [string, Trap][],
): AnswerOption[] {
  const hiragana = toHiragana(reading);
  const isKatakana = reading !== hiragana;
  const usedSounds = new Set([toRomaji(hiragana)]);
  const options: AnswerOption[] = [];

  function add(candidate: string, trap?: Trap): void {
    const sound = toRomaji(candidate);

    if (!usedSounds.has(sound)) {
      const spelling = isKatakana ? toKatakana(candidate) : candidate;
      options.push({ value: spelling, label: spelling, style: 'kana', trap });
      usedSounds.add(sound);
    }
  }

  for (const [candidate, trap] of mistakes) {
    add(candidate, trap);

    if (options.length === WRONG_OPTION_COUNT) {
      return options;
    }
  }

  const firstSound = hiragana.slice(0, /^[ぁ-ん][ゃゅょ]/.test(hiragana) ? 2 : 1);
  const vowel = toRomaji(firstSound).at(-1);
  const alternatives = context.library.getKana('hiragana').filter(kana => {
    return kana.symbol.length === firstSound.length && kana.romaji.at(-1) === vowel;
  });

  for (const kana of context.random.shuffle(alternatives)) {
    add(kana.symbol + hiragana.slice(firstSound.length));

    if (options.length === WRONG_OPTION_COUNT) {
      break;
    }
  }

  return options;
}

type WordFilter = (word: Word) => boolean;

/**
 * The words of a character that may be asked, most suitable first: made of known characters, common,
 * not just used. A word whose card the learner has not seen is never among them.
 */
export function rankWords(context: ExerciseContext, character: Character, isAllowed: WordFilter = () => true): Word[] {
  const { library, random, knownSymbols, recentWordTexts, shownWordTexts, onlyWordText } = context;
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

  const allowedWords = library.getWordsFor(character.symbol).filter(word => {
    const isRequested = onlyWordText === undefined || word.text === onlyWordText;

    return isRequested && shownWordTexts.has(word.text) && isAllowed(word);
  });
  const rankedWords = allowedWords.map(word => ({ word, unsuitability: getUnsuitability(word) }));
  rankedWords.sort((first, second) => first.unsuitability - second.unsuitability);

  return rankedWords.map(({ word }) => word);
}

export function chooseWord(context: ExerciseContext, character: Character, isAllowed?: WordFilter): Word | undefined {
  return rankWords(context, character, isAllowed)[0];
}

/** Shown words that could be mixed up with this one come first: those that share a kanji with it or have a look-alike. */
function listShownWordsLike(context: ExerciseContext, word: Word): Word[] {
  const { library, random, shownWordTexts } = context;
  const kanjiInWord = [...word.text].filter(isKanji);
  const confusableKanji = new Set([...kanjiInWord, ...kanjiInWord.flatMap(symbol => library.find(symbol)?.similar ?? [])]);
  const hasKanji = kanjiInWord.length > 0;

  const confusableWords = [...confusableKanji].flatMap(symbol => library.getWordsFor(symbol)).filter(({ text }) => shownWordTexts.has(text));
  const allShownTexts = [...shownWordTexts];
  const someShownTexts = Array.from({ length: Math.min(CONSIDERED_SHOWN_WORDS, allShownTexts.length) }, () => random.pick(allShownTexts));
  const someShownWords = someShownTexts.flatMap(text => library.findWord(text) ?? []);
  const isSameKind = (shown: Word) => [...shown.text].some(isKanji) === hasKanji;

  return [...random.shuffle(confusableWords), ...someShownWords.filter(isSameKind)];
}

/**
 * Other words with different meanings and readings, from those the learner has been shown. Only when
 * there are too few, other words fill in, preferring those that share a kanji.
 */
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

  const candidates = new Set([
    ...listShownWordsLike(context, word), ...relatedWords.slice(0, relatedCount), ...peerWords, ...relatedWords,
  ]);
  const chosen: Word[] = [];

  /** A strict filter (e.g. adjectives only) can exhaust the sample. Keep the filter and search the rest. */
  function* listCandidates(): Generator<Word> {
    yield* candidates;

    for (const peer of library.getPeers(character)) {
      yield* library.getWordsFor(peer.symbol);
    }
  }

  for (const candidate of listCandidates()) {
    if (!isAllowed(candidate)) {
      continue;
    }

    const comparedWords = [word, ...chosen];
    const isDistinct = comparedWords.every(compared => {
      const hasSameSpelling = compared.text === candidate.text;
      const hasSameReading = toHiragana(compared.reading) === toHiragana(candidate.reading);

      return !hasSameSpelling && !hasSameReading && !meaningsOverlap(compared.meanings, candidate.meanings);
    });

    if (isDistinct) {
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
