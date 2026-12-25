/** What to study today, and finding characters by what the learner knows about them. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, Script } from '../content/types.ts';
import { normalizeReading, withoutOkuriganaDot } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import { isDue, MASTERED_STRENGTH } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import { getNextReviewOf } from './scheduledReviews.ts';
import { listChosenSymbols } from './studyList.ts';

export type CardFilter = 'all' | 'studying' | 'strong' | 'unseen';

export function getScript(symbol: string, library: ContentLibrary): Script {
  return library.find(symbol)?.script ?? 'kanji';
}

/**
 * The skills a character is judged by. Readings are learned through words, so a reading that none of
 * its words has shown yet does not count against a character whose other reading is known.
 */
export function getStudiedSkills(learner: Learner, library: ContentLibrary, character: Character): Skill[] {
  const isPractised = (skill: Skill) => learner.getMemory(character.symbol, skill) !== undefined;
  const skills = library.getSkills(character);
  const knowsOneReading = isPractised('onyomi') || isPractised('kunyomi');

  return skills.filter(skill => {
    const isReading = skill === 'onyomi' || skill === 'kunyomi';

    return !isReading || !knowsOneReading || isPractised(skill);
  });
}

/** Average strength from what has been practised. Works even before a kanji's details are loaded. */
export function getOverallStrength(learner: Learner, library: ContentLibrary, symbol: string, now: number): number {
  const character = library.find(symbol);
  const practisedSkills = Object.keys(learner.getProgress(symbol)?.memories ?? {}) as Skill[];
  const skills = character ? getStudiedSkills(learner, library, character) : practisedSkills;

  return learner.summarize(symbol, skills, now).averageStrength;
}

export interface TodaysWork {
  dueSymbols: string[];
  newSymbols: string[];
  /** Common kana words to review. Only while studying kanji. */
  dueEverydayWords: string[];
}

/** The learning plan: the kanji the learner chose, then every kanji of the levels, easiest first, in the order of the lessons. */
export function listStudiedKanji(library: ContentLibrary, learner: Learner): string[] {
  const easiestFirst = learner.settings.study.levels.toSorted((first, second) => second - first);

  return [...new Set([...listChosenSymbols(learner), ...easiestFirst.flatMap(level => library.getSymbolsOfLevel(level))])];
}

function listStudiedSymbols(library: ContentLibrary, learner: Learner): string[] {
  const { script, kanaGroups } = learner.settings.study;

  if (script === 'kanji') {
    return listStudiedKanji(library, learner);
  }

  const kana: Character[] = library.getKana(script).filter(({ kanaGroup }) => kanaGroups.includes(kanaGroup));

  return kana.map(({ symbol }) => symbol);
}

export function getTodaysWork(library: ContentLibrary, learner: Learner, now: number, hasAudio: boolean): TodaysWork {
  const studiedSymbols = listStudiedSymbols(library, learner);
  const remainingNewCount = Math.max(0, learner.settings.study.newPerDay - learner.getDay(now).introducedCount);
  const unseenSymbols = studiedSymbols.filter(symbol => !learner.isIntroduced(symbol));
  const introducedSymbols = studiedSymbols.filter(symbol => learner.isIntroduced(symbol));

  const dueSymbols = introducedSymbols.filter(symbol => {
    const nextReviewAt = getNextReviewOf(learner, library, symbol, learner.settings.study.script, hasAudio);

    return nextReviewAt !== null && nextReviewAt <= now;
  });

  const dueEverydayWords = learner.settings.study.script === 'kanji' ? listDueEverydayWords(library, learner, now) : [];

  return { dueSymbols, newSymbols: unseenSymbols.slice(0, remainingNewCount), dueEverydayWords };
}

function listDueEverydayWords(library: ContentLibrary, learner: Learner, now: number): string[] {
  return library.everydayWords.map(({ text }) => text).filter(text => {
    const progress = learner.getWordProgress(text);

    return progress?.meaning ? isDue(progress.meaning, learner.getReviewPolicy([...text]), now) : false;
  });
}

export function matchesFilter(symbol: string, filter: CardFilter, learner: Learner, library: ContentLibrary, now: number): boolean {
  const isIntroduced = learner.isIntroduced(symbol);

  if (filter === 'all') {
    return true;
  }

  if (filter === 'unseen') {
    return !isIntroduced;
  }

  if (!isIntroduced) {
    return false;
  }

  const isStrong = getOverallStrength(learner, library, symbol, now) >= MASTERED_STRENGTH;

  return filter === 'strong' ? isStrong : !isStrong;
}

/** Finds by the character itself, its reading in kana or Latin letters, or its meaning. */
function matchesSearch(character: Character, search: string, searchedReading: string): boolean {
  const { symbol, meanings, onReadings, kunReadings, romaji } = character;

  if (search.includes(symbol) || romaji === search) {
    return true;
  }

  const hasMeaning = meanings.some(meaning => meaning.toLowerCase().split(/[^a-z]+/).some(word => word === search) || meaning === search);
  const readings = [...onReadings, ...kunReadings.map(withoutOkuriganaDot)].map(normalizeReading);

  return hasMeaning || readings.includes(searchedReading);
}

export function searchCharacters(library: ContentLibrary, search: string): string[] {
  const normalizedSearch = search.trim().toLowerCase();
  const searchedReading = normalizeReading(normalizedSearch);
  const characters = [...library.getKana('hiragana'), ...library.getKana('katakana'), ...library.getLoadedKanji()];
  const matches = characters.filter(character => matchesSearch(character, normalizedSearch, searchedReading));

  return matches.map(({ symbol }) => symbol);
}
