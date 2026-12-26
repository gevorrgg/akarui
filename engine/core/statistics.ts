import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { KanjiLevel } from '../content/types.ts';
import { ALL_LEVELS } from '../content/ContentLibrary.ts';
import { DAY, getLocalDayNumber } from './dates.ts';
import type { ReviewRecord } from './learnerData.ts';
import type { Learner } from './Learner.ts';
import { average, sum } from './numbers.ts';
import { ALL_SKILLS, type Skill } from './skills.ts';

const PASSING_SCORE = 0.6;

/** The share of answers that were right after at least a day without practice. Null until there are any. */
export function getRetentionRate(reviews: ReviewRecord[]): number | null {
  const previousReviewTimes = new Map<string, number>();
  const outcomes: number[] = [];

  for (const { symbol, skill, reviewedAt, score } of reviews) {
    const key = `${symbol}-${skill}`;
    const previousTime = previousReviewTimes.get(key);
    const wasLongAgo = previousTime !== undefined && reviewedAt - previousTime >= DAY;

    if (wasLongAgo) {
      outcomes.push(score >= PASSING_SCORE ? 1 : 0);
    }

    previousReviewTimes.set(key, reviewedAt);
  }

  return outcomes.length > 0 ? average(outcomes) : null;
}

/** Count questions, not skill reviews: an answer can produce zero, one or several reviews. */
export function getAnswerTotals(learner: Learner): { answerCount: number; accuracy: number | null } {
  const days = Object.values(learner.days);
  const answerCount = sum(days.map(day => day.answerCount));
  const correctCount = sum(days.map(day => day.correctCount));

  return { answerCount, accuracy: answerCount > 0 ? correctCount / answerCount : null };
}

export function getTotalTime(learner: Learner): number {
  return sum(Object.values(learner.days).map(day => day.activeMilliseconds));
}

export function countLearned(learner: Learner): number {
  return learner.introducedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt).length;
}

export interface LevelProgress {
  level: KanjiLevel;
  learnedCount: number;
  startedCount: number;
  totalCount: number;
}

export function getProgressByLevel(learner: Learner, library: ContentLibrary): LevelProgress[] {
  return ALL_LEVELS.map(level => {
    const symbols = library.getSymbolsOfLevel(level);
    const startedSymbols = symbols.filter(symbol => learner.isIntroduced(symbol));
    const learnedSymbols = startedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt);

    return { level, totalCount: symbols.length, startedCount: startedSymbols.length, learnedCount: learnedSymbols.length };
  });
}

export function getAverageStrengthBySkill(learner: Learner, now: number): { skill: Skill; strength: number }[] {
  return ALL_SKILLS.flatMap(skill => {
    const practised = learner.introducedSymbols.filter(symbol => learner.getMemory(symbol, skill));

    if (practised.length === 0) {
      return [];
    }

    return [{ skill, strength: average(practised.map(symbol => learner.getStrength(symbol, skill, now))) }];
  });
}

export interface DifficultCharacter {
  symbol: string;
  missCount: number;
  weakestSkill: Skill;
}

/** Characters missed more than once, most often missed first. */
export function getDifficultCharacters(learner: Learner, count: number): DifficultCharacter[] {
  const characters = learner.introducedSymbols.map((symbol): DifficultCharacter => {
    const memories = Object.entries(learner.getProgress(symbol)!.memories) as [Skill, { lapseCount: number }][];
    const mostMissedFirst = memories.toSorted(([, first], [, second]) => second.lapseCount - first.lapseCount);
    const missCount = sum(memories.map(([, memory]) => memory.lapseCount));

    return { symbol, missCount, weakestSkill: mostMissedFirst[0]?.[0] ?? 'recognition' };
  });
  const difficult = characters.filter(({ missCount }) => missCount >= 2);

  return difficult.toSorted((first, second) => second.missCount - first.missCount).slice(0, count);
}

/** How many characters come due on each of the next days. The first entry includes everything overdue. */
export function getReviewForecast(learner: Learner, now: number, dayCount: number, getNextReview: (symbol: string) => number | null): number[] {
  const counts = Array.from({ length: dayCount }, () => 0);
  const today = getLocalDayNumber(now);

  for (const symbol of learner.introducedSymbols) {
    const nextReview = getNextReview(symbol);

    if (nextReview === null) {
      continue;
    }

    const dayIndex = Math.max(0, getLocalDayNumber(nextReview) - today);

    if (dayIndex < dayCount) {
      counts[dayIndex] += 1;
    }
  }

  return counts;
}
