/** What to study today, and finding characters by what the learner knows about them. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { getNextKanaRow, getStudyKanaRows, type KanaScript } from '../content/kanaRows.ts';
import type { Character, Script } from '../content/types.ts';
import { toDayKey } from '../core/dates.ts';
import { findEnglishStem } from '../core/englishStem.ts';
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

  return getStudyKanaRows(script, kanaGroups).flatMap(row => row.symbols);
}

export function remainingIntroductions(learner: Learner, now: number): number {
  return Math.max(0, learner.settings.study.newPerDay - learner.getDay(now).introducedCount);
}

export function listCharactersMetToday(library: ContentLibrary, learner: Learner, now: number): Character[] {
  const today = toDayKey(now);

  return learner.introducedSymbols
    .filter(symbol => toDayKey(learner.getProgress(symbol)!.introducedAt) === today)
    .flatMap(symbol => library.find(symbol) ?? []);
}

export function lookAlike(first: Character, second: Character): boolean {
  return first.similar.includes(second.symbol) || second.similar.includes(first.symbol);
}

/** One row per turn. Continuous Learn teaches a contrast after spaced practice; other
 * callers retain the ordinary daily allowance and separation between similar rows. */
export function listNewKanaToday(library: ContentLibrary, learner: Learner, script: KanaScript, now: number, allowance?: number): Character[] {
  const remaining = allowance ?? remainingIntroductions(learner, now);
  const row = getNextKanaRow(script, learner.settings.study.kanaGroups, symbol => learner.isIntroduced(symbol));

  if (!row || remaining === 0) {
    return [];
  }

  const unseen = row.symbols.filter(symbol => !learner.isIntroduced(symbol)).map(symbol => library.get(symbol));
  if (allowance !== undefined) return unseen.slice(0, remaining);
  const otherRowsToday = listCharactersMetToday(library, learner, now).filter(character => !row.symbols.includes(character.symbol));
  const conflictsWithEarlierRow = unseen.some(candidate => otherRowsToday.some(met => lookAlike(met, candidate)));

  return conflictsWithEarlierRow ? [] : unseen.slice(0, remaining);
}

export function getTodaysWork(library: ContentLibrary, learner: Learner, now: number, hasAudio: boolean): TodaysWork {
  const { script } = learner.settings.study;
  const studiedSymbols = listStudiedSymbols(library, learner);
  const newSymbols = script === 'kanji'
    ? studiedSymbols.filter(symbol => !learner.isIntroduced(symbol)).slice(0, remainingIntroductions(learner, now))
    : listNewKanaToday(library, learner, script, now).map(character => character.symbol);
  const introducedSymbols = studiedSymbols.filter(symbol => learner.isIntroduced(symbol));

  const dueSymbols = introducedSymbols.filter(symbol => {
    const nextReviewAt = getNextReviewOf(learner, library, symbol, script, hasAudio);

    return nextReviewAt !== null && nextReviewAt <= now;
  });

  const dueEverydayWords = script === 'kanji' ? listDueEverydayWords(library, learner, now) : [];

  return { dueSymbols, newSymbols, dueEverydayWords };
}

function listDueEverydayWords(library: ContentLibrary, learner: Learner, now: number): string[] {
  return library.everydayWords.map(({ text }) => text).filter(text => {
    const progress = learner.getWordProgress(text);

    return progress?.meaning ? isDue(progress.meaning, learner.getReviewPolicy([...text], text), now) : false;
  });
}

export function matchesFilter(filter: CardFilter, isIntroduced: boolean, strength: number): boolean {
  if (filter === 'all') {
    return true;
  }

  if (filter === 'unseen') {
    return !isIntroduced;
  }

  if (!isIntroduced) {
    return false;
  }

  const isStrong = strength >= MASTERED_STRENGTH;

  return filter === 'strong' ? isStrong : !isStrong;
}

/** What was searched for, in the forms a character is compared with. */
interface Search {
  text: string;
  /** The search read as kana, for readings. */
  reading: string;
  /** The search as an English stem, so that "hesitation" finds the meaning "hesitate". */
  stem: string;
}

/** Finds by the character itself, its reading in kana or Latin letters, or its meaning. */
function matchesSearch(character: Character, search: Search): boolean {
  const { symbol, meanings, onReadings, kunReadings, romaji } = character;

  if (search.text.includes(symbol) || romaji === search.text) {
    return true;
  }

  const readings = [...onReadings, ...kunReadings.map(withoutOkuriganaDot)].map(normalizeReading);

  return meanings.some(meaning => hasMeaning(meaning, search)) || readings.includes(search.reading);
}

/** The whole meaning, or one of its words in any form: "hesitate" for "hesitation" or "hesitating". */
function hasMeaning(meaning: string, search: Search): boolean {
  const words = meaning.toLowerCase().split(/[^a-z]+/);

  return meaning === search.text || words.some(word => word === search.text || findEnglishStem(word) === search.stem);
}

export function searchCharacters(library: ContentLibrary, searchText: string, index?: Record<string, string>): string[] {
  const text = searchText.trim().toLowerCase();
  const search: Search = { text, reading: normalizeReading(text), stem: findEnglishStem(text) };
  const kana = [...library.getKana('hiragana'), ...library.getKana('katakana')];
  if (index) {
    const kanji = new Set([
      ...[...text].filter(symbol => library.getLevel(symbol) !== undefined),
      ...(index['r:' + search.reading] ?? ''),
      ...(index['m:' + search.text] ?? ''),
      ...(index['s:' + search.stem] ?? ''),
    ]);
    return [...kana.filter(character => matchesSearch(character, search)).map(card => card.symbol), ...kanji];
  }

  const characters = [...kana, ...library.getLoadedKanji()];
  const matches = characters.filter(character => matchesSearch(character, search));

  return matches.map(({ symbol }) => symbol);
}
