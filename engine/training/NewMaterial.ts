/** Which new characters or words a session brings, and how many. docs/LEARNING.md explains the limits. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, Word } from '../content/types.ts';
import { DAY, toDayKey } from '../core/dates.ts';
import { isKanji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordProgress } from '../core/learnerData.ts';
import { clamp } from '../core/numbers.ts';
import { isKanjiCompound } from '../exercises/reading.ts';
import type { ExerciseSelection } from './ExerciseSelection.ts';
import {
  DAYS_BEFORE_UNFAMILIAR_KANJI, EVERYDAY_WORDS_PER_CHARACTER, hasBeenRecalled, isConfidentlyRead, KANJI_WORDS_PER_CHARACTER, MOST_EVERYDAY_SHARE_OF_NEW_WORDS,
  MOST_NEW_CHARACTERS_PER_SESSION, MOST_NEW_WORDS_PER_SESSION, MOST_WRITING_SHARE, QUESTIONS_PER_NEW_CHARACTER, QUESTIONS_PER_NEW_WORD, WORDLESS_CHARACTERS_BEFORE_WORDS, WORDS_PER_KANA, WORDS_PER_KANJI,
} from './learningPlan.ts';
import type { SessionScope } from './SessionScope.ts';
import { isAboutWriting, type StudyAgenda } from './StudyAgenda.ts';
import { listSymbolsInWord } from './wordSymbols.ts';

export interface NewMaterial {
  characters: Character[];
  words: Word[];
  /** Common words written in kana. */
  everydayWords: Word[];
}

export interface NewMaterialOptions {
  library: ContentLibrary;
  learner: Learner;
  scope: SessionScope;
  selection: ExerciseSelection;
  agenda: StudyAgenda;
  questionCount: number;
  now: number;
}

const NOTHING_NEW: NewMaterial = { characters: [], words: [], everydayWords: [] };
const REPETITION_MARK = '々';
/** Words with more, such as 四十九日 and 千九百年代, are rarely worth learning as a word, so the plan leaves them out. */
const MOST_KANJI_IN_WORD = 3;

export function chooseNewMaterial(options: NewMaterialOptions): NewMaterial {
  const { scope, selection } = options;

  if (!scope.allowsNewCharacters) {
    return NOTHING_NEW;
  }

  if (selection.asksOnlyAboutEverydayWords) {
    return { ...NOTHING_NEW, everydayWords: chooseEverydayWords(options) };
  }

  if (selection.asksOnlyAboutWords) {
    return chooseForWordExercises(options);
  }

  if (scope.isAboutChosenSymbols) {
    const characters = scope.listNewCharacters();

    return { ...NOTHING_NEW, characters, words: characters.length === 0 ? chooseWords(options) : [] };
  }

  const waitingForFirstWord = listCharactersReadyForWord(options).filter(character => countShownWords(options, character) === 0);

  if (waitingForFirstWord.length >= WORDLESS_CHARACTERS_BEFORE_WORDS || isTurnOfKanjiWords(options)) {
    const words = chooseWords(options);

    if (words.length > 0) {
      return { ...NOTHING_NEW, words };
    }
  }

  if (isTurnOfEverydayWords(options)) {
    const everydayWords = chooseEverydayWords(options);

    if (everydayWords.length > 0) {
      return { ...NOTHING_NEW, everydayWords };
    }
  }

  const characters = chooseCharacters(options);

  if (characters.length > 0) {
    return { ...NOTHING_NEW, characters };
  }

  const words = chooseWords(options);

  return words.length > 0 ? { ...NOTHING_NEW, words } : { ...NOTHING_NEW, everydayWords: chooseEverydayWords(options) };
}

/** The learner started an exercise about words. Without any character yet, it needs both: characters, and words with them. */
function chooseForWordExercises(options: NewMaterialOptions): NewMaterial {
  const { scope } = options;

  if (scope.isAboutChosenSymbols) {
    const characters = scope.listNewCharacters();

    return { ...NOTHING_NEW, characters, words: chooseWords(options, characters) };
  }

  const characters = scope.pool.size === 0 ? chooseCharacters(options) : [];

  return { ...NOTHING_NEW, characters, words: chooseWords(options, characters) };
}

/** The questions of this session that what is already waiting leaves free. Writing counts only up to its share, so it does not hold reading back. */
function countSpareQuestions({ agenda, questionCount }: NewMaterialOptions): number {
  const waiting = agenda.entries.filter(entry => entry.isWaiting);
  const writingCount = waiting.filter(isAboutWriting).length;
  const countedWriting = Math.min(writingCount, Math.floor(questionCount * MOST_WRITING_SHARE));

  return Math.max(0, questionCount - (waiting.length - writingCount) - countedWriting);
}

// Characters

function chooseCharacters(options: NewMaterialOptions): Character[] {
  const { learner, scope, now } = options;
  const remainingToday = Math.max(0, learner.settings.study.newPerDay - learner.getDay(now).introducedCount);
  const comfortableCount = Math.floor(countSpareQuestions(options) / QUESTIONS_PER_NEW_CHARACTER);
  const slowdown = Math.ceil(countShakyCharacters(options) / 2);

  const isStartingFromNothing = scope.pool.size === 0;
  const fewest = isStartingFromNothing ? 1 : 0;
  const wantedCount = clamp(comfortableCount - slowdown, fewest, MOST_NEW_CHARACTERS_PER_SESSION);

  return chooseWithoutLookAlikes(options, Math.min(wantedCount, remainingToday));
}

/** Characters whose meaning, or sound for kana, was never recalled without options. */
function countShakyCharacters({ learner, scope, selection }: NewMaterialOptions): number {
  const isKanjiSession = scope.script === 'kanji';
  const canBeRecalled = selection.canPlan(isKanjiSession ? 'type-meaning' : 'type-romaji');

  if (!canBeRecalled) {
    return 0;
  }

  return [...scope.pool].filter(({ symbol }) => !hasBeenRecalled(learner.getMemory(symbol, isKanjiSession ? 'meaning' : 'recognition'))).length;
}

function lookAlike(first: Character, second: Character): boolean {
  return first.similar.includes(second.symbol) || second.similar.includes(first.symbol);
}

/** Characters that look alike would blur into each other when met on the same day, so one of them waits. */
function chooseWithoutLookAlikes({ library, learner, scope, now }: NewMaterialOptions, count: number): Character[] {
  const today = toDayKey(now);
  const metToday = learner.introducedSymbols
    .filter(symbol => toDayKey(learner.getProgress(symbol)!.introducedAt) === today)
    .flatMap(symbol => library.find(symbol) ?? []);
  const chosen: Character[] = [];

  for (const candidate of scope.listNewCharacters()) {
    if (chosen.length >= count) {
      break;
    }

    const hasLookAlikeToday = [...metToday, ...chosen].some(met => lookAlike(met, candidate));

    if (!hasLookAlikeToday) {
      chosen.push(candidate);
    }
  }

  return chosen;
}

// Words

function chooseWords(options: NewMaterialOptions, newCharacters: Character[] = []): Word[] {
  const { learner, scope, selection, now } = options;

  if (!selection.asksAboutWords) {
    return [];
  }

  const remainingToday = Math.max(0, learner.settings.study.newPerDay - learner.getDay(now).introducedWordCount);
  const allowedToday = scope.isAboutChosenSymbols ? MOST_NEW_WORDS_PER_SESSION : remainingToday;
  const spareCount = Math.floor(countSpareQuestions(options) / QUESTIONS_PER_NEW_WORD);
  const fewest = selection.asksOnlyAboutWords ? 1 : 0;
  const count = Math.min(allowedToday, clamp(spareCount, fewest, MOST_NEW_WORDS_PER_SESSION));

  const charactersInNeed = [...newCharacters, ...listCharactersReadyForWord(options)];
  const fewestWordsFirst = charactersInNeed.toSorted((first, second) => countShownWords(options, first) - countShownWords(options, second));
  const words = new Set<Word>();

  for (const character of fewestWordsFirst) {
    const isAlreadyServed = [...words].some(word => word.text.includes(character.symbol));
    const word = isAlreadyServed || words.size >= count ? undefined : findNextWord(options, character, newCharacters);

    if (word) {
      words.add(word);
    }
  }

  return [...words];
}

function listShownWords({ library, learner }: NewMaterialOptions, character: Character): Word[] {
  return library.getWordsFor(character.symbol).filter(word => learner.isWordShown(word.text));
}

function countShownWords(options: NewMaterialOptions, character: Character): number {
  return listShownWords(options, character).length;
}

/** Characters that mean something to the learner by now, and whose words so far are read with confidence. */
function listCharactersReadyForWord(options: NewMaterialOptions): Character[] {
  const { learner, scope, selection } = options;
  const recallExerciseId = scope.script === 'kanji' ? 'type-meaning' : 'type-romaji';
  const needsRecallFirst = !selection.asksOnlyAboutWords && selection.canPlan(recallExerciseId);

  return [...scope.pool].filter(character => {
    const memory = learner.getMemory(character.symbol, character.script === 'kanji' ? 'meaning' : 'recognition');
    const shownWords = listShownWords(options, character);
    const areAllConfident = shownWords.every(word => isConfidentlyRead(learner.getWordProgress(word.text)!));
    const mostWords = character.script === 'kanji' ? WORDS_PER_KANJI : WORDS_PER_KANA;
    const canBeRecalled = !needsRecallFirst || hasBeenRecalled(memory);

    return canBeRecalled && areAllConfident && shownWords.length < mostWords;
  });
}

function findNextWord(options: NewMaterialOptions, character: Character, newCharacters: Character[]): Word | undefined {
  const { library, learner } = options;
  const candidates = character.wordTexts.flatMap(text => library.findWord(text) ?? []).filter(word => !learner.isWordShown(word.text));

  return character.script === 'kanji'
    ? findNextKanjiWord(options, character, candidates, newCharacters)
    : candidates.find(word => listSymbolsInWord(library, word).every(symbol => {
      return learner.isIntroduced(symbol) || newCharacters.some(newCharacter => newCharacter.symbol === symbol);
    }));
}

/** 火山, but not the longer 小学生 or 七五三. */
function isSimpleCompound(word: Word): boolean {
  return isKanjiCompound(word) && word.text.length === 2;
}

function findNextKanjiWord(
  options: NewMaterialOptions, character: Character, candidates: Word[], newCharacters: Character[],
): Word | undefined {
  const { learner, scope, selection, now } = options;
  const { symbol } = character;
  const isMet = (other: string) => {
    return learner.isIntroduced(other) || other === REPETITION_MARK || newCharacters.some(newCharacter => newCharacter.symbol === other);
  };

  const suitableWords = candidates.filter(word => {
    return word.kanjiReadings[symbol] !== undefined && [...word.text].filter(isKanji).length <= MOST_KANJI_IN_WORD;
  });
  const metReadingKinds = new Set(listShownWords(options, character).map(word => word.kanjiReadings[symbol]?.kind));
  const showsNewReading = (word: Word) => !metReadingKinds.has(word.kanjiReadings[symbol].kind);
  const isFamiliar = (word: Word) => [...word.text].filter(isKanji).every(isMet);
  const familiarWords = suitableWords.filter(isFamiliar);
  const introducedAt = learner.getProgress(symbol)?.introducedAt ?? now;
  const hasWaitedLongEnough = now - introducedAt >= DAYS_BEFORE_UNFAMILIAR_KANJI * DAY;
  const isAskedFor = selection.asksOnlyAboutWords || scope.isAboutChosenSymbols;

  const unfamiliarWords = hasWaitedLongEnough || isAskedFor ? suitableWords.filter(word => !isFamiliar(word)) : [];

  // Compounds of two kanji first: they are most of written vocabulary, and each one teaches two kanji at work.
  return familiarWords.find(word => showsNewReading(word) && isSimpleCompound(word))
    ?? familiarWords.find(showsNewReading)
    ?? familiarWords.find(isSimpleCompound)
    ?? unfamiliarWords.find(isSimpleCompound)
    ?? familiarWords[0]
    ?? unfamiliarWords[0];
}

/** Kanji are met to read words with them, so new kanji wait while the words fall behind. */
function isTurnOfKanjiWords({ library, learner, scope }: NewMaterialOptions): boolean {
  if (scope.script !== 'kanji') {
    return false;
  }

  const shownKanjiWords = learner.shownWordTexts.filter(text => [...text].some(isKanji) && library.findWord(text) !== undefined);

  return shownKanjiWords.length < scope.pool.size * KANJI_WORDS_PER_CHARACTER;
}

// Everyday words

function countShownEverydayWords({ library, learner }: NewMaterialOptions, isCounted: (word: WordProgress) => boolean = () => true): number {
  const shownWords = library.everydayWords.flatMap(({ text }) => learner.getWordProgress(text) ?? []);

  return shownWords.filter(isCounted).length;
}

/** They keep pace with the characters, so that neither pushes the other out. */
function isTurnOfEverydayWords(options: NewMaterialOptions): boolean {
  return countShownEverydayWords(options) < options.scope.pool.size * EVERYDAY_WORDS_PER_CHARACTER;
}

function chooseEverydayWords(options: NewMaterialOptions): Word[] {
  const { library, learner, scope, selection, now } = options;

  if (!scope.includesEverydayWords || !selection.asksAboutEverydayWords) {
    return [];
  }

  const { newPerDay } = learner.settings.study;
  const shownToday = countShownEverydayWords(options, ({ shownAt }) => toDayKey(shownAt) === toDayKey(now));
  const share = selection.asksOnlyAboutEverydayWords ? 1 : MOST_EVERYDAY_SHARE_OF_NEW_WORDS;
  const remainingWordsToday = newPerDay - learner.getDay(now).introducedWordCount;
  const allowedToday = Math.max(0, Math.min(remainingWordsToday, Math.ceil(newPerDay * share) - shownToday));
  const spareCount = Math.floor(countSpareQuestions(options) / QUESTIONS_PER_NEW_WORD);
  const count = Math.min(allowedToday, spareCount, MOST_NEW_WORDS_PER_SESSION);

  return library.everydayWords.filter(({ text }) => !learner.isWordShown(text)).slice(0, count);
}
