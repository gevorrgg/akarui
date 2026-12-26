/** Distinguish a successful introduction from a durable recall, and a direct test from incidental exposure. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { createProfile, type TrainingProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { findExercise } from '../../engine/exercises/index.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { Question } from '../../engine/questions/types.ts';
import { createAnswerRecord } from '../../engine/training/answerReviews.ts';
import { Session } from '../../engine/training/Session.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;
beforeAll(async () => {
  library = await loadLibrary([5]);
});

function firstGradedDrawings(symbol: string, passed: boolean, profile: Partial<TrainingProfile> = {}, explicit = false) {
  const script = library.get(symbol).script;
  const learner = createLearner({ script });
  const session = new Session({
    library, learner, profile: createProfile(profile), random: new RandomSource(7), hasAudio: true, onlySymbols: [symbol],
    includesExtraExercises: explicit, getNow: () => START,
  });
  const introduction: string[] = [];
  const graded: string[] = [];

  for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
    if (step.kind !== 'question') continue;
    const stage = step.introductionCheck;
    const missed = stage === 'independent' && !passed;
    const result = missed ? evaluateGivingUp() : evaluateAnswer(step.question, getPerfectAnswer(step.question));

    if (stage) {
      introduction.push(stage);
    } else if (step.question.kind === 'drawing') {
      graded.push(step.exercise.id);
    }
    session.recordAnswer(step, result, missed ? 'again' : 'good', 5000, missed);
    if (stage) {
      expect(learner.getProgress(symbol)?.memories).toEqual({});
      expect(session.results).toEqual([]);
    }
  }

  return { introduction, graded, learner };
}

describe('the first scheduled drawing', () => {
  test.each([
    ['あ', 'write-kana-sound'], ['キャ', 'write-kana-sound'], ['ぢ', 'write-meaning'], ['火', 'write-meaning'],
  ])('%s keeps the introductory trace and blank pad, then asks for recall after a success', (symbol, exercise) => {
    const { introduction, graded, learner } = firstGradedDrawings(symbol, true);
    expect(introduction).toEqual(['guided', 'independent', 'single']);
    expect(graded[0]).toBe(exercise);
    expect(graded).not.toContain('trace');
    expect(learner.getMemory(symbol, 'writing')?.unaidedSuccessCount).toBeGreaterThan(0);
  });

  test('after a miss, a request for tracing, or with recall disabled, the guide remains and earns no unaided success', () => {
    for (const result of [
      firstGradedDrawings('あ', false),
      firstGradedDrawings('あ', true, { exactQuestionCounts: { trace: 1 } }, true),
      firstGradedDrawings('あ', true, { recallShare: 0 }),
    ]) {
      expect(result.graded[0]).toBe('trace');
      expect(result.learner.getMemory('あ', 'writing')?.unaidedSuccessCount ?? 0).toBe(0);
    }
  });

  test.each(['write-kana-sound', 'read-kana-word'])('%s cannot move the date for reading an isolated sound', exerciseId => {
    const learner = createLearner({ script: 'katakana' });
    learner.markAsKnown('ア', library.getSkills(library.get('ア')), START);
    const previous = structuredClone(learner.getMemory('ア', 'recognition'));
    const exercise = findExercise(exerciseId)!;
    const question: Question = {
      kind: 'typing', symbol: 'ア', skill: exercise.targetSkills[0], wordText: exercise.needsWords ? 'アイ' : undefined,
      input: 'romaji', solution: 'a', alsoAccepted: [], prompt: { kind: 'text', text: 'ア' }, instruction: 'Read.',
    };
    const evaluation = evaluateAnswer(question, 'a');
    const record = createAnswerRecord(learner, library, { exercise, question, evaluation, milliseconds: 5000, rating: 'good', answeredAt: START + 1000 });
    learner.recordAnswer(record, () => 3);
    expect(learner.getMemory('ア', 'recognition')).toEqual(previous);
    expect(learner.getMemory('ア', question.skill)?.lastReviewedAt).toBe(START + 1000);
  });
});
