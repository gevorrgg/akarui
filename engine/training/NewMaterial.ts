/** Which new characters or words a session brings, and how many. docs/LEARNING.md explains the limits. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { findKanaFamily } from '../content/kanaRows.ts';
import type { Character, Word } from '../content/types.ts';
import { DAY, getStartOfDayAfter, toDayKey } from '../core/dates.ts';
import { isKanji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordProgress } from '../core/learnerData.ts';
import { clamp } from '../core/numbers.ts';
import { isKanjiCompound } from '../exercises/reading.ts';
import type { ExerciseSelection } from './ExerciseSelection.ts';
import {
  DAYS_BEFORE_UNFAMILIAR_KANJI, EVERYDAY_WORDS_PER_CHARACTER, hasBeenRecalled, isConfidentlyRead, KANJI_WORDS_PER_CHARACTER, MOST_EVERYDAY_SHARE_OF_NEW_WORDS,
  MOST_NEW_CHARACTERS_PER_SESSION, MOST_NEW_WORDS_PER_SESSION, QUESTIONS_PER_NEW_CHARACTER, QUESTIONS_PER_NEW_WORD, WORDLESS_CHARACTERS_BEFORE_WORDS,
  WORDS_PER_KANA, WORDS_PER_KANJI, writingShareLimit,
} from './learningPlan.ts';
import { listCharactersMetToday, lookAlike, remainingIntroductions } from './progress.ts';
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
    const characters = scope.listNewCharacters(options.now);

    return { ...NOTHING_NEW, characters, words: characters.length === 0 ? chooseWords(options) : [] };
  }

  // The beginner course gives the next available row priority over *new* words.
  // Due work and the daily limit can still leave a session with no new row.
  const kana = scope.script === 'kanji' ? undefined : chooseCharacters(options);
  if (kana?.length && shouldTeachRowBeforeWords(options, kana[0])) {
    return { ...NOTHING_NEW, characters: kana };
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

  const characters = kana ?? chooseCharacters(options);

  if (characters.length > 0) {
    return { ...NOTHING_NEW, characters };
  }

  const words = chooseWords(options);

  return words.length > 0 ? { ...NOTHING_NEW, words } : { ...NOTHING_NEW, everydayWords: chooseEverydayWords(options) };
}

/** Finish a family first. If there was only time for about one session yesterday, rotate
 * between word batches and new rows instead of leaving the next row waiting for days. */
function shouldTeachRowBeforeWords({ learner, now, questionCount }: NewMaterialOptions, first: Character): boolean {
  const { followsKanaCourse, kanaGroups } = learner.settings.study;
  if (followsKanaCourse === true) {
    return true;
  }

  const yesterday = learner.getDay(getStartOfDayAfter(now, -1));
  const oneSessionWithRetries = questionCount + Math.ceil(questionCount / 2);
  const hadOneWordDay = yesterday.answerCount <= oneSessionWithRetries && yesterday.introducedWordCount > 0 && yesterday.introducedCount === 0;
  if (hadOneWordDay && learner.getDay(now).introducedCount === 0) {
    return true;
  }

  const family = findKanaFamily(first.symbol);
  return family?.rows.some(row => {
    return kanaGroups.includes(row.group) && row.symbols.some(symbol => learner.isIntroduced(symbol));
  }) ?? false;
}

/** The learner started an exercise about words. Without any character yet, it needs both: characters, and words with them. */
function chooseForWordExercises(options: NewMaterialOptions): NewMaterial {
  const { scope } = options;

  if (scope.isAboutChosenSymbols) {
    const characters = scope.listNewCharacters(options.now);

    return { ...NOTHING_NEW, characters, words: chooseWords(options, characters) };
  }

  const characters = scope.pool.size === 0 ? chooseCharacters(options) : [];

  return { ...NOTHING_NEW, characters, words: chooseWords(options, characters) };
}

/** The questions of this session that what is already waiting leaves free. Writing counts only up to its share, so it does not hold reading back. */
function countSpareQuestions({ agenda, questionCount, scope }: NewMaterialOptions): number {
  const waiting = agenda.entries.filter(entry => entry.isWaiting);
  const writingCount = waiting.filter(isAboutWriting).length;
  const countedWriting = Math.min(writingCount, Math.floor(questionCount * writingShareLimit(scope.script)));

  return Math.max(0, questionCount - (waiting.length - writingCount) - countedWriting);
}

// Characters

function chooseCharacters(options: NewMaterialOptions): Character[] {
  const { learner, scope, now } = options;
  const spareQuestions = countSpareQuestions(options);

  // Reviews can postpone a row, but the length of the session never divides one.
  if (scope.script !== 'kanji') {
    return spareQuestions > 0 ? scope.listNewCharacters(now) : [];
  }

  const remainingToday = remainingIntroductions(learner, now);
  const comfortableCount = Math.floor(spareQuestions / QUESTIONS_PER_NEW_CHARACTER);
  const slowdown = Math.ceil(countShakyKanji(options) / 2);

  const isStartingFromNothing = scope.pool.size === 0;
  const fewest = isStartingFromNothing ? 1 : 0;
  const wantedCount = clamp(comfortableCount - slowdown, fewest, MOST_NEW_CHARACTERS_PER_SESSION);

  return chooseWithoutLookAlikes(options, Math.min(wantedCount, remainingToday));
}

/** Kanji whose meaning was never recalled without options. */
function countShakyKanji({ learner, scope, selection }: NewMaterialOptions): number {
  if (!selection.canPlan('type-meaning')) {
    return 0;
  }

  return [...scope.pool].filter(({ symbol }) => !hasBeenRecalled(learner.getMemory(symbol, 'meaning'))).length;
}

/** Characters that look alike would blur into each other when met on the same day, so one of them waits. */
function chooseWithoutLookAlikes({ library, learner, scope, now }: NewMaterialOptions, count: number): Character[] {
  const metToday = listCharactersMetToday(library, learner, now);
  const chosen: Character[] = [];

  for (const candidate of scope.listNewCharacters(now)) {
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
  const standaloneReadings: Word[] = [];

  for (const character of fewestWordsFirst) {
    if (words.size >= count) break;
    const isAlreadyServed = [...words].some(word => word.text.includes(character.symbol));
    const word = isAlreadyServed ? undefined : findNextWord(options, character, newCharacters);

    if (word && character.script === 'kanji' && word.text === character.symbol) {
      standaloneReadings.push(word);
    } else if (word) {
      words.add(word);
    }
  }

  // A word such as 九九 or 美しい teaches something the isolated sign cannot.
  // Keep a single-sign word as a fallback when little vocabulary is available.
  for (const reading of standaloneReadings) {
    if (words.size >= count) break;
    if (![...words].some(word => word.text.includes(reading.text))) words.add(reading);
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

  // Prefer known components, including repeated kanji and words with okurigana.
  const inContext = familiarWords.filter(word => word.text !== symbol);
  return inContext.find(word => showsNewReading(word) && isSimpleCompound(word))
    ?? inContext.find(showsNewReading)
    ?? inContext.find(isSimpleCompound)
    ?? inContext[0]
    ?? familiarWords.find(showsNewReading)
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
