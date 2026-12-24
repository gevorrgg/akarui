import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { ALL_CATEGORIES, type Category } from '../../engine/core/categories.ts';
import { DAY } from '../../engine/core/dates.ts';
import { createProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { listExercises } from '../../engine/exercises/index.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { Session, type QuestionStep } from '../../engine/training/Session.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5, 4]);
});

function countBy(steps: QuestionStep[], getKey: (step: QuestionStep) => string): Record<string, number> {
  const counts: Record<string, number> = {};

  for (const step of steps) {
    const key = getKey(step);
    counts[key] = (counts[key] ?? 0) + 1;
  }

  return counts;
}

function createShares(shares: Partial<Record<Category, number>>): Record<Category, number> {
  return Object.fromEntries(ALL_CATEGORIES.map(category => [category, shares[category] ?? 0])) as Record<Category, number>;
}

describe('a session', () => {
  test('starts with an introduction, then asks about that character', () => {
    const learner = createLearner();
    const options = { library, learner, profile: createProfile({}), random: new RandomSource(3), hasAudio: true, getNow: () => START };
    const session = new Session(options);
    const firstStep = session.getNextStep();

    expect(firstStep.kind).toBe('introduction');
    expect(learner.introducedSymbols).toHaveLength(1);

    session.getNextStep();
    const thirdStep = session.getNextStep();
    expect(thirdStep.kind).toBe('question');
  });

  test('keeps the exact percentages the learner chose', () => {
    const learner = createLearner({ newPerDay: 30 });
    simulateLearner({ library, learner, dayCount: 12, getSuccessChance: () => 0.9 });

    const categoryShares = createShares({ writing: 30, reading: 25, listening: 20, recognition: 15, vocabulary: 10 });
    const profile = { categoryShares, questionCount: 100, adaptsToWeakSkills: false };
    const steps = simulateLearner({ library, learner, profile, dayCount: 1, getSuccessChance: () => 1 });
    const counts = countBy(steps, step => step.exercise.category);

    expect(counts).toEqual({ writing: 30, reading: 25, listening: 20, recognition: 15, vocabulary: 10 });
  });

  test('asks a missed character again after the chosen number of questions', () => {
    const learner = createLearner({ questionsBeforeRetry: 3 });
    simulateLearner({ library, learner, dayCount: 6, getSuccessChance: () => 1 });
    const options = { library, learner, profile: createProfile({}), random: new RandomSource(5), hasAudio: true, getNow: () => START + 20 * DAY };
    const session = new Session(options);
    let missed: QuestionStep | undefined;
    let retryPosition = -1;

    for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
      if (step.kind !== 'question') {
        continue;
      }

      if (step.isRetry) {
        retryPosition = session.results.length;
        expect(step.question.symbol).toBe(missed!.question.symbol);
        expect(step.question.skill).toBe(missed!.question.skill);
        expect(step.exercise.id).not.toBe(missed!.exercise.id);
      }

      const isFirstQuestion = missed === undefined;
      missed ??= step;
      const evaluation = isFirstQuestion ? evaluateGivingUp() : evaluateAnswer(step.question, getPerfectAnswer(step.question));
      session.recordAnswer(step, evaluation, isFirstQuestion ? 'again' : 'good', 5000);
    }

    // The missed question itself, then three others.
    expect(retryPosition).toBe(4);
  });

  test('respects the daily limit for new characters', () => {
    const learner = createLearner({ newPerDay: 2 });
    simulateLearner({ library, learner, dayCount: 1, getSuccessChance: () => 1 });
    simulateLearner({ library, learner, dayCount: 1, getSuccessChance: () => 1, seed: 2 });

    expect(learner.introducedSymbols.length).toBeLessThanOrEqual(2);
  });

  test('uses no listening exercise without a Japanese voice', () => {
    const learner = createLearner();
    const steps = simulateLearner({ library, learner, dayCount: 15, hasAudio: false, getSuccessChance: () => 0.9 });

    expect(steps.some(step => step.exercise.needsAudio || step.question.skill === 'listening')).toBe(false);
  });

  test('gives a reason for every question', () => {
    const learner = createLearner();
    const steps = simulateLearner({ library, learner, dayCount: 10, getSuccessChance: () => 0.8 });
    const reasons = countBy(steps, step => step.reason.split(' ').at(-2)!);

    expect(steps.every(step => step.reason.length > 10)).toBe(true);
    expect(Object.keys(reasons).length).toBeGreaterThan(2);
  });
});

describe('over weeks', () => {
  test('a forgotten skill gets more practice', () => {
    const profile = { adaptsToWeakSkills: true, questionCount: 25 };
    const struggling = simulateLearner({
      library, learner: createLearner(), profile, dayCount: 40,
      getSuccessChance: step => step.question.skill === 'kunyomi' ? 0.35 : 0.95,
    });
    const balanced = simulateLearner({ library, learner: createLearner(), profile, dayCount: 40, getSuccessChance: () => 0.93 });

    const getKunyomiShare = (steps: QuestionStep[]) => (countBy(steps, step => step.question.skill).kunyomi ?? 0) / steps.length;
    expect(getKunyomiShare(struggling)).toBeGreaterThan(getKunyomiShare(balanced) * 1.7);
  });

  test('every kanji exercise is used and characters become learned', () => {
    const learner = createLearner();
    const steps = simulateLearner({ library, learner, dayCount: 75, profile: { questionCount: 40 }, getSuccessChance: () => 0.93 });
    const usedIds = new Set(steps.map(step => step.exercise.id));
    const unusedIds = listExercises('kanji').map(exercise => exercise.id).filter(id => !usedIds.has(id));
    const learnedCount = learner.introducedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt).length;

    console.log(`${steps.length} questions, ${learner.introducedSymbols.length} introduced, ${learnedCount} learned`);
    expect(unusedIds).toEqual([]);
    expect(learnedCount).toBeGreaterThan(70);
  });

  test.each(['hiragana', 'katakana'] as const)('%s can be learned from nothing', script => {
    const learner = createLearner({ script, kanaGroups: ['basic', 'voiced', 'combined'], newPerDay: 10 });
    const steps = simulateLearner({ library, learner, dayCount: 45, profile: { questionCount: 40 }, getSuccessChance: () => 0.93 });
    const usedIds = new Set(steps.map(step => step.exercise.id));
    const learnedCount = learner.introducedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt).length;

    console.log(script, `${learner.introducedSymbols.length} introduced, ${learnedCount} learned, unused:`, listExercises(script).filter(({ id }) => !usedIds.has(id)).map(({ id }) => id));
    expect(steps.every(step => step.exercise.scripts.includes(script))).toBe(true);
    expect(learnedCount).toBeGreaterThan(60);
  });

  test('choosing a question stays fast with a thousand characters', async () => {
    const wholeLibrary = await loadLibrary([5, 4, 3, 2]);
    const learner = createLearner({ levels: [5, 4, 3, 2] });

    for (const { symbol } of wholeLibrary.getLoadedKanji().slice(0, 1000)) {
      learner.markAsKnown(symbol, wholeLibrary.getSkills(wholeLibrary.get(symbol)), START - 30 * DAY);
    }

    const startedAt = performance.now();
    const steps = simulateLearner({ library: wholeLibrary, learner, dayCount: 1, getSuccessChance: () => 0.9 });
    const millisecondsPerQuestion = (performance.now() - startedAt) / steps.length;

    console.log(`${millisecondsPerQuestion.toFixed(1)} ms per question`);
    expect(millisecondsPerQuestion).toBeLessThan(120);
  });
});
