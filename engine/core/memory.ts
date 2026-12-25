/**
 * The memory model: FSRS-5 with its published default weights. Every character has one memory
 * per skill. An evidence value weakens an update when the answer could have been guessed.
 */
import { DAY, getStartOfDayAfter, MINUTE, toDayKey } from './dates.ts';
import { clamp } from './numbers.ts';
import type { Skill } from './skills.ts';

export type Rating = 'again' | 'hard' | 'good' | 'easy';

export interface Memory {
  /** Days until the chance of recall falls to 90%. */
  stability: number;
  /** 1 (easy) to 10 (hard). */
  difficulty: number;
  lastReviewedAt: number;
  reviewCount: number;
  lapseCount: number;
  /** How often the answer was produced without options to choose from. */
  unaidedSuccessCount: number;
  wasLastAnswerCorrect: boolean;
  lastExerciseId: string;
  /**
   * On how many different days in a row of reviews it was answered right since the last miss. Missing
   * for what the learner knew already, and for memories from before this was counted.
   */
  rightDayCount?: number;
}

export interface ReviewEvent {
  rating: Rating;
  reviewedAt: number;
  /** 0 to 1: how conclusive this answer is. */
  evidence: number;
  isUnaided: boolean;
  exerciseId: string;
}

const RATING_VALUES: Record<Rating, number> = { again: 1, hard: 2, good: 3, easy: 4 };

/** FSRS-5 default weights w0 to w18, named by what they control. */
const INITIAL_STABILITY: Record<Rating, number> = { again: 0.40255, hard: 1.18385, good: 3.173, easy: 15.69105 };
const INITIAL_DIFFICULTY = { base: 7.1949, slope: 0.5345 };
const DIFFICULTY_CHANGE = { step: 1.4604, meanReversion: 0.0046 };
const RECALL_GROWTH = { scale: 1.54575, stabilityPower: 0.1192, forgettingBenefit: 1.01925 };
const LAPSE = { scale: 1.9395, difficultyPower: 0.11, stabilityPower: 0.29605, forgettingBenefit: 2.2698 };
const HARD_PENALTY = 0.2315;
const EASY_BONUS = 2.9898;
const SAME_DAY = { scale: 0.51655, offset: 0.6621 };

/**
 * The longest wait after right answers on one, two and three different days. FSRS lets several right
 * answers within one day add up to a wait of weeks, though they say little about tomorrow.
 */
const LONGEST_FIRST_WAITS_IN_DAYS = [1, 2, 7];

const FORGETTING_FACTOR = 19 / 81;
const SHORTEST_STABILITY = 0.1;
const LONGEST_STABILITY = 3650;

/** The chance, from 0 to 1, that the learner would remember right now. */
export function getRecallChance(memory: Memory, now: number): number {
  const elapsedDays = Math.max(0, now - memory.lastReviewedAt) / DAY;

  return Math.pow(1 + (FORGETTING_FACTOR * elapsedDays) / memory.stability, -0.5);
}

/** The learner's own scheduling preferences. */
export interface ReviewPolicy {
  /** The chance of recall at which a review is due. */
  desiredRetention: number;
  /** How long a forgotten character rests before it is due again. */
  relearningMinutes: number;
  longestIntervalDays: number;
}

/** When the chance of recall will have fallen to the desired retention. */
export function getNextReviewTime(memory: Memory, policy: ReviewPolicy): number {
  if (!memory.wasLastAnswerCorrect) {
    return memory.lastReviewedAt + policy.relearningMinutes * MINUTE;
  }

  const daysUntilForgotten = (memory.stability / FORGETTING_FACTOR) * (Math.pow(policy.desiredRetention, -2) - 1);
  const intervalInDays = Math.min(daysUntilForgotten, policy.longestIntervalDays);

  return Math.min(memory.lastReviewedAt + intervalInDays * DAY, getLatestFirstReview(memory));
}

/** By when a young memory has to prove itself again: from the morning of that day, at any hour. */
function getLatestFirstReview({ rightDayCount, lastReviewedAt }: Memory): number {
  const longestWait = rightDayCount ? LONGEST_FIRST_WAITS_IN_DAYS[rightDayCount - 1] : undefined;

  return longestWait === undefined ? Infinity : getStartOfDayAfter(lastReviewedAt, longestWait);
}

export function isDue(memory: Memory, policy: ReviewPolicy, now: number): boolean {
  return getNextReviewTime(memory, policy) <= now;
}

function getInitialDifficulty(ratingValue: number): number {
  const difficulty = INITIAL_DIFFICULTY.base - Math.exp(INITIAL_DIFFICULTY.slope * (ratingValue - 1)) + 1;

  return clamp(difficulty, 1, 10);
}

function getNextDifficulty(difficulty: number, ratingValue: number): number {
  const change = -DIFFICULTY_CHANGE.step * (ratingValue - 3);
  const dampedDifficulty = difficulty + (change * (10 - difficulty)) / 9;
  const easiestStart = getInitialDifficulty(RATING_VALUES.easy);
  const { meanReversion } = DIFFICULTY_CHANGE;

  return meanReversion * easiestStart + (1 - meanReversion) * dampedDifficulty;
}

function getStabilityAfterSuccess(memory: Memory, rating: Rating, recallChance: number): number {
  const { scale, stabilityPower, forgettingBenefit } = RECALL_GROWTH;
  const easeFactor = 11 - memory.difficulty;
  const saturation = Math.pow(memory.stability, -stabilityPower);
  const spacingBenefit = Math.exp(forgettingBenefit * (1 - recallChance)) - 1;
  const hardFactor = rating === 'hard' ? HARD_PENALTY : 1;
  const easyFactor = rating === 'easy' ? EASY_BONUS : 1;
  const growth = Math.exp(scale) * easeFactor * saturation * spacingBenefit * hardFactor * easyFactor;

  return memory.stability * (1 + growth);
}

function getStabilityAfterLapse(memory: Memory, recallChance: number): number {
  const { scale, difficultyPower, stabilityPower, forgettingBenefit } = LAPSE;
  const newStability = scale
    * Math.pow(memory.difficulty, -difficultyPower)
    * (Math.pow(memory.stability + 1, stabilityPower) - 1)
    * Math.exp(forgettingBenefit * (1 - recallChance));

  return Math.min(newStability, memory.stability);
}

function getFullStabilityUpdate(memory: Memory, event: ReviewEvent): number {
  const { rating, reviewedAt } = event;
  const ratingValue = RATING_VALUES[rating];
  const wasReviewedRecently = reviewedAt - memory.lastReviewedAt < DAY / 2;

  if (wasReviewedRecently) {
    const updated = memory.stability * Math.exp(SAME_DAY.scale * (ratingValue - 3 + SAME_DAY.offset));
    const isCorrect = rating !== 'again';

    return isCorrect ? Math.max(updated, memory.stability) : updated;
  }

  const recallChance = getRecallChance(memory, reviewedAt);

  if (rating === 'again') {
    return getStabilityAfterLapse(memory, recallChance);
  }

  return getStabilityAfterSuccess(memory, rating, recallChance);
}

function createMemory(event: ReviewEvent): Memory {
  const isCorrect = event.rating !== 'again';
  const initialStability = INITIAL_STABILITY[event.rating];
  const stability = isCorrect ? Math.max(0.2, initialStability * event.evidence) : initialStability;

  return {
    stability,
    difficulty: getInitialDifficulty(RATING_VALUES[event.rating]),
    lastReviewedAt: event.reviewedAt,
    reviewCount: 1,
    lapseCount: isCorrect ? 0 : 1,
    unaidedSuccessCount: isCorrect && event.isUnaided ? 1 : 0,
    wasLastAnswerCorrect: isCorrect,
    lastExerciseId: event.exerciseId,
    rightDayCount: isCorrect ? 1 : 0,
  };
}

/** Several right answers on one day count once, and a miss starts the count again. */
function countRightDays(memory: Memory, isCorrect: boolean, reviewedAt: number): number | undefined {
  if (!isCorrect) {
    return 0;
  }

  if (!memory.wasLastAnswerCorrect) {
    return 1;
  }

  const wasRightToday = toDayKey(memory.lastReviewedAt) === toDayKey(reviewedAt);

  return memory.rightDayCount === undefined || wasRightToday ? memory.rightDayCount : memory.rightDayCount + 1;
}

/**
 * Fills in the count for a memory saved before days were counted, where it is certain: if the last
 * answer was given on the day the material was first shown, it was right on one day at most.
 */
export function completeRightDayCount(memory: Memory, firstShownAt: number): Memory {
  const wasPractised = memory.lastExerciseId !== '';
  const isFromFirstDay = toDayKey(memory.lastReviewedAt) === toDayKey(firstShownAt);
  const isCountMissing = memory.rightDayCount === undefined;

  if (!isCountMissing || !wasPractised || !isFromFirstDay) {
    return memory;
  }

  return { ...memory, rightDayCount: memory.wasLastAnswerCorrect ? 1 : 0 };
}

export function updateMemory(memory: Memory | undefined, event: ReviewEvent): Memory {
  if (!memory) {
    return createMemory(event);
  }

  const isCorrect = event.rating !== 'again';
  const isUnaidedSuccess = isCorrect && event.isUnaided;

  const fullStability = Math.max(getFullStabilityUpdate(memory, event), SHORTEST_STABILITY);
  const stabilityRatio = fullStability / memory.stability;
  const weightedStability = memory.stability * Math.pow(stabilityRatio, event.evidence);

  const fullDifficulty = getNextDifficulty(memory.difficulty, RATING_VALUES[event.rating]);
  const weightedDifficulty = memory.difficulty + event.evidence * (fullDifficulty - memory.difficulty);

  return {
    stability: clamp(weightedStability, SHORTEST_STABILITY, LONGEST_STABILITY),
    difficulty: clamp(weightedDifficulty, 1, 10),
    lastReviewedAt: event.reviewedAt,
    reviewCount: memory.reviewCount + 1,
    lapseCount: memory.lapseCount + (isCorrect ? 0 : 1),
    unaidedSuccessCount: memory.unaidedSuccessCount + (isUnaidedSuccess ? 1 : 0),
    wasLastAnswerCorrect: isCorrect,
    lastExerciseId: event.exerciseId,
    rightDayCount: countRightDays(memory, isCorrect, event.reviewedAt),
  };
}

/** Skills that count as mastered only once the learner has produced the answer unaided. */
const SKILLS_NEEDING_PROOF = new Set<Skill>(['meaning', 'onyomi', 'kunyomi', 'writing', 'vocabulary']);
const STABILITY_AT_FULL_STRENGTH = 45;
const FORGOTTEN_FACTOR = 0.6;
export const STRENGTH_LIMIT_WITHOUT_PROOF = 0.55;
export const MASTERED_STRENGTH = 0.8;

/** 0 to 1: how lasting the memory is, reduced by how much of it has faded by now. */
export function getStrength(memory: Memory | undefined, skill: Skill, now: number): number {
  if (!memory) {
    return 0;
  }

  const durability = Math.min(1, Math.log1p(memory.stability) / Math.log1p(STABILITY_AT_FULL_STRENGTH));
  const freshness = Math.sqrt(getRecallChance(memory, now));
  const outcomeFactor = memory.wasLastAnswerCorrect ? 1 : FORGOTTEN_FACTOR;
  const strength = durability * freshness * outcomeFactor;

  const isUnproven = SKILLS_NEEDING_PROOF.has(skill) && memory.unaidedSuccessCount === 0;

  return isUnproven ? Math.min(strength, STRENGTH_LIMIT_WITHOUT_PROOF) : strength;
}
