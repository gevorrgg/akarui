/** The words the engine puts in front of the learner, the same on every platform. */
import { CATEGORY_NAMES, type Category } from '../core/categories.ts';
import type { Rating } from '../core/memory.ts';
import type { Exercise } from '../exercises/types.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import { TRAP_EXPLANATIONS } from '../questions/traps.ts';
import type { Evaluation, Trap } from '../questions/types.ts';

export const RATING_LABELS: Record<Rating, string> = { again: 'Again', hard: 'Hard', good: 'Good', easy: 'Easy' };

const CORRECT_SCORE = 0.85;
const COMMON_TRAP_COUNT = 4;

export function capitalize(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}

export function formatPercentage(share: number | null): string {
  if (share === null) {
    return '–';
  }

  return `${Math.round(share * 100)}%`;
}

export function describeWork(dueCount: number, newCount: number, isReviewOnly: boolean): string {
  const parts: string[] = [];

  if (dueCount > 0) {
    parts.push(`${dueCount} to review`);
  }

  if (newCount > 0 && !isReviewOnly) {
    parts.push(`${newCount} new`);
  }

  if (parts.length === 0) {
    return 'All reviews done. Extra practice is always there.';
  }

  return parts.join(' · ');
}

export function describeHeadline(evaluation: Evaluation, hasGivenUp: boolean): string {
  if (evaluation.score >= CORRECT_SCORE) {
    return 'Correct';
  }

  if (isPassed(evaluation)) {
    return 'Mostly right';
  }

  return hasGivenUp ? 'Here is the answer' : 'Not this time';
}

export function describeTone(evaluation: Evaluation): 'good' | 'fair' | 'missed' {
  if (evaluation.score >= CORRECT_SCORE) {
    return 'good';
  }

  return isPassed(evaluation) ? 'fair' : 'missed';
}

export function describeTrapAdvice(traps: Trap[]): string {
  const [firstTrap] = traps;

  return firstTrap ? TRAP_EXPLANATIONS[firstTrap].advice : '';
}

export function describeCommonTraps(traps: Record<string, number>): unknown[] {
  const trapsByCount = Object.entries(traps).toSorted(([, first], [, second]) => second - first);
  const mostCommonTraps = trapsByCount.slice(0, COMMON_TRAP_COUNT) as [Trap, number][];

  return mostCommonTraps.map(([trap, count]) => {
    const { name, advice } = TRAP_EXPLANATIONS[trap];

    return { trap, name, advice, count };
  });
}

export interface ExercisePresentation {
  id: string;
  name: string;
  category: Category;
  categoryName: string;
  description: string;
  trains: string;
  answerMode: Exercise['answerMode'];
  cognitiveLoad: number;
  needsAudio: boolean;
}

export function presentExercise(exercise: Exercise): ExercisePresentation {
  const { id, name, category, description, trains, answerMode, cognitiveLoad, needsAudio = false } = exercise;

  return { id, name, category, categoryName: CATEGORY_NAMES[category], description, trains, answerMode, cognitiveLoad, needsAudio };
}
