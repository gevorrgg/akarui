import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { ALL_CATEGORIES, type Category } from '../../engine/core/categories.ts';
import { DAY } from '../../engine/core/dates.ts';
import { createProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { listCoreExerciseIds } from '../../engine/training/learningPlan.ts';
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
  test('starts writing the new character immediately after its card', () => {
    const learner = createLearner();
    const options = { library, learner, profile: createProfile({}), random: new RandomSource(3), hasAudio: true, getNow: () => START };
    const session = new Session(options);
    let step = session.getNextStep();

    expect(step.kind).toBe('introduction');
    expect(learner.introducedSymbols).toEqual([]);

    while (step.kind === 'introduction') {
      step = session.getNextStep();
    }

    expect(learner.introducedSymbols).toEqual(session.introducedCharacters.map(({ symbol }) => symbol));

    expect(step).toMatchObject({ kind: 'question', introductionCheck: 'guided', exercise: { id: 'trace' } });
  });

  test('a kind with a share of 0% stays out, and a large share brings its kind in', () => {
    const learner = createLearner({ newPerDay: 30 });
    simulateLearner({ library, learner, dayCount: 20, getSuccessChance: () => 0.9 });

    const categoryShares = createShares({ writing: 80, reading: 20 });
    const steps = simulateLearner({ library, learner, profile: { categoryShares }, firstDay: 20, dayCount: 1, getSuccessChance: () => 1 });
    const counts = countBy(steps, step => step.exercise.category);

    expect(Object.keys(counts).filter(category => category !== 'writing' && category !== 'reading')).toEqual([]);
    expect(counts.writing).toBeGreaterThan(0);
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

      if (step.introductionCheck) {
        session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
        continue;
      }

      if (step.isRetry) {
        retryPosition = session.results.length;
        expect(step.question.symbol).toBe(missed!.question.symbol);
        expect(step.question.skill).toBe(missed!.question.skill);
        expect(session.exercises).toContain(step.exercise);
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
});

describe('over weeks', () => {
  test('trouble with writing gets more writing practice, and does not hold reading back', () => {
    const study = (getSuccessChance: (step: QuestionStep) => number) => {
      const learner = createLearner();
      const steps = simulateLearner({ library, learner, dayCount: 40, sessionsPerDay: 3, getSuccessChance });

      return { writingShare: (countBy(steps, step => step.exercise.category).writing ?? 0) / steps.length, wordCount: learner.shownWordTexts.length };
    };
    const struggling = study(step => step.question.skill === 'writing' ? 0.45 : 0.93);
    const balanced = study(() => 0.93);

    expect(struggling.writingShare).toBeGreaterThan(balanced.writingShare * 1.2);
    expect(struggling.wordCount).toBeGreaterThan(balanced.wordCount * 0.5);
  });

  test('every core kanji exercise is used, no extra one, and characters become learned', () => {
    const learner = createLearner({ script: 'kanji' });
    for (const card of [...library.getKana('hiragana'), ...library.getKana('katakana')]) {
      learner.markMissingSkillsAsKnown(card.symbol, library.getSkills(card), START - DAY);
    }
    const steps = simulateLearner({ library, learner, dayCount: 60, sessionsPerDay: 3, getSuccessChance: () => 0.93 });
    const usedIds = [...new Set(steps.map(step => step.exercise.id))];
    const learnedCount = library.getLoadedKanji().filter(card => learner.getProgress(card.symbol)?.learnedAt).length;

    expect(usedIds.sort()).toEqual(listCoreExerciseIds('kanji').toSorted());
    expect(learnedCount).toBeGreaterThan(60);
  });

  test.each(['hiragana', 'katakana'] as const)('%s can be learned from nothing', script => {
    const learner = createLearner({ script, kanaGroups: ['basic', 'voiced', 'combined'], newPerDay: 10 });
    const steps = simulateLearner({ library, learner, dayCount: 45, profile: { questionCount: 40 }, getSuccessChance: () => 0.93 });
    const learnedCount = learner.introducedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt).length;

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
