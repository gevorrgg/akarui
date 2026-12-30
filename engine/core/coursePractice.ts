import type { Script } from '../content/types.ts';
import { toDayKey } from './dates.ts';

/** A bounded, local-day signal for the next voluntary turn. Not a second memory model. */
export interface CoursePractice {
  script: Script;
  profileId: string;
  answeredAt: number;
  introducedCount: number;
  practiceCount: number;
  /** One bit per independent first attempt, oldest first. */
  recall: string;
}

export interface CourseAttempt {
  profileId: string;
  script: Script;
  independent: boolean;
  consolidating: boolean;
}

/** A new route or day gets a fresh start. A new cohort resets spacing, not recent accuracy. */
export function currentPractice(previous: CoursePractice | undefined, profileId: string, script: Script, now: number) {
  if (previous?.profileId === profileId && previous.script === script && toDayKey(previous.answeredAt) === toDayKey(now)) {
    return previous;
  }
}

export function afterCourseAnswer(
  previous: CoursePractice | undefined, attempt: CourseAttempt, answeredAt: number, introducedCount: number, correct: boolean,
): CoursePractice {
  const { script, profileId } = attempt;
  const current = currentPractice(previous, profileId, script, answeredAt);
  const spaced = current?.introducedCount === introducedCount ? current.practiceCount : 0;
  const history = current?.recall ?? '';
  return {
    script, profileId, answeredAt, introducedCount,
    practiceCount: spaced + (attempt.consolidating ? 1 : 0),
    recall: attempt.independent ? (history + (correct ? '1' : '0')).slice(-20) : history,
  };
}
