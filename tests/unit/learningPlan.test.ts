/** The promises of docs/LEARNING.md, checked on whole sessions. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { Script } from '../../engine/content/types.ts';
import { DAY, toDayKey } from '../../engine/core/dates.ts';
import { isKanji } from '../../engine/core/kana.ts';
import type { Learner } from '../../engine/core/Learner.ts';
import { getNextReviewTime } from '../../engine/core/memory.ts';
import { createProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { ALL_EXERCISES } from '../../engine/exercises/index.ts';
import { isCoreExercise } from '../../engine/training/learningPlan.ts';
import { Session, type QuestionStep, type SessionStep } from '../../engine/training/Session.ts';
import { ShownMaterial } from './ShownMaterial.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5, 4]);
});

function listStepsOfOneSession(learner: Learner, now: number, seed = 1, onStep?: (step: SessionStep) => void): { steps: QuestionStep[]; introducedCount: number } {
  const steps: QuestionStep[] = [];
  let introducedCount = 0;
  const random = new RandomSource(seed);
  const session = new Session({ library, learner, profile: createProfile({}), random, hasAudio: true, getNow: () => now });

  for (let step: SessionStep = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
    onStep?.(step);

    if (step.kind === 'question') {
      if (!step.introductionCheck) {
        steps.push(step);
      }

      session.recordAnswer(step, { score: 1, traps: [], confusions: [], note: '', characterResults: [] }, 'good', 5000);
    } else {
      introducedCount += 1;
    }
  }

  return { steps, introducedCount };
}

describe('shown before asked', () => {
  const scripts: Script[] = ['kanji', 'hiragana', 'katakana'];
  const seeds = [1, 2, 3, 4, 5, 6];

  test.each(scripts.flatMap(script => seeds.map(seed => [script, seed] as const)))('%s, ordinary sessions, seed %i', (script, seed) => {
    const learner = createLearner({ script, kanaGroups: ['basic', 'voiced', 'combined'] });
    const shown = new ShownMaterial(library);
    simulateLearner({
      library, learner, seed, dayCount: 25, sessionsPerDay: 2, hasAudio: seed % 3 !== 0,
      getSuccessChance: () => 0.6 + 0.07 * (seed % 6), onStep: step => shown.check(step),
    });

    expect(shown.askedCount).toBeGreaterThan(300);
    expect(shown.violations).toEqual([]);
  });

  test.each(scripts)('%s, every extra exercise liked or started on its own', script => {
    const learner = createLearner({ script, kanaGroups: ['basic', 'voiced', 'combined'] });
    const shown = new ShownMaterial(library);
    const getSuccessChance = () => 0.85;
    const onStep = (step: SessionStep) => shown.check(step);
    const extraIds = ALL_EXERCISES.filter(({ id, scripts: suited }) => suited.includes(script) && !isCoreExercise(id, script)).map(({ id }) => id);
    learner.changeSettings('exercises', { liked: extraIds });
    simulateLearner({ library, learner, seed: 8, dayCount: 20, sessionsPerDay: 2, getSuccessChance, onStep });

    for (const id of extraIds) {
      const profile = { exactQuestionCounts: { [id]: 20 }, recallShare: 50 };
      simulateLearner({ library, learner, seed: 9, dayCount: 1, profile, includesExtraExercises: true, getSuccessChance, onStep });
    }

    expect(shown.violations).toEqual([]);
  });
});

describe('a card', () => {
  function startSession(learner: Learner, now = START): Session {
    return new Session({ library, learner, profile: createProfile({}), random: new RandomSource(3), hasAudio: true, getNow: () => now });
  }

  test('the session was closed on is still new, and is shown again', () => {
    const learner = createLearner();
    const card = startSession(learner).getNextStep();

    expect(card.kind).toBe('introduction');
    expect(learner.introducedSymbols).toEqual([]);
    expect(startSession(learner).getNextStep()).toEqual(card);
  });

  test('of something shown but never asked comes back before the first question about it', () => {
    const learner = createLearner({ newPerDay: 0 });
    ['一', '二', '三', '四'].forEach(symbol => learner.introduce(symbol, START));
    learner.showWord('一', START);
    const shown = new ShownMaterial(library);
    simulateLearner({ library, learner, dayCount: 3, getSuccessChance: () => 0.8, onStep: step => shown.check(step) });

    expect(shown.askedCount).toBeGreaterThan(0);
    expect(shown.violations).toEqual([]);
  });

  test('of something only ever missed comes back before it is asked in the next session', () => {
    const learner = createLearner({ newPerDay: 3 });
    simulateLearner({ library, learner, dayCount: 1, getSuccessChance: () => 0 });
    learner.changeSettings('study', { newPerDay: 0 });
    const missedSymbols = learner.introducedSymbols;
    const shown = new ShownMaterial(library);
    const { steps } = listStepsOfOneSession(learner, START + DAY, 1, step => shown.check(step));

    expect(missedSymbols.length).toBeGreaterThan(0);
    expect(steps.length).toBeGreaterThan(0);
    expect(shown.violations).toEqual([]);
  });

  test('marked as known at once does not use up a new word of the day', () => {
    const learner = createLearner();
    learner.markWordAsKnown('山', START);

    expect(learner.getDay(START).introducedWordCount).toBe(0);
  });

  test('is never skipped, however many sessions are closed early', () => {
    const learner = createLearner();
    const shown = new ShownMaterial(library);
    const random = new RandomSource(5);

    for (let round = 0; round < 60; round++) {
      const session = startSession(learner, START + round * DAY / 2);
      const stepCount = random.pick([1, 2, 4, 9, 40]);

      for (let count = 0; count < stepCount; count++) {
        const step = session.getNextStep();

        if (step.kind === 'end') {
          break;
        }

        const isClosedHere = count === stepCount - 1;

        if (step.kind === 'question') {
          shown.check(step);
          session.recordAnswer(step, { score: 1, traps: [], confusions: [], note: '', characterResults: [] }, 'good', 5000);
        } else if (!isClosedHere) {
          shown.check(step);
        }
      }
    }

    expect(shown.askedCount).toBeGreaterThan(100);
    expect(shown.violations).toEqual([]);
  });
});

describe('a session', () => {
  test('has at most three kinds of exercise, in blocks from easy to hard', () => {
    const learner = createLearner();
    simulateLearner({
      library, learner, dayCount: 40, sessionsPerDay: 2, getSuccessChance: () => 0.85,
      onStep: (_step, session) => {
        const loads = session.exercises.map(exercise => exercise.cognitiveLoad);
        expect(session.exercises.length).toBeLessThanOrEqual(3);
        expect(loads).toEqual(loads.toSorted((first, second) => first - second));
      },
    });
    const { steps } = listStepsOfOneSession(learner, START + 41 * DAY);
    expect(new Set(steps.map(step => step.exercise.id)).size).toBeLessThanOrEqual(3);
    expect(steps.length).toBeGreaterThanOrEqual(18);
  });

  test('the first one introduces a few characters and asks only about them', () => {
    const learner = createLearner();
    const { steps, introducedCount } = listStepsOfOneSession(learner, START);

    expect(introducedCount).toBeGreaterThan(1);
    expect(introducedCount).toBeLessThanOrEqual(5);
    expect(steps.length).toBeGreaterThanOrEqual(introducedCount * 3);
  });

  test('asks about no word with a kanji not met yet', () => {
    const learner = createLearner({ newPerDay: 1 });
    const steps = simulateLearner({ library, learner, dayCount: 2, getSuccessChance: () => 1 });

    expect(steps.length).toBeGreaterThan(0);
    const kanjiInWords = steps.flatMap(({ question }) => question.isAboutEverydayWord ? [] : [...(question.wordText ?? '')]).filter(isKanji);
    expect(kanjiInWords.filter(symbol => !learner.isIntroduced(symbol))).toEqual([]);
  });

  test('brings nothing new once today’s number is reached, or when it is 0', () => {
    const learner = createLearner({ newPerDay: 3 });
    simulateLearner({ library, learner, dayCount: 1, sessionsPerDay: 6, getSuccessChance: () => 1 });
    expect(learner.introducedSymbols.length).toBe(3);

    const strictLearner = createLearner({ newPerDay: 0 });
    simulateLearner({ library, learner: strictLearner, dayCount: 1, getSuccessChance: () => 1 });
    expect(strictLearner.introducedSymbols).toEqual([]);
  });

  test('a liked extra exercise gets one block, a disliked one none', () => {
    const learner = createLearner();
    simulateLearner({ library, learner, dayCount: 15, getSuccessChance: () => 0.95 });
    learner.changeSettings('exercises', { liked: ['radical'], disliked: ['trace', 'type-meaning'], dislikedHandling: 'exclude' });
    const steps = simulateLearner({ library, learner, dayCount: 6, seed: 4, getSuccessChance: () => 0.95 });
    const likedCount = steps.filter(step => step.exercise.id === 'radical').length;

    expect(likedCount).toBeGreaterThan(6);
    expect(likedCount).toBeLessThan(steps.length * 0.5);
    expect(steps.some(step => ['trace', 'type-meaning'].includes(step.exercise.id))).toBe(false);
  });

  test('follows exact counts as they are', () => {
    const learner = createLearner();
    simulateLearner({ library, learner, dayCount: 25, sessionsPerDay: 2, getSuccessChance: () => 0.95 });
    const exactQuestionCounts = { 'kanji-meaning': 6, 'write-meaning': 5, radical: 5, 'spot-kanji': 4 };
    const steps = simulateLearner({ library, learner, dayCount: 1, profile: { exactQuestionCounts }, getSuccessChance: () => 1 });
    const countOf = (id: string) => steps.filter(step => step.exercise.id === id).length;

    expect(Object.fromEntries(Object.keys(exactQuestionCounts).map(id => [id, countOf(id)]))).toEqual(exactQuestionCounts);
  });
});

describe('new characters', () => {
  test('that look alike are not introduced on the same day', () => {
    const learner = createLearner({ newPerDay: 20 });
    simulateLearner({ library, learner, dayCount: 20, sessionsPerDay: 4, getSuccessChance: () => 0.95 });
    const met = learner.introducedSymbols.map(symbol => ({ character: library.get(symbol), day: toDayKey(learner.getProgress(symbol)!.introducedAt) }));
    const pairs = met.flatMap(first => met.filter(second => second.day === first.day && first.character.similar.includes(second.character.symbol)));

    expect(met.length).toBeGreaterThan(40);
    expect(pairs).toEqual([]);
  });
});

describe('repeat more often', () => {
  function createExperiencedLearner(): Learner {
    const learner = createLearner();
    simulateLearner({ library, learner, dayCount: 25, sessionsPerDay: 2, getSuccessChance: () => 0.9 });

    return learner;
  }

  test('roughly halves the interval, leaves the memory alone, and is undone without a trace', () => {
    const learner = createExperiencedLearner();
    // Young memories return within a week whatever is wanted, so this needs one that FSRS schedules freely.
    const symbol = learner.introducedSymbols.find(candidate => (learner.getMemory(candidate, 'meaning')?.rightDayCount ?? 0) >= 4)!;
    const memory = learner.getMemory(symbol, 'meaning')!;
    const before = JSON.stringify(learner.getProgress(symbol));
    const getInterval = () => getNextReviewTime({ ...memory, wasLastAnswerCorrect: true }, learner.getReviewPolicy([symbol])) - memory.lastReviewedAt;
    const usualInterval = getInterval();

    learner.repeatMoreOften(symbol, true, START);
    expect(usualInterval / getInterval()).toBeGreaterThan(1.9);
    expect(usualInterval / getInterval()).toBeLessThan(2.4);
    expect(JSON.stringify(learner.getProgress(symbol))).toBe(before);

    learner.repeatMoreOften(symbol, false, START + 1);
    expect(getInterval()).toBe(usualInterval);
  });

  test('never lowers a higher wish of the learner', () => {
    const learner = createLearner({ desiredRetention: 0.97 });
    learner.repeatMoreOften('日', true, START);

    expect(learner.getReviewPolicy(['日']).desiredRetention).toBe(0.97);
  });

  test('marked characters never follow themselves and leave room for the others', () => {
    const learner = createExperiencedLearner();
    learner.introducedSymbols.slice(0, 15).forEach(symbol => learner.repeatMoreOften(symbol, true, START));
    const { steps } = listStepsOfOneSession(learner, START + 60 * DAY);
    const isMarked = (step: QuestionStep) => learner.isRepeatedMoreOften(step.question.symbol);
    const repeated = steps.filter((step, index) => isMarked(step) && steps[index - 1]?.question.symbol === step.question.symbol);

    expect(repeated).toEqual([]);
    expect(steps.filter(isMarked).length).toBeLessThanOrEqual(steps.length * 0.55);
  });
});
