/** Voluntary turns use the same route, eligibility and memory scheduler as ordinary Learn. */
import { currentPractice } from '../core/coursePractice.ts';
import type { Character } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import { toDayKey } from '../core/dates.ts';
import { MOST_NEW_CHARACTERS_PER_SESSION } from './learningPlan.ts';
import { remainingIntroductions } from './progress.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export interface CourseRhythm {
  newCharacters: number;
  newWords: number;
  practiceLeft: number;
  recovering: boolean;
  continued: boolean;
}

/** Tuning points, not mastery thresholds. Don't extrapolate from one or two answers. */
export function recallPace(recall: string) {
  const correct = recall.split('1').length - 1;
  const rate = recall.length < 5 ? 0.8 : correct / recall.length;
  if (rate >= 0.90) return { spacing: 5, batch: 5 };
  if (rate >= 0.75) return { spacing: 10, batch: 5 };
  if (rate >= 0.60) return { spacing: 16, batch: 3 };
  return { spacing: 24, batch: 1 };
}

/** A positive daily allocation sizes the first turns. Each subsequent start requests another
 * small turn, never a change to the saved allocation. Zero explicitly pauses introductions.
 */
export function courseRhythm(options: TrainingOptions): CourseRhythm | undefined {
  const { learner, profile, getNow = Date.now } = options;
  if (profile.source !== 'new-and-known' || options.onlySymbols || options.onlyLevel !== undefined
    || options.includesExtraExercises || Object.values(profile.exactQuestionCounts).some(count => count > 0)) return;
  const { script, newPerDay } = learner.settings.study;
  const now = getNow();
  const day = learner.getDay(now);
  const signal = currentPractice(learner.coursePractice, profile.id, script, now);
  const pace = recallPace(signal?.recall ?? '');
  const spaced = signal?.introducedCount === day.introducedCount ? signal.practiceCount : 0;
  const continued = day.introducedCount > 0 && learner.introducedSymbols.some(symbol => {
    const progress = learner.getProgress(symbol)!;
    return !progress.markedKnown && options.library.find(symbol)?.script === script && toDayKey(progress.introducedAt) === toDayKey(now);
  });
  // No separate one-question session for the tail of a goal-truncated block.
  const practiceLeft = continued && spaced + 1 < pace.spacing ? pace.spacing - spaced : 0;
  const remaining = remainingIntroductions(learner, now);
  const batch = Math.min(newPerDay, pace.batch);
  const recovering = pace.batch === 1 && practiceLeft > 0;
  return {
    continued, practiceLeft, recovering,
    newCharacters: practiceLeft ? 0 : Math.min(remaining || batch, batch),
    newWords: recovering ? 0 : Math.min(batch, Math.max(0, newPerDay - day.introducedWordCount) || batch),
  };
}

/** Mix the recent cohort with older, weak or flagged signs. Only used after scheduled work;
 * never use a bulk "already known" declaration as an invitation to drill an entire alphabet.
 */
export function practiceTargets(learner: Learner, eligible: ReadonlySet<Character>, recovering: boolean): Set<string> {
  const candidates = [...eligible].flatMap(({ symbol }) => {
    const progress = learner.getProgress(symbol)!;
    if (progress.markedKnown) return [];
    const memories = Object.values(progress.memories);
    const missed = memories.some(memory => !memory.wasLastAnswerCorrect);
    const priority = missed ? 3 : learner.isRepeatedMoreOften(symbol) ? 2 : memories.some(memory => memory.lapseCount) ? 1 : 0;
    const lastTest = Math.max(progress.introducedAt, ...memories.map(memory => memory.lastReviewedAt));
    return [{ symbol, introduced: progress.introducedAt, lastTest, priority }];
  });
  const recent = candidates.toSorted((left, right) => right.introduced - left.introduced).slice(0, MOST_NEW_CHARACTERS_PER_SESSION);
  const older = candidates.filter(candidate => !recent.includes(candidate))
    .sort((left, right) => right.priority - left.priority || left.lastTest - right.lastTest);
  const selection = [...recent, ...older.slice(0, recovering ? 5 : 3)];
  if (recovering) selection.sort((left, right) => right.priority - left.priority || left.lastTest - right.lastTest);
  return new Set(selection.slice(0, recovering ? 5 : selection.length).map(candidate => candidate.symbol));
}
