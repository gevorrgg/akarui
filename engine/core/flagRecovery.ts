/** Recovery evidence belongs to a particular flag, not to the card's lifetime statistics. */
import { toDayKey } from './dates.ts';
import type { RepeatMark } from './learnerData.ts';
import type { Memory } from './memory.ts';

export interface Recovery {
  /** A lapse invalidates earlier successes on both devices. */
  resetAt: number;
  successes: Record<string, number[]>;
}

const PRACTICE_DAYS = 3;
const MINIMUM_STABILITY_DAYS = 7;

/** Retain only the last three distinct local practice days for each tested skill. */
function recentDays(attempts: number[], resetAt: number): number[] {
  const days = new Map<string, number>();
  for (const time of attempts.filter(time => time > resetAt).sort((left, right) => left - right)) {
    days.set(toDayKey(time), time);
  }
  return [...days.values()].slice(-PRACTICE_DAYS);
}

export function mergeRecovery(first: Recovery, second: Recovery): Recovery {
  const resetAt = Math.max(first.resetAt, second.resetAt);
  const skills = new Set([...Object.keys(first.successes), ...Object.keys(second.successes)]);
  const successes = Object.fromEntries([...skills].map(skill => [skill,
    recentDays([...(first.successes[skill] ?? []), ...(second.successes[skill] ?? [])], resetAt)]));
  return { resetAt, successes };
}

/** Three days on one skill never make up for an outstanding miss on another. An answer with
 * guidance cannot retire a flag; the FSRS stability threshold also rules out fragile recoveries.
 */
export function afterPractice(mark: RepeatMark, skill: string, memories: Record<string, Memory | null | undefined>,
  now: number, correct: boolean): RepeatMark {
  if (!mark.isMarked || now <= mark.changedAt) return mark;
  const recovery = mark.recovery ?? { resetAt: mark.changedAt, successes: {} };
  if (!correct) return { ...mark, recovery: { resetAt: now, successes: {} } };
  const days = recentDays([...(recovery.successes[skill] ?? []), now], recovery.resetAt);
  const memory = memories[skill];
  const successes = { ...recovery.successes, [skill]: days };
  const unresolved = Object.entries(memories).some(([name, other]) => other &&
    (!other.wasLastAnswerCorrect || (other.lapseCount > 0 && (other.rightDayCount ?? 0) < PRACTICE_DAYS
      && (successes[name]?.length ?? 0) < PRACTICE_DAYS)));
  if (memory && days.length >= PRACTICE_DAYS && memory.stability >= MINIMUM_STABILITY_DAYS && !unresolved) {
    return { isMarked: false, changedAt: now };
  }
  return { ...mark, recovery: { ...recovery, successes } };
}
