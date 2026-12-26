/**
 * The stars of a character: one for each thing the learner can do with it. They show progress and never
 * steer the plan. A star needs an answer without options, and a miss takes it away until the next right answer.
 */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { Skill } from '../core/skills.ts';
import { DAYS_UNTIL_CONFIDENT, isConfidentlyRead, isHeldInMemory } from './learningPlan.ts';

export interface Mastery {
  starCount: number;
  mostStars: number;
  /** "Known: meaning, reading. Next: write it from memory." */
  description: string;
}

interface Goal {
  name: string;
  /** What to do to reach it, after "Next: ". */
  nextStep: string;
  isReached: boolean;
}

/** What each star of a kanji stands for, in the order the stars are shown. */
export const KANJI_STAR_NAMES = ['meaning', 'reading', 'writing', 'words'] as const;
const KANA_STAR_NAMES = ['sound', 'writing', 'words'] as const;

/**
 * Says what the stars of a kanji stand for, where a page shows them without the page of the character:
 * "One star each for meaning, reading, writing and words."
 */
export function describeKanjiStars(): string {
  return describeStars(KANJI_STAR_NAMES);
}

/** Kana recognise sounds directly, without separate meaning and reading stars. */
export function describeKanaStars(): string {
  return 'One star each for sound and writing, plus one for words if available.';
}

function describeStars(names: readonly string[]): string {
  const allButLast = names.slice(0, -1).join(', ');

  return `One star each for ${allButLast} and ${names.at(-1)}.`;
}

export function getMastery(learner: Learner, library: ContentLibrary, character: Character): Mastery {
  const goals = character.script === 'kanji' ? listKanjiGoals(learner, library, character) : listKanaGoals(learner, library, character);

  return { starCount: goals.filter(({ isReached }) => isReached).length, mostStars: goals.length, description: describeGoals(goals) };
}

function listKanjiGoals(learner: Learner, library: ContentLibrary, character: Character): Goal[] {
  const { symbol } = character;
  const holds = (skill: Skill) => isHeldInMemory(learner.getMemory(symbol, skill));
  const isReadInWord = learner.shownWordsWith(symbol).some(({ reading }) => isHeldInMemory(reading));

  return [
    { name: KANJI_STAR_NAMES[0], nextStep: 'recall its meaning', isReached: holds('meaning') },
    { name: KANJI_STAR_NAMES[1], nextStep: 'recall a reading', isReached: holds('onyomi') || holds('kunyomi') || isReadInWord },
    { name: KANJI_STAR_NAMES[2], nextStep: 'write it from memory', isReached: holds('writing') },
    describeWordGoal(learner, library, character),
  ];
}

function listKanaGoals(learner: Learner, library: ContentLibrary, character: Character): Goal[] {
  const holds = (skill: Skill) => isHeldInMemory(learner.getMemory(character.symbol, skill));
  const goals: Goal[] = [
    { name: KANA_STAR_NAMES[0], nextStep: 'recall its sound', isReached: holds('recognition') },
    { name: KANA_STAR_NAMES[1], nextStep: 'write it from memory', isReached: holds('writing') },
  ];

  if (character.wordTexts.length > 0) {
    goals.push(describeWordGoal(learner, library, character));
  }

  return goals;
}

function describeWordGoal(learner: Learner, library: ContentLibrary, { symbol }: Character): Goal {
  const wordTexts = new Set(library.getWordsFor(symbol).map(({ text }) => text));
  const isReached = learner.shownWordsWith(symbol).some(progress => wordTexts.has(progress.text) && isConfidentlyRead(progress));

  return { name: 'words', nextStep: `read a word with it on ${DAYS_UNTIL_CONFIDENT} different days`, isReached };
}

function describeGoals(goals: Goal[]): string {
  const reachedNames = goals.filter(({ isReached }) => isReached).map(({ name }) => name);
  const next = goals.find(({ isReached }) => !isReached);
  const known = reachedNames.length > 0 ? `Known: ${reachedNames.join(', ')}.` : '';

  return [known, next ? `Next: ${next.nextStep}.` : ''].filter(sentence => sentence !== '').join(' ');
}
